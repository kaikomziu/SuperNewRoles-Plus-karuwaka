using System.Collections.Generic;
using HarmonyLib;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Neutral;
using UnityEngine;

namespace SuperNewRoles.Mode;

public static class SHRVultureReportNotice
{
    private static readonly Dictionary<byte, object> pending = new();
    internal static string Text(byte playerId) => pending.ContainsKey(playerId) ? ModHelpers.Cs(Vulture.Instance.RoleColor, "×") : "";

    [CustomRPC]
    public static void RpcBlocked(ExPlayerControl player)
    {
        if (!ModeManager.IsMode(ModeId.SuperHostRoles) || player?.Data == null) return;
        var token = new object();
        pending[player.PlayerId] = token;
        NameText.UpdateNameInfo(player);
        SHRRoleNameDisplay.Refresh();
        new LateTask(() =>
        {
            if (!pending.TryGetValue(player.PlayerId, out var current) || current != token) return;
            pending.Remove(player.PlayerId);
            if (player.Player == null || player.Data == null) return;
            NameText.UpdateNameInfo(player);
            SHRRoleNameDisplay.Refresh();
        }, 1f, "SHR expired eaten body report notice");
    }

    [HarmonyPatch(typeof(NameText), nameof(NameText.UpdateNameInfo))]
    public static class NamePatch
    {
        public static void Postfix(ExPlayerControl player)
        {
            if (!ModeManager.IsMode(ModeId.SuperHostRoles) || player?.Player?.cosmetics?.nameText == null) return;
            string text = Text(player.PlayerId);
            if (text.Length != 0) player.cosmetics.nameText.text += " " + text;
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGame))]
    public static class ResetPatch { public static void Prefix() => pending.Clear(); }
}
