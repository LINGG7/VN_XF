using System.Collections.Generic;
using System.Globalization;

namespace VNStoryEditor
{
    internal static class StoryBgm
    {
        internal static bool IsControl(string value) => value == "" || value == "stop" || value == "pause" || value == "resume";

        internal static string ResourceName(string cue) => MusicManager.TryParseBgmCue(cue, out string name, out _) && !IsControl(name) ? name : "";

        internal static string Seconds(float? seconds) => seconds?.ToString("R", CultureInfo.InvariantCulture) ?? "";

        internal static string LoopLabel(bool? loop) => loop == true ? "循环" : loop == false ? "播一次" : "默认";

        internal static bool TryFormat(string track, string start, string end, bool? loop, out string cue, out string error)
        {
            cue = null;
            error = null;
            track = track.Trim();
            start = start.Trim();
            end = end.Trim();
            if (track.IndexOfAny(new[] { '\r', '\n' }) >= 0 || MusicManager.HasPlaybackOptions(track))
                error = "请在曲目栏填写资源名，播放区间在下方单独设置。";
            else if (IsControl(track) && (start.Length > 0 || end.Length > 0 || loop.HasValue))
                error = "请先选择音乐曲目，再设置播放区间。";

            float from = 0, to = 0;
            if (error == null && start.Length > 0 && !MusicManager.TryParseBgmSeconds(start, out from))
                error = "起播位置需要填写非负秒数，例如 14 或 14.5。";
            if (error == null && end.Length > 0 && (!MusicManager.TryParseBgmSeconds(end, out to) || to <= from))
                error = "结束位置需要填写大于起播位置的秒数，或留空。";
            if (error != null) return false;

            cue = Format(track, start.Length > 0 ? from : (float?)null, end.Length > 0 ? to : (float?)null, loop);
            return true;
        }

        internal static string WithResource(string cue, string resource)
        {
            if (resource.Length == 0) return IsControl(cue) ? cue : "";
            if (!MusicManager.TryParseBgmCue(cue, out _, out var options)) return resource;
            return Format(resource, options.From, options.End, options.Loop);
        }

        internal static string Timing(string cue)
        {
            if (!MusicManager.TryParseBgmCue(cue, out _, out var options)) return "进入节点时切换";
            if (!options.From.HasValue && !options.End.HasValue && !options.Loop.HasValue) return "进入节点时切换";
            string start = $"从 {Seconds(options.From ?? 0)} 秒起播";
            string end = options.End.HasValue ? $"至 {Seconds(options.End)} 秒" : "至曲尾";
            if (options.Loop == true) return $"{start} · {end}后回到起点";
            if (options.End.HasValue || options.Loop == false) return $"{start} · {end}停止";
            return $"{start} · 曲尾后整曲循环";
        }

        private static string Format(string track, float? start, float? end, bool? loop)
        {
            var args = new List<string>(3);
            if (start.HasValue) args.Add($"from={Seconds(start)}s");
            if (end.HasValue) args.Add($"to={Seconds(end)}s");
            if (loop.HasValue) args.Add(loop.Value ? "loop=true" : "loop=false");
            return args.Count == 0 ? track : $"{track}({string.Join(", ", args)})";
        }
    }
}
