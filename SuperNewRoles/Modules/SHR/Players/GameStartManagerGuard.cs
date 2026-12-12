using HarmonyLib;
using InnerNet;

namespace SuperNewRoles.Patches;

// ロビーの GameStartManager.Start が途中で失敗すると、そのオブジェクトが試合中も残り、
// 死亡時のチャット切り替え（ChatController.ForceClosed → ToggleButtonGlyphs）で例外が出て
// 死亡処理や会議画面が途中で止まる。試合中はこの2つを動かさないようにする。
[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.ToggleButtonGlyphs))]
public static class GameStartManagerGlyphGuard
{
    public static bool Prefix(GameStartManager __instance)
        => AmongUsClient.Instance != null && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Joined
            && __instance != null && __instance.StartButton != null;
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
public static class GameStartManagerUpdateGuard
{
    public static bool Prefix()
        => AmongUsClient.Instance == null || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started;
}
