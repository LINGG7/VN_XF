using VNovelizer.Core.API;

namespace VNovelizer.Core.Commands
{
    /// <summary>切换到有红色浮光的纯黑背景，保留正常对白。</summary>
    public sealed class BlackFloatLightsCommand : VNCommand
    {
        public const string BackgroundName = "blackfloatlights";

        public override string CommandName => BackgroundName;

        public override bool Execute(string args)
        {
            Simulate(args);
            EventCenter.GetInstance().EventTrigger(VNGameEvents.ChangeBackground, BackgroundName);
            return true;
        }

        public override void Simulate(string args)
        {
            VNAPI.UpdateBGData(BackgroundName);
        }
    }
}
