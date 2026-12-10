using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VNovelizer.Core;

namespace VNStoryEditor
{
    internal static class StoryFlow
    {
        internal enum Kind { Next, Choice, Jump, Condition, End, Dynamic }
        internal enum NodeKind { Dialogue, Performance, Choice, Jump, Condition }

        internal static string NodeKindLabel(NodeKind kind) => kind switch
        {
            NodeKind.Performance => "演出",
            NodeKind.Choice => "玩家选项",
            NodeKind.Jump => "跳转",
            NodeKind.Condition => "条件分支",
            _ => "台词"
        };

        internal static NodeKind ReadNodeKind(StoryRow row)
        {
            string note = row[StoryField.Note];
            if (IsCondition(row)) return NodeKind.Condition;
            if (note.IndexOf("type:selectBC", StringComparison.OrdinalIgnoreCase) >= 0 || ReadChoices(row, 0).Count > 0)
                return NodeKind.Choice;
            if (ReadJump(row) != null) return NodeKind.Jump;
            if (Is(ReadNote(note, "节点类型"), nameof(NodeKind.Jump))) return NodeKind.Jump;
            if (!string.IsNullOrWhiteSpace(row[StoryField.Text])) return NodeKind.Dialogue;
            if (Enum.TryParse(ReadNote(note, "节点类型"), out NodeKind kind) && (kind == NodeKind.Dialogue || kind == NodeKind.Performance))
                return kind;
            return new[] { StoryField.Command, StoryField.Background, StoryField.BGM, StoryField.CharLeft, StoryField.CharMid, StoryField.CharRight }
                .Any(field => !string.IsNullOrWhiteSpace(row[field])) ? NodeKind.Performance : NodeKind.Dialogue;
        }

        internal sealed class NodeKindChange
        {
            internal string Note;
            internal string Command;
            internal bool RemoveText;
            internal readonly List<int> RemovedCommands = new List<int>();

            internal void Apply(StoryRow row)
            {
                row[StoryField.Note] = Note;
                row[StoryField.Command] = Command;
                if (RemoveText) row[StoryField.Text] = string.Empty;
                foreach (StoryMaterialCue cue in row.Materials)
                    cue.Slot -= RemovedCommands.Count(index => index < cue.Slot);
            }
        }

        internal static bool TryChangeNodeKind(StoryRow row, NodeKind kind, out NodeKindChange change, out string error, int inferredLevel = 0)
        {
            change = null;
            error = null;
            if (!TrySplit(row[StoryField.Command], '&', out List<string> commands))
            {
                error = "请先修正命令栏中未配对的括号。";
                return false;
            }

            string note = row[StoryField.Note];
            string source = ReadNote(note, "源类型");
            if (kind == NodeKind.Condition || kind == NodeKind.Choice)
                note = WriteNote(note, "源类型", kind == NodeKind.Condition ? "type:exeBC" : "type:selectBC");
            else if (Is(source, "type:exeBC") || Is(source, "type:selectBC"))
                note = WriteNote(note, "源类型", null);
            if (kind != NodeKind.Choice)
            {
                note = WriteNote(note, "keeptext", null);
                note = WriteNote(note, StoryBranchSequence.ChoiceBranchesKey, null);
            }
            if (kind == NodeKind.Condition && !TryLevel(row, out _))
                note = WriteNote(note, "层级", inferredLevel.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if ((kind != NodeKind.Condition && note.IndexOf("type:exeBC", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (kind != NodeKind.Choice && note.IndexOf("type:selectBC", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                error = "备注里还有旧的节点类型标记，请先调整备注。";
                return false;
            }

            change = new NodeKindChange
            {
                Note = WriteNote(note, "节点类型", kind.ToString()),
                RemoveText = kind == NodeKind.Performance && !string.IsNullOrWhiteSpace(row[StoryField.Text])
            };
            var remaining = new List<string>();
            for (int index = 0; index < commands.Count; index++)
            {
                string command = commands[index];
                if (TryCall(command, out string name, out _) &&
                    (Is(name, "choice") && kind != NodeKind.Choice || IsJumpName(name) && kind != NodeKind.Jump))
                    change.RemovedCommands.Add(index);
                else
                    remaining.Add(command);
            }
            change.Command = string.Join("&", remaining);
            return true;
        }

        internal static void WriteLevel(StoryRow row, string level) =>
            row[StoryField.Note] = WriteNote(WriteNote(row[StoryField.Note], "灞傜骇", null), "层级", level);

        internal static string ReadNote(string note, string key) => NoteField(key).Match(note).Groups["value"].Value.Trim();

        private static Regex NoteField(string key)
        {
            string value = key == "wherelist" ? @"[^;]*" : @"[^;\r\n]*";
            return new Regex(@"(?:^|;|\r?\n)[ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*(?<value>" + value + ")",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static string WriteNote(string note, string key, string value)
        {
            Regex field = NoteField(key);
            if (value == null && !field.IsMatch(note)) return note;
            string rest = field.Replace(note, string.Empty).Trim().TrimStart(';').Trim();
            if (value == null) return rest;
            return rest.Length == 0 ? $"{key}={value}" : $"{rest}; {key}={value}";
        }

        internal sealed class Link
        {
            public int Source;
            public int Target = -1;
            public Kind Type;
            public string Label;
            public string Chapter;
            public string ID;
            public int CommandIndex = -1;
            public string Action;
            public bool DirectTarget;
            public bool BranchCandidate;
        }

        internal static List<Link> Read(StoryDocument chapter)
        {
            var links = new List<Link>();
            if (chapter == null) return links;
            var sequence = new StoryBranchSequence(chapter.Rows.Count, index => chapter.Rows[index][StoryField.Note]);
            var ids = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < chapter.Rows.Count; index++)
            {
                string id = chapter.Rows[index][StoryField.ID].Trim();
                if (id.Length > 0) ids[id] = index;
            }

            for (int index = 0; index < chapter.Rows.Count; index++)
            {
                StoryRow row = chapter.Rows[index];
                int next = sequence.After(index);
                var choices = ReadChoices(row, index);
                if (choices.Count > 0)
                {
                    foreach (Link choice in choices)
                    {
                        if (!Resolve(chapter, ids, choice) && string.IsNullOrEmpty(choice.Action) && next < chapter.Rows.Count)
                            choice.Target = next;
                        links.Add(choice);
                    }
                    continue;
                }

                if (IsCondition(row) && TryLevel(row, out int parentLevel))
                {
                    ReadConditions(chapter.Rows, index, parentLevel, sequence.AfterCondition(index), links);
                    continue;
                }

                if (!TrySplit(row[StoryField.Command], '&', out var parts))
                {
                    links.Add(new Link { Source = index, Type = Kind.Dynamic, Label = "命令待检查" });
                    continue;
                }
                Link route = ReadRoute(parts, index);
                if (route != null)
                {
                    Resolve(chapter, ids, route);
                    links.Add(route);
                }
                else if (next < chapter.Rows.Count)
                    links.Add(new Link { Source = index, Target = next, Type = Kind.Next });
            }
            return links;
        }

        internal static List<Link> ReadChoices(StoryRow row, int index)
        {
            var choices = new List<Link>();
            if (row == null || !TrySplit(row[StoryField.Command], '&', out var parts)) return choices;
            for (int slot = 0; slot < parts.Count; slot++)
            {
                if (!TryCall(parts[slot], out string name, out string args) || !Is(name, "choice")) continue;
                int delimiter = args.IndexOf('|');
                string label = delimiter < 0 ? args.Trim() : args.Substring(0, delimiter).Trim();
                string action = delimiter < 0 ? "" : args.Substring(delimiter + 1).Trim();
                Link route = TrySplit(action, '&', out var actions) ? ReadRoute(actions, index) : null;
                choices.Add(new Link
                {
                    Source = index, Type = Kind.Choice, Label = label, Action = action, CommandIndex = slot,
                    Chapter = route?.Chapter, ID = route?.ID, DirectTarget = route?.Type == Kind.Jump && actions.Count == 1
                });
            }
            return choices;
        }

        internal static bool WriteChoice(StoryRow row, Link existing, string label, string chapter, string id, out string error)
        {
            error = null;
            label = label.Trim();
            chapter = chapter.Trim();
            id = id.Trim();
            if (label.Length == 0 || label.IndexOfAny(new[] { '|', '(', ')', '\r', '\n' }) >= 0)
                error = "选项文字不能为空，也不能包含括号、竖线或换行。";
            else if (chapter.IndexOfAny(new[] { ',', '(', ')', '|', '&', '\r', '\n' }) >= 0 ||
                id.IndexOfAny(new[] { ',', '(', ')', '|', '&', '\r', '\n' }) >= 0)
                error = "目标章节和 ID 中不能包含流程命令分隔符。";
            if (error != null) return false;
            if (!TrySplit(row[StoryField.Command], '&', out var parts))
            {
                error = "请先修正命令栏中未配对的括号。";
                return false;
            }

            string action = existing?.Action ?? "";
            bool targetChanged = !string.Equals(chapter, existing?.Chapter ?? "", StringComparison.Ordinal) ||
                !string.Equals(id, existing?.ID ?? "", StringComparison.Ordinal);
            if (targetChanged)
            {
                if (existing != null && !existing.DirectTarget && action.Length > 0)
                {
                    error = "这个选项包含复合命令。请在命令栏修改它的目标。";
                    return false;
                }
                action = chapter.Length > 0 ? (id.Length > 0 ? $"loadScript({chapter},{id})" : $"loadScript({chapter})") :
                    id.Length > 0 ? $"jump({id})" : "";
            }

            string updated = action.Length > 0 ? $"choice({label}|{action})" : $"choice({label})";
            if (existing == null)
            {
                if (parts.Count == 1 && string.IsNullOrWhiteSpace(parts[0])) parts.Clear();
                parts.Add(updated);
            }
            else
                parts[existing.CommandIndex] = updated;
            row[StoryField.Command] = string.Join("&", parts);
            return true;
        }

        internal static bool IsCondition(StoryRow row) => StoryBranchSequence.IsCondition(row[StoryField.Note]);

        internal static Link ReadJump(StoryRow row)
        {
            if (row == null || !TrySplit(row[StoryField.Command], '&', out var parts)) return null;
            for (int index = 0; index < parts.Count; index++)
            {
                if (!TryCall(parts[index], out string name, out string args) || !IsJumpName(name)) continue;
                Link jump = JumpLink(name, args, 0);
                jump.CommandIndex = index;
                return jump;
            }
            return null;
        }

        internal static bool WriteJump(StoryRow row, string chapter, string id, out string error)
        {
            error = null;
            if (chapter.Length == 0 && id.Length == 0)
                error = "请填写目标节点 ID 或章节名。";
            else if (chapter.IndexOfAny(",();|&\r\n".ToCharArray()) >= 0 || id.IndexOfAny(",();|&\r\n".ToCharArray()) >= 0)
                error = "目标章节和 ID 中不能包含流程命令分隔符。";
            if (error != null) return false;
            if (!TrySplit(row[StoryField.Command], '&', out var parts))
            {
                error = "请先修正命令栏中未配对的括号。";
                return false;
            }

            string command = chapter.Length == 0 ? $"jump({id})" : id.Length == 0 ? $"loadScript({chapter})" : $"loadScript({chapter},{id})";
            Link existing = ReadJump(row);
            if (existing != null) parts[existing.CommandIndex] = command;
            else if (string.IsNullOrWhiteSpace(row[StoryField.Command])) parts[0] = command;
            else parts.Add(command);
            row[StoryField.Command] = string.Join("&", parts);
            return true;
        }

        internal static bool ReferencesNode(StoryDocument source, StoryRow row, StoryDocument target, string id)
        {
            if (id.Length == 0) return false;
            if (source == target && Regex.Matches(row[StoryField.Note], @"(?:^|[;；\r\n])\s*keeptext\s*=\s*([^;；\r\n]+)",
                RegexOptions.IgnoreCase).Cast<Match>().Any(match => match.Groups[1].Value.Trim() == id)) return true;
            return ReferencesCommand(row[StoryField.Command], '&', source.ChapterName, target.ChapterName, id);
        }

        private static bool ReferencesCommand(string chain, char separator, string sourceChapter, string targetChapter, string id)
        {
            if (!TrySplit(chain, separator, out var commands)) return false;
            foreach (string command in commands)
            {
                if (!TryCall(command, out string name, out string args)) continue;
                switch (name.ToLowerInvariant())
                {
                    case "jump":
                        if (sourceChapter == targetChapter && args.Trim() == id) return true;
                        break;
                    case "loadscript":
                        string[] destination = args.Split(',');
                        if (destination.Length >= 2 && destination[0].Trim() == targetChapter && destination[1].Trim() == id)
                            return true;
                        break;
                    case "choice":
                    case "playvideo":
                        int delimiter = args.IndexOf(Is(name, "choice") ? '|' : ',');
                        if (delimiter >= 0 && ReferencesCommand(args.Substring(delimiter + 1), '&', sourceChapter, targetChapter, id))
                            return true;
                        break;
                    case "parallel":
                        if (ReferencesCommand(args, ';', sourceChapter, targetChapter, id)) return true;
                        break;
                    case "panoramachoice":
                        string[] panorama = args.Split(new[] { ',' }, 4);
                        if (panorama.Length < 4 || !TrySplit(panorama[3], ';', out var hotspots)) break;
                        foreach (string hotspot in hotspots)
                        {
                            string[] fields = hotspot.Split('|');
                            if (fields.Length >= 4 && ReferencesCommand(fields[3], '&', sourceChapter, targetChapter, id))
                                return true;
                        }
                        break;
                }
            }
            return false;
        }

        private static bool Is(string value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);

        private static bool Resolve(StoryDocument chapter, Dictionary<string, int> ids, Link link)
        {
            if (!string.IsNullOrEmpty(link.Chapter) && !string.Equals(link.Chapter, chapter.ChapterName, StringComparison.Ordinal))
                return false;
            if (!string.IsNullOrEmpty(link.ID) && ids.TryGetValue(link.ID, out int index))
                link.Target = index;
            else if (!string.IsNullOrEmpty(link.Chapter) && string.IsNullOrEmpty(link.ID) && chapter.Rows.Count > 0)
                link.Target = 0;
            return link.Target >= 0;
        }

        private static Link ReadRoute(IReadOnlyList<string> parts, int index)
        {
            foreach (string part in parts)
            {
                if (!TryCall(part, out string name, out string args)) continue;
                if (IsJumpName(name)) return JumpLink(name, args, index);
                if (Is(name, "exit") || Is(name, "unlockending"))
                    return new Link { Source = index, Type = Kind.End, Label = Is(name, "exit") ? "退出" : "结局" };
                if (Is(name, "panoramaChoice") || Is(name, "playvideo") && args.IndexOf(',') >= 0)
                    return new Link { Source = index, Type = Kind.Dynamic, Label = "运行时流程" };
            }
            return null;
        }

        private static bool IsJumpName(string name) => Is(name, "jump") || Is(name, "loadscript");

        private static Link JumpLink(string name, string args, int index)
        {
            if (Is(name, "jump")) return new Link { Source = index, Type = Kind.Jump, ID = args.Trim(), Label = "跳转" };
            string[] target = args.Split(',');
            return new Link
            {
                Source = index, Type = Kind.Jump, Label = "跨章",
                Chapter = target[0].Trim(), ID = target.Length > 1 ? target[1].Trim() : ""
            };
        }

        internal static List<int> ConditionCandidates(StoryDocument chapter, int index)
        {
            if (chapter == null || index < 0 || index >= chapter.Rows.Count || !IsCondition(chapter.Rows[index]) ||
                !TryLevel(chapter.Rows[index], out int parent)) return new List<int>();
            return ConditionRoutes(chapter.Rows, index, parent).ToList();
        }

        private static void ReadConditions(IReadOnlyList<StoryRow> rows, int index, int parent, int continuation, List<Link> links)
        {
            foreach (int target in ConditionRoutes(rows, index, parent))
            {
                var rule = StoryBranchConditions.Read(rows[target]);
                string label = rule.Mode switch
                {
                    StoryBranchConditions.Mode.HasTag => $"有 {rule.Tag}",
                    StoryBranchConditions.Mode.MissingTag => $"无 {rule.Tag}",
                    StoryBranchConditions.Mode.Default => "默认分支",
                    StoryBranchConditions.Mode.Custom => "已有复杂条件",
                    _ => "候选分支"
                };
                links.Add(new Link { Source = index, Target = target, Type = Kind.Condition, Label = label, BranchCandidate = true });
            }
            if (continuation < rows.Count)
                links.Add(new Link { Source = index, Target = continuation, Type = Kind.Condition,
                    Label = TryLevel(rows[continuation], out int level) && level == parent ? "同层续接" : "分支续接" });
        }

        private static IEnumerable<int> ConditionRoutes(IReadOnlyList<StoryRow> rows, int index, int parent)
        {
            for (int target = index + 1; target < rows.Count; target++)
            {
                if (!TryLevel(rows[target], out int level)) continue;
                if (level <= parent) yield break;
                if ((long)level == (long)parent + 1) yield return target;
            }
        }

        internal static bool TryLevel(StoryRow row, out int level) => StoryBranchSequence.TryGetLevel(row[StoryField.Note], out level);

        private static bool TryCall(string value, out string name, out string args)
        {
            string raw = value.Trim();
            int start = raw.IndexOf('(');
            if (start <= 0 || !raw.EndsWith(")", StringComparison.Ordinal) || raw.StartsWith("/*", StringComparison.Ordinal))
            {
                name = args = "";
                return false;
            }
            name = raw.Substring(0, start).Trim();
            args = raw.Substring(start + 1, raw.Length - start - 2);
            return true;
        }

        internal static bool TrySplit(string value, char separator, out List<string> parts)
        {
            parts = new List<string>();
            int depth = 0;
            int start = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                if (character == '(') depth++;
                else if (character == ')') depth--;
                else if (character == separator && depth == 0)
                {
                    parts.Add(value.Substring(start, i - start));
                    start = i + 1;
                }
                if (depth < 0) return false;
            }
            if (depth != 0) return false;
            parts.Add(value.Substring(start));
            return true;
        }
    }
}
