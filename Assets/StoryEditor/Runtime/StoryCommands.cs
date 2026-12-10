using System;
using System.Globalization;
using System.Linq;

namespace VNStoryEditor
{
    internal sealed class StoryCommand
    {
        internal enum ValueKind { Text, Number, Seconds, Integer, Boolean, Position, Background, Sound, SoundAction, MusicGallery, Raw }

        internal readonly struct Argument
        {
            internal readonly string Label;
            internal readonly ValueKind Kind;
            internal readonly string Default;
            internal readonly bool Optional;

            internal Argument(string label, ValueKind kind, string defaultValue, bool optional)
            {
                Label = label;
                Kind = kind;
                Default = defaultValue;
                Optional = optional;
            }
        }

        internal readonly string Name;
        internal readonly string Description;
        internal readonly Argument[] Arguments;
        private readonly char separator;
        private readonly bool canJoin;

        private StoryCommand(string name, string description, Argument[] arguments, bool canJoin = true, char separator = ',')
        {
            Name = name;
            Description = description;
            Arguments = arguments;
            this.separator = separator;
            this.canJoin = canJoin;
        }

        internal string Label => $"{Name} · {Description}";

        internal static readonly StoryCommand[] All =
        {
            Action("bgfade", "背景淡入", Arg("背景", ValueKind.Background), Seconds("秒数", "1")),
            Action("blinkfocus", "眨眼切换背景", Arg("背景", ValueKind.Background), Arg("次数", ValueKind.Integer, "3")),
            Action("memoryblur", "模糊背景", Arg("背景", ValueKind.Background), Arg("模糊半径", ValueKind.Number, "8"), Seconds("淡入秒数", "1")),
            Action("blackfloatlights", "黑底红色浮光"),
            Standalone("blackfloattext", "黑幕浮动文字", Raw("淡入,文字淡变,停留,淡出,波幅,周期,保留黑底", optional: true)),
            Standalone("blacktransition", "黑场切换", Arg("图片", optional: true),
                Raw("宽,高,对齐,偏移X,偏移Y,音效,淡入,保持,淡出", optional: true)),
            Action("fadeblackin", "黑幕淡入", Seconds("秒数", "1")),
            Standalone("fadeblackout", "黑幕淡出并推进", Seconds("秒数", "1")),
            Action("whitesystemlog", "白底系统日志", Raw("animate 或 停顿标记,秒数", optional: true)),
            Action("shake", "震动", Arg("目标", defaultValue: "screen"), Seconds("秒数", "0.5"),
                Arg("强度", ValueKind.Number, "10"), Raw("频率,方向,间隔,次数", optional: true)),

            Action("charfadein", "立绘淡入", Position(), Seconds("秒数", "0.5")),
            Action("charfadeout", "立绘淡出", Position(), Seconds("秒数", "0.5")),
            Action("charflip", "立绘翻转", Position(), Arg("方向", optional: true)),
            Action("charjump", "立绘跳跃", Position(), Seconds("每跳秒数", "0.4"),
                Arg("次数", ValueKind.Integer, "1"), Arg("高度", ValueKind.Number, "30")),
            Action("charmove", "移动立绘", Position(), Arg("目标 X", ValueKind.Number, "120"),
                Arg("目标 Y", ValueKind.Number, "0"), Seconds("秒数", "0.5")),
            Action("charscale", "缩放立绘", Position(optional: true), Arg("倍率", ValueKind.Number, "1"), Seconds("秒数", "0.5")),
            Action("setchartrans", "设置立绘位置和缩放", Position(), Arg("目标 X", ValueKind.Number, "0"),
                Arg("目标 Y", ValueKind.Number, "0"), Arg("倍率", ValueKind.Number, "1")),

            Action("playsfx", "播放音效并等待", Arg("音效", ValueKind.Sound), Arg("次数", ValueKind.Integer, "1")),
            Action("sfx", "播放、循环或停止音效", Arg("动作", ValueKind.SoundAction, "play"), Arg("音效", ValueKind.Sound)),
            Standalone("playvideo", "播放视频", Arg("视频名"), Raw("结束命令", optional: true)),
            Action("playanim", "播放动画", Arg("动画名"), Raw("位置或坐标", "M"), Arg("循环（可空）", optional: true)),
            Action("stopanim", "停止动画", Arg("动画名")),
            Action("playparticle", "播放粒子", Arg("特效名")),
            Action("stopparticle", "停止粒子", Arg("特效名")),
            Action("playfilter", "开启滤镜", Arg("滤镜名")),
            Action("stopfilter", "关闭滤镜", Arg("滤镜名")),
            Action("memoryon", "开启回忆滤镜"),
            Action("memoryoff", "关闭回忆滤镜"),
            Action("tapeon", "开启录像带滤镜"),
            Action("tapeoff", "关闭录像带滤镜"),

            Action("showprompt", "显示提示", Arg("提示文字"), Seconds("秒数", "2")),
            Action("t_color", "设置本行文字颜色", Arg("红", ValueKind.Integer, "255"),
                Arg("绿", ValueKind.Integer, "255"), Arg("蓝", ValueKind.Integer, "255")),
            Action("t_size", "设置本行文字字号", Arg("字号", ValueKind.Number, "32")),
            Action("settextspeed", "设置打字速度", Seconds("秒／字", "0.05")),
            Action("setautospeed", "旧版自动播放速度（请用 config）", Seconds("秒数", "1")),
            new StoryCommand("config", "设置语音、打字或自动播放",
                new[] { Arg("设置项", defaultValue: "voice"), Arg("值", defaultValue: "true") }, separator: ':'),
            Standalone("hide", "切换界面隐藏"),

            Action("wait", "等待", Seconds("秒数", "0.5")),
            Standalone("parallel", "并行执行多条命令", Raw("用分号分隔命令", "wait(0.5);wait(1)")),
            Standalone("jump", "跳转到本章节点", Arg("目标 ID")),
            Standalone("loadscript", "跳转到其他章节", Arg("章节名"), Arg("起始 ID（可空）", optional: true)),
            new StoryCommand("choice", "添加剧情选项",
                new[] { Arg("选项文字"), Raw("点击后的命令", optional: true) }, canJoin: false, separator: '|'),
            Standalone("panorama", "打开全景观察", Arg("全景背景", ValueKind.Background),
                Arg("水平角", ValueKind.Number, "0"), Arg("俯仰角", ValueKind.Number, "0")),
            Standalone("panoramaChoice", "打开全景热点选择", Arg("全景背景", ValueKind.Background),
                Arg("水平角", ValueKind.Number, "0"), Arg("俯仰角", ValueKind.Number, "0"), Raw("名称|水平角|俯仰角|命令")),
            Standalone("exit", "退出到主菜单"),
            Standalone("unlockending", "解锁并显示结局", Arg("结局 ID")),

            Action("setboolflag", "记录布尔变量", Arg("变量名"), Arg("布尔值", ValueKind.Boolean, "true", optional: true)),
            Action("setintflag", "记录整数变量", Arg("变量名"), Arg("整数", ValueKind.Integer, "0")),
            Action("setstringflag", "记录文字变量", Arg("变量名"), Raw("文字值")),
            Action("unlockcg", "解锁 CG", Arg("CG 名称")),
            Action("unlockmusic", "解锁音乐", Arg("画廊曲目", ValueKind.MusicGallery)),
            Action("unlockscene", "解锁回想场景", Arg("场景名称"))
        };

        private static StoryCommand Action(string name, string description, params Argument[] args) => new StoryCommand(name, description, args);
        private static StoryCommand Standalone(string name, string description, params Argument[] args) => new StoryCommand(name, description, args, false);
        private static Argument Arg(string label, ValueKind kind = ValueKind.Text, string defaultValue = "", bool optional = false) =>
            new Argument(label, kind, defaultValue, optional);
        private static Argument Position(bool optional = false) => Arg(optional ? "位置（空=全部）" : "位置 L/M/R", ValueKind.Position, "M", optional);
        private static Argument Seconds(string label, string defaultValue) => Arg(label, ValueKind.Seconds, defaultValue);
        private static Argument Raw(string label, string defaultValue = "", bool optional = false) => Arg(label, ValueKind.Raw, defaultValue, optional);

        internal bool TryFormat(string[] values, out string command, out string error)
        {
            command = null;
            error = null;
            for (int i = 0; i < values.Length; i++)
            {
                Argument argument = Arguments[i];
                if (!IsValid(argument, values[i], separator))
                {
                    error = $"请检查「{argument.Label}」的参数。";
                    return false;
                }
            }

            int start = Name == "charscale" && values[0].Length == 0 ? 1 : 0;
            int end = Array.FindLastIndex(values, value => value.Length != 0) + 1;
            string args = string.Join(separator.ToString(), values, start, end - start);
            if (Name == "parallel" && (!StoryFlow.TrySplit(args, ';', out var actions) || actions.Count < 2 ||
                !actions.All(CanRunInParallel)))
            {
                error = "请用分号分隔至少两条可并行的演出命令。";
                return false;
            }

            command = $"{Name}({args})";
            return true;
        }

        private static bool IsValid(Argument argument, string value, char separator)
        {
            if (value.Length == 0) return argument.Optional;
            if (value.IndexOfAny(new[] { '\r', '\n' }) >= 0) return false;
            if (argument.Kind == ValueKind.Raw)
                return StoryFlow.TrySplit(value, '&', out _);
            if (value.IndexOfAny(new[] { '(', ')', separator, ';', '&' }) >= 0) return false;

            switch (argument.Kind)
            {
                case ValueKind.Number:
                case ValueKind.Seconds:
                    return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) &&
                        !float.IsNaN(number) && !float.IsInfinity(number) && (argument.Kind != ValueKind.Seconds || number >= 0);
                case ValueKind.Integer:
                    return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
                case ValueKind.Boolean:
                    return bool.TryParse(value, out _);
                case ValueKind.Position:
                    return value == "L" || value == "M" || value == "R";
                case ValueKind.SoundAction:
                    return value == "play" || value == "loop" || value == "stop";
                default:
                    return true;
            }
        }

        internal bool TryAppend(string existing, string command, bool together, out string result)
        {
            result = null;
            if (together && !canJoin) return false;
            if (string.IsNullOrWhiteSpace(existing))
            {
                result = command;
                return true;
            }
            if (!StoryFlow.TrySplit(existing, '&', out var actions)) return false;
            if (!together)
            {
                result = $"{existing}&{command}";
                return true;
            }

            string last = actions[actions.Count - 1];
            if (!CanRunInParallel(last)) return false;
            int start = existing.Length - last.Length;
            string previous = last.Trim();
            int open = previous.IndexOf('(');
            result = string.Equals(previous.Substring(0, open).Trim(), "parallel", StringComparison.OrdinalIgnoreCase)
                ? existing.Substring(0, start) + $"{previous.Substring(0, previous.Length - 1)};{command})"
                : existing.Substring(0, start) + $"parallel({previous};{command})";
            return true;
        }

        private static bool CanRunInParallel(string action)
        {
            action = action.Trim();
            int open = action.IndexOf('(');
            if (open < 1 || !action.EndsWith(")", StringComparison.Ordinal) ||
                !StoryFlow.TrySplit(action, '&', out var parts) || parts.Count != 1) return false;
            string name = action.Substring(0, open).Trim();
            if (string.Equals(name, "parallel", StringComparison.OrdinalIgnoreCase))
            {
                string args = action.Substring(open + 1, action.Length - open - 2);
                return StoryFlow.TrySplit(args, ';', out var children) && children.All(CanRunInParallel);
            }
            return All.Any(definition => definition.canJoin && string.Equals(definition.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
