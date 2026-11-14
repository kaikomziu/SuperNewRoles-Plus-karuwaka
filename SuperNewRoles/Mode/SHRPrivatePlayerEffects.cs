using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.InnerNet.GameDataMessages;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal sealed class SHRHiddenSources
{
    private readonly Dictionary<object, Func<PlayerControl, bool>> sources = new();
    internal int Count => sources.Count;
    internal void Set(object source, Func<PlayerControl, bool> predicate) => sources[source] = predicate;
    internal void Remove(object source) => sources.Remove(source);
    internal bool Matches(PlayerControl viewer) => sources.Values.Any(predicate => predicate(viewer));
}

internal sealed class SHRPrivateSnapClock
{
    private ushort last;
    private bool known;
    internal ushort Next(ushort actual, bool restoring)
    {
        ushort candidate = unchecked((ushort)(actual + (restoring ? 513 : 512)));
        if (known && unchecked((short)(candidate - last)) <= 0) candidate = unchecked((ushort)(last + 1));
        last = candidate;
        known = true;
        return candidate;
    }
    internal void ReserveExit() { last = unchecked((ushort)(last + 128)); known = true; }
    internal int RestoreAdvance(ushort actual) => Math.Max(512, Math.Max(0, (int)unchecked((short)(last - actual))) + 256);
}

public static class SHRPrivatePlayerEffects
{
    internal static RpcCalls VentTransition(bool enter) => enter ? RpcCalls.EnterVent : RpcCalls.ExitVent;

    private sealed record HiddenViewer(PlayerControl Player, int VentId);
    private sealed record HiddenVent(ExPlayerControl Target, HiddenViewer[] Viewers);
    private static readonly Dictionary<byte, HiddenVent> Hidden = new();
    private static readonly Dictionary<byte, SHRHiddenSources> Requests = new();
    private sealed record PendingPosition(ExPlayerControl Target, int GameId, HashSet<PlayerControl> Viewers)
    {
        internal float Due;
    }
    private sealed record PrivateClock(ExPlayerControl Target, PlayerControl Viewer, SHRPrivateSnapClock Clock);
    private static readonly Dictionary<byte, PendingPosition> Restoring = new();
    private static readonly Dictionary<(byte Target, byte Viewer), PrivateClock> SnapClocks = new();

    internal static (float X, float Y) VentLanding(float x, float y, float ventOffsetX, float ventOffsetY, float colliderOffsetX, float colliderOffsetY)
        => (x + ventOffsetX - colliderOffsetX, y + ventOffsetY - colliderOffsetY);

    internal static bool ScientistShouldHide(bool self, bool vanilla, bool impostor, bool dead, bool lighterCanSee, bool lighterActive, bool scientistIsImpostor = true)
        => !self && vanilla && !(impostor && scientistIsImpostor) && !dead && !(lighterCanSee && lighterActive);

    internal static void SetHidden(ExPlayerControl target, object source, bool hidden, Func<PlayerControl, bool> predicate)
    {
        if (AmongUsClient.Instance?.AmHost != true || target?.Data == null || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        if (hidden)
        {
            if (!Requests.TryGetValue(target.PlayerId, out var requests)) Requests[target.PlayerId] = requests = new();
            requests.Set(source, predicate);
        }
        else if (Requests.TryGetValue(target.PlayerId, out var requests))
        {
            requests.Remove(source);
            if (requests.Count == 0) Requests.Remove(target.PlayerId);
        }
        RefreshHidden(target);
    }

    internal static void RefreshHidden(ExPlayerControl target)
    {
        if (AmongUsClient.Instance?.AmHost != true || target?.Data == null || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        if (!Requests.TryGetValue(target.PlayerId, out var requests) || requests.Count == 0 || target.IsDead() || target.Data.Disconnected)
        {
            HideInVent(target, false);
            return;
        }
        if (ShipStatus.Instance?.AllVents == null || target.MyPhysics == null || target.NetTransform == null) return;
        var vents = ShipStatus.Instance.AllVents.Where(v => v != null).ToArray();
        if (vents.Length == 0) return;
        var wanted = PlayerControl.AllPlayerControls.ToArray().Where(p => p?.Data != null && !p.Data.Disconnected
            && requests.Matches(p)).ToArray();
        Hidden.TryGetValue(target.PlayerId, out var previous);
        var old = previous?.Viewers ?? Array.Empty<HiddenViewer>();
        var current = wanted.Select(p => old.FirstOrDefault(v => v.Player == p)
            ?? new HiddenViewer(p, vents.OrderByDescending(v => Vector2.Distance(v.transform.position, p.GetTruePosition())).First().Id)).ToArray();
        Hidden[target.PlayerId] = new HiddenVent(target, current);
        foreach (var viewer in old.Where(v => !wanted.Contains(v.Player)))
            if (viewer.Player?.Data != null && !viewer.Player.Data.Disconnected && !target.Player.inVent)
            {
                SendVent(target, viewer.Player, viewer.VentId, false);
                RestorePosition(target, viewer.Player);
            }
        foreach (var viewer in current.Where(v => !old.Any(o => o.Player == v.Player)))
            SendVent(target, viewer.Player, viewer.VentId, true);
    }

    internal static bool IsHidden(ExPlayerControl target) => target != null && Hidden.ContainsKey(target.PlayerId);

    internal static bool IsHiddenFrom(ExPlayerControl target, PlayerControl viewer)
        => target != null && Hidden.TryGetValue(target.PlayerId, out var state)
            && state.Viewers.Any(v => v.Player == viewer);

    internal static bool ShouldHideFrom(bool isSelf, bool vanillaGuest, bool impostor)
        => !isSelf && vanillaGuest && !impostor;

    internal static void HideInVent(ExPlayerControl target, bool hidden)
    {
        if (AmongUsClient.Instance?.AmHost != true || target?.Player == null || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        if (hidden)
        {
            SetHidden(target, target, true, viewer => ShouldHideFrom(viewer == target.Player,
                SHRPlayerOptions.IsVanillaGuest(viewer), ((ExPlayerControl)viewer).IsImpostor()));
            return;
        }
        if (!hidden)
        {
            Requests.Remove(target.PlayerId);
            if (!Hidden.Remove(target.PlayerId, out var state)) return;
            foreach (var viewer in state.Viewers)
                if (viewer.Player?.Data != null && !viewer.Player.Data.Disconnected && !target.Player.inVent)
                    SendVent(target, viewer.Player, viewer.VentId, false);
            foreach (var viewer in state.Viewers) RestorePosition(target, viewer.Player);
            return;
        }
    }

    private static void RestorePosition(ExPlayerControl target, PlayerControl viewer)
    {
        if (target?.Player == null || viewer == null || AmongUsClient.Instance == null) return;
        int gameId = AmongUsClient.Instance.GameId;
        if (!Restoring.TryGetValue(target.PlayerId, out var pending) || pending.Target != target || pending.GameId != gameId)
            Restoring[target.PlayerId] = pending = new PendingPosition(target, gameId, new());
        pending.Viewers.Add(viewer);
        pending.Due = Time.unscaledTime + 0.65f;
    }

    private static void RestorePositions()
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || client.GameState != InnerNetClient.GameStates.Started || client.IsGameOver)
        {
            Restoring.Clear();
            SnapClocks.Clear();
            return;
        }
        foreach (var pair in Restoring.ToArray())
        {
            var pending = pair.Value;
            var target = pending.Target;
            if (pending.GameId != client.GameId || target?.Data == null || target.Data.Disconnected || target.IsDead())
            {
                Restoring.Remove(pair.Key);
                continue;
            }
            if (Time.unscaledTime < pending.Due || MeetingHud.Instance != null || ExileController.Instance != null
                || SHRAntiBlackout.Active || target.Player.inVent || target.NetTransform == null) continue;
            Restoring.Remove(target.PlayerId);
            if (!pending.Viewers.Any(viewer => viewer?.Data != null && !viewer.Data.Disconnected && !IsHiddenFrom(target, viewer))) continue;
            int advance = SnapClocks.Values.Where(value => value.Target == target)
                .Select(value => value.Clock.RestoreAdvance(target.NetTransform.lastSequenceId)).DefaultIfEmpty(512).Max();
            SHRVanillaRpcRouter.Teleport(target, target.transform.position, force: true, sequenceAdvance: (ushort)Math.Min(32760, advance));
            foreach (var key in SnapClocks.Where(pair => pair.Value.Target == target).Select(pair => pair.Key).ToArray()) SnapClocks.Remove(key);
        }
    }

    private static void SendVent(ExPlayerControl target, PlayerControl viewer, int ventId, bool enter)
    {
        int id = AmongUsClient.Instance.GetClientIdFromCharacter(viewer);
        if (id < 0 || target.MyPhysics == null || target.NetTransform == null) return;
        var vent = ShipStatus.Instance?.AllVents?.FirstOrDefault(v => v != null && v.Id == ventId);
        if (enter && vent == null) return;
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            writer.StartMessage(Tags.GameDataTo);
            writer.Write(AmongUsClient.Instance.GameId);
            writer.WritePacked(id);
            if (enter)
            {
                Vector2 offset = target.Player.Collider != null ? target.Player.Collider.offset : Vector2.zero;
                var landing = VentLanding(vent.transform.position.x, vent.transform.position.y, vent.Offset.x, vent.Offset.y, offset.x, offset.y);
                WriteSnap(new Vector2(landing.X, landing.Y), false);
            }
            writer.StartMessage((byte)GameDataTypes.RpcFlag);
            writer.WritePacked(target.MyPhysics.NetId);
            writer.Write((byte)VentTransition(enter));
            if (enter) new RpcEnterVentMessage(target.MyPhysics.NetId, ventId).SerializeRpcValues(writer);
            else new RpcExitVentMessage(target.MyPhysics.NetId, ventId).SerializeRpcValues(writer);
            writer.EndMessage();
            if (!enter) WriteSnap(target.transform.position, true);
            writer.EndMessage();
            AmongUsClient.Instance.SendOrDisconnect(writer);
        }
        finally { writer.Recycle(); }

        void WriteSnap(Vector2 position, bool restoring)
        {
            writer.StartMessage((byte)GameDataTypes.RpcFlag);
            writer.WritePacked(target.NetTransform.NetId);
            writer.Write((byte)RpcCalls.SnapTo);
            WriteSnapValues(writer, target, position, restoring, viewer);
            writer.EndMessage();
        }
    }

    internal static void SnapFor(ExPlayerControl target, PlayerControl viewer, Vector2 position, bool restoring = false)
    {
        if (target?.NetTransform == null || viewer?.Data == null || viewer.Data.Disconnected) return;
        int id = AmongUsClient.Instance.GetClientIdFromCharacter(viewer);
        if (id < 0) return;
        var writer = AmongUsClient.Instance.StartRpcImmediately(target.NetTransform.NetId, (byte)RpcCalls.SnapTo, SendOption.Reliable, id);
        WriteSnapValues(writer, target, position, restoring);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    private static void WriteSnapValues(MessageWriter writer, ExPlayerControl target, Vector2 position, bool restoring, PlayerControl viewer = null)
    {
        NetHelpers.WriteVector2(position, writer);
        if (viewer == null)
        {
            writer.Write(unchecked((ushort)(target.NetTransform.lastSequenceId + (restoring ? 35 : 34))));
            return;
        }
        var key = (target.PlayerId, viewer.PlayerId);
        if (!SnapClocks.TryGetValue(key, out var clock) || clock.Target != target || clock.Viewer != viewer)
            SnapClocks[key] = clock = new PrivateClock(target, viewer, new());
        writer.Write(clock.Clock.Next(target.NetTransform.lastSequenceId, restoring));
        if (restoring) clock.Clock.ReserveExit();
    }

    internal static void Restore()
    {
        foreach (var state in Hidden.Values.ToArray()) HideInVent(state.Target, false);
        Hidden.Clear();
        Requests.Clear();
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class RestoreUpdatePatch { public static void Postfix() => RestorePositions(); }
}
