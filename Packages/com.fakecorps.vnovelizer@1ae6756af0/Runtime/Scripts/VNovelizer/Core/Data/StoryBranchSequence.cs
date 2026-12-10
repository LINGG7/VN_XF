using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace VNovelizer.Core
{
    /// <summary>Resolves implicit continuation around sibling branches in the flattened script.</summary>
    public sealed class StoryBranchSequence
    {
        private sealed class BranchGroup
        {
            public int Index;
            public int Level;
            public bool IsChoice;
            public bool HasEntry;
        }

        public const string ChoiceBranchesKey = "choiceBranches";
        public const string ChoiceBranchEntryKey = "choiceBranchEntry";
        private static readonly Regex LevelPattern = new Regex(@"(?:层级|灞傜骇)\s*=\s*([+-]?\d+)");
        private static readonly Regex ChoiceBranchesPattern = FlagPattern(ChoiceBranchesKey);
        private static readonly Regex ChoiceBranchEntryPattern = FlagPattern(ChoiceBranchEntryKey);
        private readonly int[] nextEntry;
        private readonly int[] groupEnds;

        public StoryBranchSequence(int count, Func<int, string> noteAt)
        {
            nextEntry = new int[count + 1];
            groupEnds = new int[count];
            var siblingOwners = new int[count];
            var groups = new Stack<BranchGroup>();

            for (int index = 0; index < count; index++)
            {
                string note = noteAt(index);
                if (!TryGetLevel(note, out int level)) continue;

                while (groups.Count > 0 && level <= groups.Peek().Level)
                    groupEnds[groups.Pop().Index] = index;

                if (groups.Count > 0 && (long)level == (long)groups.Peek().Level + 1)
                {
                    BranchGroup parent = groups.Peek();
                    // Generated options jump into their entries. Older choice targets retain their existing sequence.
                    if (parent.IsChoice ? IsChoiceBranchEntry(note) : parent.HasEntry)
                        siblingOwners[index] = parent.Index + 1;
                    parent.HasEntry = true;
                }

                bool condition = IsCondition(note);
                if (condition || HasChoiceBranches(note))
                {
                    groupEnds[index] = count;
                    groups.Push(new BranchGroup { Index = index, Level = level, IsChoice = !condition });
                }
            }

            // Resolve from the end so a nested branch can also skip an enclosing sibling.
            nextEntry[count] = count;
            for (int index = count - 1; index >= 0; index--)
            {
                int owner = siblingOwners[index] - 1;
                nextEntry[index] = owner >= 0 ? nextEntry[groupEnds[owner]] : index;
            }
        }

        /// <summary>Returns the next sequential row, or the row count at the end of the script.</summary>
        public int After(int index)
        {
            int count = nextEntry.Length - 1;
            return index >= count ? count : nextEntry[Math.Max(0, index + 1)];
        }

        /// <summary>Returns the continuation after a condition's candidates.</summary>
        public int AfterCondition(int index) => index >= 0 && index < groupEnds.Length && groupEnds[index] > index
            ? nextEntry[groupEnds[index]] : After(index);

        public static bool IsCondition(string note) => !string.IsNullOrEmpty(note) &&
            note.IndexOf("type:exeBC", StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool HasChoiceBranches(string note) => !string.IsNullOrEmpty(note) && ChoiceBranchesPattern.IsMatch(note);

        public static bool IsChoiceBranchEntry(string note) => !string.IsNullOrEmpty(note) && ChoiceBranchEntryPattern.IsMatch(note);

        public static bool OwnsBranches(string note) => IsCondition(note) || HasChoiceBranches(note);

        private static Regex FlagPattern(string key) => new Regex(
            @"(?:^|[;\r\n])[ \t]*" + key + @"[ \t]*=[ \t]*true[ \t]*(?:[;\r\n]|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TryGetLevel(string note, out int level)
        {
            level = 0;
            return !string.IsNullOrEmpty(note) && int.TryParse(LevelPattern.Match(note).Groups[1].Value,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out level);
        }
    }
}
