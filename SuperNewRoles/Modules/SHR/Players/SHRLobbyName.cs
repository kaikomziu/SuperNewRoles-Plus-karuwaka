using AmongUs.Data;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// SHR で部屋を立てている間、ロビーにいるあいだだけホストの名前を「SHR|名前」にする。
/// 公開部屋の一覧にホスト名が出るので、SHR の部屋だと分かるようにするため。試合が始まる前に元の名前に戻す。
/// </summary>
internal static class SHRLobbyName
{
    internal const string Prefix = "SHR|";
    private static float nextCheck;

    private static string OriginalName => DataManager.Player.Customization.Name;

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class KeepPrefixPatch
    {
        public static void Postfix()
        {
            var client = AmongUsClient.Instance;
            if (client == null || !client.AmHost || client.GameState != InnerNetClient.GameStates.Joined
                || !ModeManager.IsMode(ModeId.SuperHostRoles) || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            var host = PlayerControl.LocalPlayer;
            if (host?.Data == null || string.IsNullOrEmpty(OriginalName)) return;
            // 開始のカウントダウン中は戻したままにする
            if (GameStartManager.Instance != null && GameStartManager.Instance.startState == GameStartManager.StartingStates.Countdown) return;
            string wanted = Prefix + OriginalName;
            if (host.Data.PlayerName != wanted) host.RpcSetName(wanted);
        }
    }

    // 開始ボタン（カウントダウン開始）で元の名前に戻す
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
    public static class RestoreOnStartPatch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            var host = PlayerControl.LocalPlayer;
            if (AmongUsClient.Instance?.AmHost != true || host?.Data == null || string.IsNullOrEmpty(OriginalName)) return;
            if (host.Data.PlayerName.StartsWith(SHRLobbyName.Prefix)) host.RpcSetName(OriginalName);
        }
    }

    // 念のため、試合開始時（開始演出）にも戻す
    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
    public static class RestoreOnIntroPatch
    {
        public static void Prefix()
        {
            var host = PlayerControl.LocalPlayer;
            if (AmongUsClient.Instance?.AmHost != true || host?.Data == null || string.IsNullOrEmpty(OriginalName)) return;
            if (host.Data.PlayerName.StartsWith(SHRLobbyName.Prefix)) host.RpcSetName(OriginalName);
        }
    }
}
