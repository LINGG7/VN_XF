using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VNStoryEditor
{
    public static class StoryJson
    {
        private static readonly string[] NoteKeys =
        {
            "txtvalue_des", "tag", "wherelist", "domcontrolList", "numericalist", "day",
            "end", "branch", "musictype", "gotoSel", "timespace", "gotomainline"
        };

        // Match the source JSON-to-Excel tool, including its generated choice-entry rows.
        public static StoryDocument Import(string source, string fileName,
            IReadOnlyDictionary<string, string> speakerMap)
        {
            JArray nodes;
            using (var reader = new JsonTextReader(new StringReader(source.TrimStart('\uFEFF'))))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = 256;
                nodes = JArray.Load(reader);
                if (reader.Read())
                    throw new InvalidDataException("剧本 JSON 数组之后还有其他内容。");
            }

            string worksheetName = Path.GetFileNameWithoutExtension(fileName);
            string chapterName = Regex.Replace(worksheetName, "^[^_]+_(?=.)", "");
            var chapter = new StoryDocument(chapterName, worksheetName);
            AppendRows(nodes, chapter.Rows, new HashSet<string>(StringComparer.Ordinal), speakerMap,
                0, false, string.Empty);
            return chapter;
        }

        private static void AppendRows(JArray nodes, List<StoryRow> rows, HashSet<string> ids,
            IReadOnlyDictionary<string, string> speakerMap, int depth, bool parentIsSelect,
            string previousTextId)
        {
            if (nodes == null)
                return;

            foreach (JToken token in nodes)
            {
                if (!(token is JObject node))
                    throw new InvalidDataException($"剧本节点必须是对象（{token.Path}）。");

                string id = ReadText(node["domid"]);
                string type = ReadText(node["datatype"]);
                bool isSelect = type == "type:selectBC";
                JArray children = ReadChildren(node);
                var row = new StoryRow
                {
                    [StoryField.ID] = id,
                    [StoryField.Speaker] = Speaker(type, speakerMap),
                    [StoryField.HeadProfile] = "hide",
                    [StoryField.Text] = isSelect || parentIsSelect ? string.Empty : ReadText(node["txtvalue"]),
                    [StoryField.Background] = ReadText(node["pic"]),
                    [StoryField.BGM] = ReadText(node["music"]),
                    [StoryField.Voice] = rows.Count == 0 ? "false" : string.Empty,
                    [StoryField.Command] = Commands(node, children, isSelect, parentIsSelect),
                    [StoryField.Note] = Note(node, type, depth, isSelect ? previousTextId : "", !ids.Add(id))
                };
                rows.Add(row);

                if (!string.IsNullOrWhiteSpace(row[StoryField.Text]))
                    previousTextId = id;
                AppendRows(children, rows, ids, speakerMap, depth + 1, isSelect, previousTextId);
            }
        }

        private static JArray ReadChildren(JObject node)
        {
            JToken children = node["children"];
            if (children == null || children.Type == JTokenType.Null)
                return null;
            return children as JArray ?? throw new InvalidDataException($"子节点必须是数组（{children.Path}）。");
        }

        private static string Speaker(string type, IReadOnlyDictionary<string, string> speakerMap)
        {
            Match match = Regex.Match(type, "^type:txt_(.+)$");
            if (!match.Success)
                return "旁白";

            string code = match.Groups[1].Value;
            if (speakerMap != null && speakerMap.TryGetValue(code, out string name) && !string.IsNullOrEmpty(name))
                return name;
            return code == "pb" ? "旁白" : code;
        }

        private static string Commands(JObject node, JArray children, bool isSelect, bool isOption)
        {
            var commands = new List<string>();
            if (isSelect && children != null)
            {
                foreach (JToken option in children)
                {
                    if (!(option is JObject child))
                        throw new InvalidDataException($"选项必须是对象（{option.Path}）。");
                    string id = ReadText(child["domid"]);
                    string label = ReadText(child["txtvalue"]);
                    if (label.Length == 0)
                        label = ReadText(child["txtvalue_des"]);
                    if (label.Length == 0)
                        label = id;
                    commands.Add($"choice({CommandArg(label)}|jump({id}))");
                }
            }

            string jump = Jump(ReadText(node["gotomainline"]));
            if (jump.Length == 0 && isOption && !isSelect && children?.Count > 0)
                jump = Jump(ReadText((children[0] as JObject)?["domid"]));
            if (jump.Length > 0)
                commands.Add(jump);
            if (!IsBlank(node["gotoSel"]))
                commands.Add($"/* gotoSel: {CommandArg(ReadText(node["gotoSel"]))} */");
            return string.Join("&", commands);
        }

        private static string Jump(string target)
        {
            target = target.Trim();
            if (target.Length == 0)
                return string.Empty;
            if (Regex.IsMatch(target, "^[0-9]+$"))
                return $"jump({target})";

            Match part = Regex.Match(target, "^(.+)_([0-9]+)$");
            if (part.Success)
                return $"loadScript({CommandArg(part.Groups[1].Value)}, {part.Groups[2].Value})";
            return $"loadScript({CommandArg(target)}, 1)";
        }

        private static string CommandArg(string value) => Regex.Replace(value, "\r?\n|[()|]", " ").Trim();

        private static string Note(JObject node, string type, int depth, string retainedTextId, bool duplicate)
        {
            var parts = new List<string>
            {
                $"源类型={type}", $"层级={depth.ToString(CultureInfo.InvariantCulture)}"
            };
            foreach (string key in NoteKeys)
            {
                if (!IsBlank(node[key]))
                    parts.Add($"{(key == "txtvalue_des" ? "选项/备注" : key)}={ReadText(node[key])}");
            }
            if (retainedTextId.Length > 0)
                parts.Add($"keeptext={retainedTextId}");
            if (duplicate)
                parts.Add("警告=重复domid");
            return string.Join("; ", parts);
        }

        private static bool IsBlank(JToken token) => token == null || token.Type == JTokenType.Null ||
            (token.Type == JTokenType.String && ReadText(token).Length == 0) ||
            ((token.Type == JTokenType.Integer || token.Type == JTokenType.Float) && ReadText(token) == "0");

        private static string ReadText(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return string.Empty;
            if (token is JArray array)
                return string.Join(",", array.Select(ReadText));
            if (token is JObject)
                return "[object Object]";
            if (token.Type == JTokenType.Boolean)
                return (bool)token ? "true" : "false";
            return Convert.ToString(((JValue)token).Value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }
}
