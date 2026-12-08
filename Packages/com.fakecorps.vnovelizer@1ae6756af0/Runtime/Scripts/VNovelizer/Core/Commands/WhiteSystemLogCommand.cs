using System.Globalization;
using VNovelizer.Core.API;

namespace VNovelizer.Core.Commands
{
    /// <summary>以纯白底显示本行的逐行系统日志。</summary>
    public sealed class WhiteSystemLogCommand : VNCommand
    {
        internal const string Name = "whitesystemlog";
        internal const string DialogueEventKey = "whiteSystemLog";
        internal const string DialogueArgumentsKey = "whiteSystemLogArguments";
        internal const string Animate = "animate";

        public override string CommandName => Name;

        public override bool Execute(string args)
        {
            Simulate(args);
            EventCenter.GetInstance().EventTrigger(VNGameEvents.ChangeBackground, Name);
            return true;
        }

        public override void Simulate(string args)
        {
            VNAPI.UpdateBGData(Name);
        }

        internal static void ParsePause(string arguments, out string pauseAfter, out float seconds)
        {
            pauseAfter = null;
            seconds = 0f;
            if (string.IsNullOrWhiteSpace(arguments)) return;

            int separator = arguments.LastIndexOf(',');
            if (separator <= 0) return;

            string marker = arguments.Substring(0, separator).Trim();
            if (marker.Length == 0 ||
                !float.TryParse(arguments.Substring(separator + 1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float duration) ||
                duration <= 0f || float.IsNaN(duration) || float.IsInfinity(duration)) return;

            pauseAfter = marker;
            seconds = duration;
        }
    }
}
