using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal static class SHRSpawnPositionGuard
{
    private sealed record Snapshot(ExPlayerControl Player, Vector2 Position, int Game, float Until, string Reason);
    private static readonly Dictionary<byte, Snapshot> Pending = new();

    internal static bool IsAirshipWaitingPosition(float x, float y)
        => (x + 25f) * (x + 25f) + (y - 40f) * (y - 40f) <= 1f;

    private static bool InGameplay => AmongUsClient.Instance?.AmHost == true
        && ModeManager.IsMode(ModeId.SuperHostRoles)
        && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started && !AmongUsClient.Instance.IsGameOver
        && GameOptionsManager.Instance?.CurrentGameOptions?.MapId == 4
        && MeetingHud.Instance == null && ExileController.Instance == null && !SHRAntiBlackout.Active;

    internal static void Capture(ExPlayerControl player, string reason)
    {
        if (!InGameplay || player?.Data == null || player.Data.Disconnected || player.IsDead()
            || SHRRoleAssignment.IsInitializing(player.Player) || player.Player.inVent || player.Player.walkingToVent
            || player.Player.onLadder || player.Player.inMovingPlat || SHRPrivatePlayerEffects.IsHidden(player)) return;
        Vector2 position = player.transform.position;
        if (IsAirshipWaitingPosition(position.x, position.y)) return;
        Pending[player.PlayerId] = new(player, position, AmongUsClient.Instance.GameId, Time.unscaledTime + 2f, reason);
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static class UpdatePatch
    {
        public static void Postfix()
        {
            if (Pending.Count == 0) return;
            if (!InGameplay) { Pending.Clear(); return; }
            foreach (var entry in Pending.ToArray())
            {
                var snapshot = entry.Value;
                var player = snapshot.Player;
                if (snapshot.Game != AmongUsClient.Instance.GameId || Time.unscaledTime > snapshot.Until
                    || player?.Data == null || player.Data.Disconnected || ExPlayerControl.ById(entry.Key) != player)
                {
                    Pending.Remove(entry.Key);
                    continue;
                }
                Vector2 position = player.transform.position;
                if (!IsAirshipWaitingPosition(position.x, position.y)) continue;
                Pending.Remove(entry.Key);
                if (player.Player.inVent || player.Player.walkingToVent || player.Player.onLadder || player.Player.inMovingPlat
                    || SHRPrivatePlayerEffects.IsHidden(player)) continue;
                Logger.Info($"Recovering waiting-room regression player={player.PlayerId} reason={snapshot.Reason} from={position} to={snapshot.Position}", "SHR.Position");
                SHRVanillaRpcRouter.Teleport(player, snapshot.Position, force: true, allowDead: true);
            }
        }
    }

    internal static void Clear() => Pending.Clear();
}
