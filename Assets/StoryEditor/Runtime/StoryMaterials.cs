using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VNStoryEditor
{
    public enum StoryMaterialKind { Background, Music, Sound }

    public sealed class StoryMaterialCue
    {
        public StoryMaterialKind Kind { get; internal set; }
        public string Key { get; internal set; } = "";
        public string Brief { get; internal set; } = "";
        public string Temporary { get; internal set; } = "";
        public string Final { get; internal set; } = "";
        public double Delay { get; internal set; }
        public double Fade { get; internal set; }
        internal int Slot = -1;
        internal string Applied = "";
    }

    public static class StoryMaterials
    {
        private static readonly HashSet<string> EndOfRow = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "choice", "jump", "loadscript", "blacktransition", "fadeblackout", "exit", "unlockending", "panorama", "panoramaChoice" };

        public static string KindName(StoryMaterialKind kind) => kind == StoryMaterialKind.Background ? "背景" :
            kind == StoryMaterialKind.Music ? "BGM" : "音效";

        public static string Seconds(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        public static bool TrySeconds(string text, out double seconds) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) &&
            seconds >= 0 && seconds <= float.MaxValue / 2d;

        public static string Timing(StoryMaterialCue cue)
        {
            if (cue.Kind == StoryMaterialKind.Music) return StoryBgm.Timing(cue.Applied);
            string delay = cue.Delay > 0 ? "等待 " + Seconds(cue.Delay) + " 秒，" : "";
            return cue.Kind == StoryMaterialKind.Background ? delay + "淡入 " + Seconds(cue.Fade) + " 秒" : delay + "播放一次";
        }

        public static bool Apply(StoryRow row, StoryMaterialCue existing, StoryMaterialKind kind, string key,
            string brief, string temporary, string final, double delay, double fade, out string error)
        {
            error = null;
            key = key.Trim();
            brief = brief.Trim();
            temporary = temporary.Trim();
            final = final.Trim();
            if (key.Length == 0 || brief.Length == 0)
                error = "请填写资源需求名和制作说明。";
            else if (!ValidName(key) || !ValidName(temporary) || !ValidName(final))
                error = "资源名中不能包含路径、括号、分号、逗号或命令分隔符。";
            else if (!TrySeconds(Seconds(delay), out delay) || !TrySeconds(Seconds(fade), out fade))
                error = "延迟和淡入时长需要填写非负数字。";
            else if (existing != null && (existing.Kind != kind || !row.Materials.Contains(existing)))
                error = "该资源占位已变动，请重新选择。";
            else if (kind == StoryMaterialKind.Music && existing == null && row.Materials.Any(cue => cue.Kind == kind))
                error = "本节点已有 BGM 占位，请编辑现有占位。";
            if (error != null) return false;

            if (kind == StoryMaterialKind.Music && existing == null && temporary.Length == 0)
                temporary = StoryBgm.ResourceName(row[StoryField.BGM]);
            string resource = final.Length == 0 ? temporary : final;
            var cue = existing ?? new StoryMaterialCue { Kind = kind };
            string applied;
            if (kind == StoryMaterialKind.Music)
            {
                string playback = row[StoryField.BGM].Trim();
                if (existing != null && !HasBinding(row, existing) && resource != StoryBgm.ResourceName(playback))
                {
                    error = "BGM 已换曲。请选择当前曲目重新绑定，或先在 BGM 设置中换回原曲。";
                    return false;
                }
                if (MusicManager.HasPlaybackOptions(playback) && !MusicManager.TryParseBgmCue(playback, out _, out _))
                {
                    error = "请先修正 BGM 栏中的播放区间。";
                    return false;
                }
                applied = StoryBgm.WithResource(playback, resource);
                row[StoryField.BGM] = applied;
            }
            else
            {
                applied = BuildCommand(kind, resource, delay, fade);
                if (!ReplaceCommands(row, cue, applied, out error)) return false;
            }
            cue.Key = key;
            cue.Brief = brief;
            cue.Temporary = temporary;
            cue.Final = final;
            cue.Delay = kind == StoryMaterialKind.Music ? 0 : delay;
            cue.Fade = kind == StoryMaterialKind.Background ? fade : 0;
            cue.Applied = applied;
            if (existing == null) row.Materials.Add(cue);
            return true;
        }

        internal static bool ValidName(string name) => name.IndexOfAny(new[]
            { '/', '\\', ':', '|', '(', ')', ',', ';', '&', '\r', '\n' }) < 0;

        private static string BuildCommand(StoryMaterialKind kind, string resource, double delay, double fade)
        {
            if (resource.Length == 0)
            {
                double duration = delay + (kind == StoryMaterialKind.Background ? fade : 0);
                return $"wait({Seconds(duration)})";
            }
            string before = delay > 0 ? $"wait({Seconds(delay)})&" : "";
            return before + (kind == StoryMaterialKind.Background ? $"bgfade({resource},{Seconds(fade)})" : $"sfx(play,{resource})");
        }

        private static bool ReplaceCommands(StoryRow row, StoryMaterialCue cue, string replacement, out string error)
        {
            error = null;
            if (!StoryFlow.TrySplit(row[StoryField.Command], '&', out List<string> parts))
            {
                error = "请先修正命令栏中未配对的括号。";
                return false;
            }
            if (parts.Count == 1 && string.IsNullOrWhiteSpace(parts[0])) parts.Clear();
            var old = cue.Applied.Length == 0 ? new List<string>() : StoryFlow.TrySplit(cue.Applied, '&', out var applied) ? applied : null;
            if (old == null)
            {
                error = "占位命令记录无效。";
                return false;
            }
            int slot = cue.Slot;
            if (old.Count > 0 && !Matches(parts, old, slot))
            {
                var matches = Enumerable.Range(0, parts.Count).Where(index => Matches(parts, old, index)).ToArray();
                slot = matches.Length == 1 ? matches[0] : -1;
                if (slot < 0)
                {
                    error = "原占位命令已被移动或修改，无法唯一定位。请先核对本行命令。";
                    return false;
                }
            }
            if (old.Count == 0)
            {
                int flow = parts.FindIndex(part =>
                {
                    int arguments = part.IndexOf('(');
                    return arguments > 0 && EndOfRow.Contains(part.Substring(0, arguments).Trim());
                });
                slot = flow < 0 ? parts.Count : flow;
            }
            StoryFlow.TrySplit(replacement, '&', out var next);
            if (replacement.Length == 0) next.Clear();
            parts.RemoveRange(slot, old.Count);
            parts.InsertRange(slot, next);
            int delta = next.Count - old.Count;
            foreach (var other in row.Materials)
            {
                if (other != cue && other.Kind != StoryMaterialKind.Music && other.Slot >= slot + old.Count)
                    other.Slot += delta;
            }
            cue.Slot = next.Count == 0 ? -1 : slot;
            row[StoryField.Command] = string.Join("&", parts);
            return true;
        }

        private static bool Matches(List<string> parts, List<string> expected, int start)
        {
            if (start < 0 || start + expected.Count > parts.Count) return false;
            for (int offset = 0; offset < expected.Count; offset++)
            {
                if (!string.Equals(parts[start + offset].Trim(), expected[offset].Trim(), StringComparison.Ordinal)) return false;
            }
            return true;
        }

        public static IEnumerable<(StoryDocument Chapter, int Row, int Cue)> All(IEnumerable<StoryDocument> chapters)
        {
            foreach (StoryDocument chapter in chapters)
            {
                for (int row = 0; row < chapter.Rows.Count; row++)
                    for (int cue = 0; cue < chapter.Rows[row].Materials.Count; cue++)
                        yield return (chapter, row, cue);
            }
        }

        public static bool IsReady(StoryRow row, StoryMaterialCue cue, Func<StoryMaterialKind, string, bool> available) =>
            cue.Final.Length > 0 && available(cue.Kind, cue.Final) && HasBinding(row, cue);

        public static bool HasBinding(StoryRow row, StoryMaterialCue cue)
        {
            if (cue.Kind == StoryMaterialKind.Music)
            {
                string playback = row[StoryField.BGM];
                string track = StoryBgm.ResourceName(playback);
                return playback == cue.Applied || track.Length > 0 && track == StoryBgm.ResourceName(cue.Applied);
            }
            if (cue.Applied.Length == 0) return true;
            if (!StoryFlow.TrySplit(row[StoryField.Command], '&', out var actual) ||
                !StoryFlow.TrySplit(cue.Applied, '&', out var expected)) return false;
            return Matches(actual, expected, cue.Slot) || Enumerable.Range(0, actual.Count).Count(i => Matches(actual, expected, i)) == 1;
        }

        internal static void WriteMusicPlayback(StoryRow row, string playback)
        {
            row[StoryField.BGM] = playback;
            StoryMaterialCue cue = row.Materials.Find(item => item.Kind == StoryMaterialKind.Music);
            if (cue != null && HasBinding(row, cue)) cue.Applied = playback;
        }
    }
}
