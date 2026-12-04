using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SuperNewRoles.Events;
using SuperNewRoles.Events.PCEvents;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal sealed class SHRVentTrapLedger
{
    private readonly HashSet<int> placed = new();
    private readonly HashSet<int> armed = new();
    internal bool Place(int vent) => placed.Add(vent) && armed.Add(vent);
    internal bool CanTrigger(int vent, bool owner) => !owner && armed.Contains(vent);
    internal bool Consume(int vent) => armed.Remove(vent);
}

internal sealed class SHRVentTrapStunClock
{
    private readonly Dictionary<byte, (float Until, int Serial)> entries = new();
    internal byte[] Players => entries.Keys.ToArray();
    internal float Remaining(byte id, float now) => entries.TryGetValue(id, out var entry) ? Math.Max(0f, entry.Until - now) : 0f;
    internal int Serial(byte id) => entries.TryGetValue(id, out var entry) ? entry.Serial : -1;
    internal void Set(byte id, float now, float duration, int serial) => entries[id] = (now + Math.Max(0f, duration), serial);
    internal bool Remove(byte id, int serial) => entries.TryGetValue(id, out var entry) && entry.Serial == serial && entries.Remove(id);
    internal void Clear() => entries.Clear();
}

public static class SHRVentTrapEffects
{
    private static readonly SHRVentTrapStunClock Clock = new();
    private static readonly Dictionary<byte, PlayerControl> Owners = new();
    private static int sequence;
    internal static bool IsStunned(PlayerControl player) => player?.Data != null && !player.Data.IsDead
        && Clock.Remaining(player.PlayerId, Time.unscaledTime) > 0f;

    internal static void Init()
    {
        Clear();
        MeetingStartEvent.Instance.AddListener(_ => Clear());
        FixedUpdateEvent.Instance.AddListener(() =>
        {
            foreach (var pair in Owners.ToArray())
            {
                var player = pair.Value;
                if (player?.Data == null || player.Data.IsDead || Clock.Remaining(pair.Key, Time.unscaledTime) <= 0f)
                {
                    RestoreOwner(pair.Key);
                    continue;
                }
                if (MeetingHud.Instance != null || ExileController.Instance != null) continue;
                player.moveable = false;
                player.MyPhysics.body.velocity = Vector2.zero;
            }
        });
        DieEvent.Instance.AddListener(data =>
        {
            int serial = data.player != null ? Clock.Serial(data.player.PlayerId) : -1;
            if (AmongUsClient.Instance?.AmHost == true && ModeManager.IsMode(ModeId.SuperHostRoles)
                && data.player != null && serial >= 0)
                RpcSetStun(data.player, 0f, serial, false);
        });
    }

    internal static void Stun(ExPlayerControl player, float duration)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || player?.IsAlive() != true) return;
        float remaining = Math.Max(duration, Clock.Remaining(player.PlayerId, Time.unscaledTime));
        int serial = ++sequence;
        int game = AmongUsClient.Instance.GameId;
        RpcSetStun(player, remaining, serial, true);
        new LateTask(() =>
        {
            if (AmongUsClient.Instance?.AmHost != true || AmongUsClient.Instance.GameId != game
                || player?.Data == null || Clock.Serial(player.PlayerId) != serial) return;
            RpcSetStun(player, 0f, serial, false);
        }, remaining, "SHR vent trap stun");
    }

    [CustomRPC]
    public static void RpcSetStun(ExPlayerControl player, float duration, int serial, bool active)
    {
        if (player?.Player == null) return;
        if (active)
        {
            Clock.Set(player.PlayerId, Time.unscaledTime, duration, serial);
            if (player.AmOwner)
            {
                if (!Owners.ContainsKey(player.PlayerId)) Owners[player.PlayerId] = player.Player;
                player.Player.moveable = false;
                player.MyPhysics.body.velocity = Vector2.zero;
                new CustomMessage(ModTranslation.GetString("VentTrapperStunMessage"), duration);
            }
        }
        else
        {
            if (!Clock.Remove(player.PlayerId, serial)) return;
            RestoreOwner(player.PlayerId);
        }
        if (AmongUsClient.Instance?.AmHost == true) SHRPlayerOptions.Send(player.Player);
        SHRRoleNameDisplay.Refresh();
    }

    private static void RestoreOwner(byte id)
    {
        if (!Owners.Remove(id, out var owner) || owner == null || owner.Data == null
            || owner.Data.IsDead || MeetingHud.Instance != null || ExileController.Instance != null) return;
        owner.moveable = true;
    }

    internal static void Clear()
    {
        if (AmongUsClient.Instance?.AmHost == true && ModeManager.IsMode(ModeId.SuperHostRoles))
            foreach (byte id in Clock.Players)
                if (ExPlayerControl.ById(id) is { } player) RpcSetStun(player, 0f, Clock.Serial(id), false);
        foreach (byte id in Owners.Keys.ToArray()) RestoreOwner(id);
        Clock.Clear();
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    public static class EndPatch { public static void Prefix() => Clear(); }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
    public static class DisconnectPatch
    {
        public static void Prefix()
        {
            foreach (byte id in Owners.Keys.ToArray()) RestoreOwner(id);
            Clock.Clear();
        }
    }
}
