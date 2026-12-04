using System.Collections.Generic;
using InnerNet;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Modules.Events.Bases;
using UnityEngine;

namespace SuperNewRoles.Mode;

public static class SHRNunNotice
{
    private static readonly Dictionary<PlayerControl, float> Recipients = new();
    private static int gameId;
    private static float localUntil;
    private static EventListener<NameTextUpdateEventData> listener;
    private static string Message => "<color=#FF0000>" + ModTranslation.GetString("SHR.Nun.Moved") + "</color>";
    internal static void Init()
    {
        Recipients.Clear();
        localUntil = 0f;
        listener?.RemoveListener();
        listener = NameTextUpdateEvent.Instance.AddListener(data =>
        {
            if (data.Player?.AmOwner != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
                || AmongUsClient.Instance?.GameId != gameId || AmongUsClient.Instance.IsGameOver
                || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || Time.unscaledTime >= localUntil) return;
            NameText.AddNameText(data.Player, "\n" + Message);
        });
    }
    internal static bool WithinRange(float distance) => distance >= 0f && distance <= 6f;

    internal static string Text(PlayerControl viewer)
        => ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true
            && AmongUsClient.Instance.GameId == gameId && !AmongUsClient.Instance.IsGameOver
            && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started
            && viewer != null && Recipients.TryGetValue(viewer, out float until) && Time.unscaledTime < until
                ? Message : "";

    [CustomRPC]
    public static void RpcShowForPlayers(byte[] players)
    {
        var player = ExPlayerControl.LocalPlayer;
        if (player == null || !ModeManager.IsMode(ModeId.SuperHostRoles) || AmongUsClient.Instance == null
            || System.Array.IndexOf(players, player.PlayerId) < 0) return;
        gameId = AmongUsClient.Instance.GameId;
        localUntil = Time.unscaledTime + 1f;
        NameText.UpdateNameInfo(player);
        new LateTask(() => NameText.UpdateNameInfo(ExPlayerControl.LocalPlayer), 1f, "SHR local nun notice");
    }

    internal static void Show(Vector2 position)
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || client.GameState != InnerNetClient.GameStates.Started || client.IsGameOver) return;
        if (gameId != client.GameId) Recipients.Clear();
        gameId = client.GameId;
        var players = new List<byte>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player?.Data == null || player.Data.Disconnected || player.notRealPlayer
                || !WithinRange(Vector2.Distance(position, player.GetTruePosition()))) continue;
            Recipients[player] = Time.unscaledTime + 1f;
            players.Add(player.PlayerId);
        }
        RpcShowForPlayers(players.ToArray());
        SHRRoleNameDisplay.Refresh();
        new LateTask(SHRRoleNameDisplay.Refresh, 1f, "SHR nun notice");
    }
}
