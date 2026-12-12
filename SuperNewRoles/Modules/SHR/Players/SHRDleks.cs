using AmongUs.GameOptions;
using HarmonyLib;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

/// <summary>
/// 反転Skeld（Dleks）。マップが Skeld のとき、設定した確率で開始時に反転Skeld に切り替える。
/// マップはホストが出す船の種類で決まるので、MOD なしの人もそのまま反転Skeld で遊べる。
/// </summary>
internal static class SHRDleks
{
    private static bool switched;

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
    public static class SwitchOnStartPatch
    {
        public static void Prefix()
        {
            var client = AmongUsClient.Instance;
            if (client == null || !client.AmHost || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
            var options = GameOptionsManager.Instance?.CurrentGameOptions;
            if (options == null || options.GetByte(ByteOptionNames.MapId) != 0) return;
            int percent = SHRModeOptions.SHRPlusDleksPercent;
            if (percent <= 0 || UnityEngine.Random.Range(0, 100) >= percent) return;
            options.SetByte(ByteOptionNames.MapId, 3);
            GameManager.Instance?.LogicOptions?.SyncOptions();
            switched = true;
            Logger.Info("反転Skeld に切り替えて開始します", "SHR.Dleks");
        }
    }

    // ロビーに戻ったら Skeld に戻す（次の試合でまた抽選する）
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class RestorePatch
    {
        public static void Postfix()
        {
            if (!switched) return;
            switched = false;
            var options = GameOptionsManager.Instance?.CurrentGameOptions;
            if (options == null || AmongUsClient.Instance?.AmHost != true) return;
            if (options.GetByte(ByteOptionNames.MapId) == 3) options.SetByte(ByteOptionNames.MapId, 0);
            GameManager.Instance?.LogicOptions?.SyncOptions();
        }
    }
}
