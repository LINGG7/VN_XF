using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VNovelizer.Core;

namespace VNStoryEditor
{
    public enum StoryField
    {
        ID, Speaker, HeadProfile, CharLeft, CharMid, CharRight,
        Text, Background, BGM, Voice, Command, Note
    }

    public sealed class StoryRow
    {
        private readonly string[] cells = new string[StoryDocument.Columns.Count];
        public List<StoryMaterialCue> Materials { get; } = new List<StoryMaterialCue>();
        internal (float X, float Y)? GraphPosition { get; set; }

        public string this[StoryField field]
        {
            get => cells[(int)field] ?? string.Empty;
            set => cells[(int)field] = value;
        }
    }

    public sealed class StoryDocument
    {
        public static IReadOnlyList<string> Columns { get; } =
            Array.AsReadOnly(Enum.GetNames(typeof(StoryField)));

        public string ChapterName { get; }
        public string WorksheetName { get; }
        public List<StoryRow> Rows { get; } = new List<StoryRow>();
        private readonly HashSet<string> removedIds = new HashSet<string>(StringComparer.Ordinal);

        internal StoryDocument(string chapterName, string worksheetName)
        {
            ChapterName = chapterName;
            WorksheetName = worksheetName;
        }

        internal int InsertNodeAfter(int selectedIndex, bool branchEntry = false)
        {
            int level = LevelAt(selectedIndex);
            bool ownsBranches = selectedIndex >= 0 && StoryBranchSequence.OwnsBranches(Rows[selectedIndex][StoryField.Note]);
            int index = ownsBranches ? BranchEnd(selectedIndex, level) : selectedIndex + 1;
            bool oneLevelDeeper = branchEntry ? ownsBranches : !ownsBranches && IsBranchEntry(selectedIndex, level);
            if (oneLevelDeeper && level == int.MaxValue) return -1;
            if (oneLevelDeeper) level++;

            Rows.Insert(index, CreateNode(NextNodeId(), level));
            return index;
        }

        internal bool TryCreateChoiceBranches(int parentIndex, StoryFlow.Link existing, string label, out int created, out string error)
        {
            created = 0;
            int level = LevelAt(parentIndex);
            if (level == int.MaxValue)
            {
                error = "当前层级已达上限，请调整层级后再新增选项分支。";
                return false;
            }

            StoryRow parent = Rows[parentIndex];
            var draft = new StoryRow { [StoryField.Command] = parent[StoryField.Command] };
            if (!StoryFlow.WriteChoice(draft, existing, label, "", "", out error)) return false;

            // Convert unbound options together so none accidentally falls through to another option's new entry.
            var entries = new List<StoryRow>();
            foreach (StoryFlow.Link option in StoryFlow.ReadChoices(draft, parentIndex))
            {
                if (option.Action.Length != 0) continue;
                string id = NextNodeId(entries);
                if (!StoryFlow.WriteChoice(draft, option, option.Label, "", id, out error)) return false;
                var entry = CreateNode(id, level + 1);
                entry[StoryField.Note] = StoryFlow.WriteNote(entry[StoryField.Note], StoryBranchSequence.ChoiceBranchEntryKey, "true");
                entries.Add(entry);
            }

            int index = BranchEnd(parentIndex, level);
            if (!StoryFlow.TryLevel(parent, out _)) StoryFlow.WriteLevel(parent, level.ToString(CultureInfo.InvariantCulture));
            parent[StoryField.Note] = StoryFlow.WriteNote(parent[StoryField.Note], StoryBranchSequence.ChoiceBranchesKey, "true");
            parent[StoryField.Command] = draft[StoryField.Command];
            Rows.InsertRange(index, entries);
            created = entries.Count;
            return true;
        }

        private int BranchEnd(int parentIndex, int level)
        {
            // Insert before the first same-level or outer node.
            int index = parentIndex + 1;
            while (index < Rows.Count && (!StoryFlow.TryLevel(Rows[index], out int nextLevel) || nextLevel > level))
                index++;
            return index;
        }

        private static StoryRow CreateNode(string id, int level)
        {
            var row = new StoryRow { [StoryField.ID] = id };
            StoryFlow.WriteLevel(row, level.ToString(CultureInfo.InvariantCulture));
            return row;
        }

        internal int LevelAt(int index)
        {
            // Older sheets may omit levels on regular dialogue. Continue the nearest explicit level.
            for (int row = index; row >= 0; row--)
                if (StoryFlow.TryLevel(Rows[row], out int level)) return level;
            return 0;
        }

        private bool IsBranchEntry(int index, int level)
        {
            if (index < 0 || level == 0 || !StoryFlow.TryLevel(Rows[index], out _)) return false;
            for (int row = index - 1; row >= 0; row--)
            {
                if (!StoryFlow.TryLevel(Rows[row], out int parentLevel) || parentLevel >= level) continue;
                string parentNote = Rows[row][StoryField.Note];
                return parentLevel == level - 1 && (StoryBranchSequence.IsCondition(parentNote) ||
                    StoryBranchSequence.HasChoiceBranches(parentNote) && StoryBranchSequence.IsChoiceBranchEntry(Rows[index][StoryField.Note]));
            }
            return false;
        }

        internal bool TryMoveNode(int source, int target, bool after, out int newIndex, out string message)
        {
            newIndex = source;
            message = null;
            if (source == target || source < 0 || target < 0 || source >= Rows.Count || target >= Rows.Count) return false;

            var locations = ReadMoveLocations(Rows);
            var origin = locations[source];
            var destination = locations[target];
            if (origin.IsEntry || destination.IsEntry)
            {
                message = "分支入口的顺序由所属节点管理。请拖动分支主体，或移动整个分支节点。";
                return false;
            }
            if (origin.Scope != destination.Scope)
            {
                message = "请选择同一条剧情路径上的节点排序。";
                return false;
            }

            int length = origin.End - source;
            int insertion = after ? destination.End : target;
            if (insertion >= source && insertion <= origin.End) return false;
            var moved = Rows.GetRange(source, length);
            int adjustedIndex = insertion > source ? insertion - length : insertion;
            var proposed = new List<StoryRow>(Rows);
            proposed.RemoveRange(source, length);
            proposed.InsertRange(adjustedIndex, moved);

            var proposedLocations = ReadMoveLocations(proposed);
            var originalIndices = Rows.Select((row, index) => (row, index)).ToDictionary(item => item.row, item => item.index);
            for (int index = 0; index < proposed.Count; index++)
            {
                int originalIndex = originalIndices[proposed[index]];
                if (locations[originalIndex].Scope == proposedLocations[index].Scope &&
                    locations[originalIndex].IsEntry == proposedLocations[index].IsEntry) continue;
                message = "此位置会改变现有节点的分支归属。";
                return false;
            }

            // Imported scripts can contain duplicate IDs. Keep their lookup order stable.
            var lastIdIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (StoryRow row in proposed)
            {
                string id = row[StoryField.ID].Trim();
                if (id.Length == 0) continue;
                int originalIndex = originalIndices[row];
                if (lastIdIndex.TryGetValue(id, out int previous) && previous > originalIndex)
                {
                    message = $"此位置会改变重复 ID {id} 的跳转解析顺序。";
                    return false;
                }
                lastIdIndex[id] = originalIndex;
            }

            Rows.RemoveRange(source, length);
            Rows.InsertRange(adjustedIndex, moved);
            newIndex = adjustedIndex;
            message = length > 1 ? $"已将节点 {moved[0][StoryField.ID]} 及其分支移至第 {newIndex + 1} 行。" :
                $"已将节点 {moved[0][StoryField.ID]} 移至第 {newIndex + 1} 行。";
            return true;
        }

        private static ((StoryRow Parent, StoryRow Entry) Scope, bool IsEntry, int End)[] ReadMoveLocations(IReadOnlyList<StoryRow> rows)
        {
            var locations = new ((StoryRow Parent, StoryRow Entry) Scope, bool IsEntry, int End)[rows.Count];
            var groups = new Stack<(int Index, int Level, StoryRow Entry)>();
            for (int index = 0; index < rows.Count; index++)
            {
                StoryRow row = rows[index];
                bool hasLevel = StoryFlow.TryLevel(row, out int level);
                while (hasLevel && groups.Count > 0 && level <= groups.Peek().Level)
                    locations[groups.Pop().Index].End = index;

                bool entry = false;
                (StoryRow Parent, StoryRow Entry) scope = default;
                if (groups.Count > 0)
                {
                    var group = groups.Pop();
                    entry = hasLevel && (long)level == (long)group.Level + 1;
                    if (entry) group.Entry = row;
                    scope = (rows[group.Index], group.Entry);
                    groups.Push(group);
                }

                string note = row[StoryField.Note];
                bool ownsBranches = hasLevel && (StoryBranchSequence.OwnsBranches(note) ||
                    note.IndexOf("type:selectBC", StringComparison.OrdinalIgnoreCase) >= 0);
                locations[index] = (scope, entry, ownsBranches ? rows.Count : index + 1);
                if (ownsBranches) groups.Push((index, level, null));
            }
            return locations;
        }

        internal void RemoveNode(int index)
        {
            removedIds.Add(Rows[index][StoryField.ID].Trim());
            Rows.RemoveAt(index);
        }

        private string NextNodeId(IEnumerable<StoryRow> pending = null)
        {
            var ids = new HashSet<string>(Rows.Select(row => row[StoryField.ID].Trim()), StringComparer.Ordinal);
            ids.UnionWith(removedIds);
            if (pending != null) ids.UnionWith(pending.Select(row => row[StoryField.ID]));
            long largest = 0;
            foreach (string id in ids)
                if (long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number > largest)
                    largest = number;

            long candidate = largest == long.MaxValue ? 1 : largest + 1;
            while (ids.Contains(candidate.ToString(CultureInfo.InvariantCulture))) candidate++;
            return candidate.ToString(CultureInfo.InvariantCulture);
        }
    }
}
