using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VNStoryEditor
{
    internal static class StoryBranchConditions
    {
        internal enum Mode { Unconfigured, HasTag, MissingTag, Default, Custom }

        internal static string Label(Mode mode) => mode switch
        {
            Mode.HasTag => "有标签",
            Mode.MissingTag => "没有标签",
            Mode.Default => "默认分支",
            Mode.Custom => "已有复杂条件",
            _ => "选择匹配方式"
        };

        private const string DefaultKey = "branchDefault";

        internal static (Mode Mode, string Tag) Read(StoryRow row)
        {
            string note = row[StoryField.Note];
            if (IsDefault(row)) return (Mode.Default, "");
            string raw = StoryFlow.ReadNote(note, "wherelist");
            if (raw.Length == 0)
                return (Regex.IsMatch(note, @"\bconditions""?\s*:\s*\[.*?\bvaluedata""?\s*:", RegexOptions.Singleline)
                    ? Mode.Custom : Mode.Unconfigured, "");
            JObject data = Parse(raw);
            if (!(data?["wheredatas"] is JArray rules) || rules.Count != 1 ||
                !(rules[0] is JObject rule) || (Value(data, "wheretype") != "1" && Value(data, "wheretype") != "2") ||
                !(rule["conditions"] is JArray conditions) || conditions.Count != 1 || !(conditions[0] is JObject condition) ||
                !(rule["targets"] is JArray targets) || targets.Count != 1 || !(targets[0] is JObject target) ||
                Value(condition, "valuetype") != "4") return (Mode.Custom, "");

            string tag = NormalizeTag(Value(condition, "valuedata"));
            string targetValue = (Value(target, "valuedata") ?? "").Trim().Trim('"', '\'');
            if (tag.Length == 0) return (Mode.Custom, "");
            bool expected;
            if (targetValue == "1") expected = true;
            else if (targetValue == "0") expected = false;
            else if (!bool.TryParse(targetValue, out expected)) return (Mode.Custom, "");
            switch ((Value(rule, "way") ?? "=").Trim())
            {
                case "=": case "==":
                    return (expected ? Mode.HasTag : Mode.MissingTag, tag);
                case "!=": case "<>": case "≠":
                    return (expected ? Mode.MissingTag : Mode.HasTag, tag);
                default:
                    return (Mode.Custom, "");
            }
        }

        internal static bool IsDefault(StoryRow row) =>
            string.Equals(StoryFlow.ReadNote(row[StoryField.Note], DefaultKey), "true", StringComparison.OrdinalIgnoreCase);

        internal static bool TryWrite(StoryDocument chapter, int parent, int candidate, Mode mode, string input, out string error)
        {
            error = null;
            List<int> candidates = StoryFlow.ConditionCandidates(chapter, parent);
            if (!candidates.Contains(candidate))
            {
                error = "请先选择此条件节点下的分支入口。";
                return false;
            }
            if (mode != Mode.HasTag && mode != Mode.MissingTag && mode != Mode.Default)
            {
                error = "请选择匹配方式。";
                return false;
            }

            string tag = NormalizeTag(input);
            if (mode != Mode.Default && tag.Length == 0)
            {
                error = "请先选择或输入一个标签。";
                return false;
            }

            StoryRow row = chapter.Rows[candidate];
            string note = row[StoryField.Note];
            if (mode == Mode.Default)
            {
                foreach (int index in candidates)
                {
                    if (index == candidate) continue;
                    StoryRow sibling = chapter.Rows[index];
                    if (IsDefault(sibling))
                        sibling[StoryField.Note] = StoryFlow.WriteNote(sibling[StoryField.Note], DefaultKey, null);
                }
                note = StoryFlow.WriteNote(note, "wherelist", null);
                row[StoryField.Note] = StoryFlow.WriteNote(note, DefaultKey, "true");
            }
            else
            {
                var rule = new
                {
                    wheretype = "1",
                    wheredatas = new[] { new
                    {
                        way = "=",
                        conditions = new[] { new { valuetype = "4", valuedata = tag } },
                        targets = new[] { new { valuetype = "1", valuedata = mode == Mode.HasTag ? "1" : "0" } }
                    } }
                };
                string json = JsonConvert.SerializeObject(rule).Replace(";", "\\u003B");
                note = StoryFlow.WriteNote(note, DefaultKey, null);
                row[StoryField.Note] = StoryFlow.WriteNote(note, "wherelist", json);
            }
            return true;
        }

        internal static IEnumerable<string> Tags(StoryRow row)
        {
            string note = row[StoryField.Note];
            string recorded = RecordedTag(row);
            if (recorded.Length > 0) yield return recorded;
            if (!(Parse(StoryFlow.ReadNote(note, "wherelist"))?["wheredatas"] is JArray rules)) yield break;
            foreach (JToken rule in rules)
            {
                if (!(rule is JObject item) || !(item["conditions"] is JArray conditions)) continue;
                foreach (JToken token in conditions)
                {
                    if (!(token is JObject condition) || Value(condition, "valuetype") != "4") continue;
                    string tag = NormalizeTag(Value(condition, "valuedata"));
                    if (tag.Length > 0) yield return tag;
                }
            }
        }

        internal static string RecordedTag(StoryRow row) => NormalizeTag(StoryFlow.ReadNote(row[StoryField.Note], "tag"));

        internal static bool TryWriteRecordedTag(StoryRow row, string input, out string tag, out string error)
        {
            tag = NormalizeTag(input);
            error = null;
            if (tag.Length == 0 && !string.IsNullOrWhiteSpace(input))
            {
                error = "请输入标签名称。";
                return false;
            }
            // The player uses semicolons and these type markers when parsing the Note column.
            if (tag.IndexOfAny(new[] { ';', '\r', '\n' }) >= 0 ||
                tag.IndexOf("type:exeBC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tag.IndexOf("type:selectBC", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                error = "标签名称不能包含英文分号、换行或节点类型标记。";
                return false;
            }
            row[StoryField.Note] = StoryFlow.WriteNote(row[StoryField.Note], "tag", tag.Length == 0 ? null : tag);
            return true;
        }

        private static JObject Parse(string value)
        {
            if (value.Length == 0) return null;
            try { return JObject.Parse(value); }
            catch (JsonException) { return null; }
        }

        private static string Value(JObject item, string key) => item[key] is JValue value ? (string)value : null;

        private static string NormalizeTag(string tag)
        {
            tag = (tag ?? "").Trim().Trim('"', '\'');
            return tag.StartsWith("tag=", StringComparison.OrdinalIgnoreCase) ? tag.Substring(4).Trim().Trim('"', '\'') : tag;
        }
    }
}
