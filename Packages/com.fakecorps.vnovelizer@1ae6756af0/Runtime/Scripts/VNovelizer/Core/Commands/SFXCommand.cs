using UnityEngine;

namespace VNovelizer.Core.Commands
{
    /// <summary>
    /// 异步播放可按名称停止的音效。格式为 sfx(play|loop|stop, 音效名)。
    /// </summary>
    public sealed class SFXCommand : VNCommand
    {
        public override string CommandName => "sfx";

        public override bool Execute(string args)
        {
            string[] parts = args?.Split(',');
            if (parts == null || parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1]))
            {
                Debug.LogWarning("[SFX] 格式为 sfx(play|loop|stop, 音效名)。");
                return false;
            }

            string action = parts[0].Trim().ToLowerInvariant();
            string name = parts[1].Trim();
            switch (action)
            {
                case "play":
                case "loop":
                    MusicManager.GetInstance().PlayScriptSFX(name, action == "loop");
                    return true;
                case "stop":
                    MusicManager.GetInstance().StopScriptSFX(name);
                    return true;
                default:
                    Debug.LogWarning($"[SFX] 不支持的操作：{action}。可用操作为 play、loop、stop。");
                    return false;
            }
        }
    }
}
