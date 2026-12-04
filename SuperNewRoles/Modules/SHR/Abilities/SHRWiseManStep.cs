using System;
using AmongUs.InnerNet.GameDataMessages;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal sealed class SHRWiseManStep
{
    private bool sending;
    private float nextFrame;
    internal static bool ShouldStep(bool active, bool walkEnabled, bool alive, bool meeting, bool blackout)
        => active && walkEnabled && alive && !meeting && !blackout;

    internal static void WriteFrames(ushort sequence, float x, float y, Action<ushort> writeSequence,
        Action<int> writeCount, Action<float, float> writePosition)
    {
        writeSequence(sequence);
        writeCount(1);
        writePosition(x + 0.01f, y);
    }

    internal void Update(ExPlayerControl player, Vector3 anchor, bool active, bool walkEnabled)
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || client.GameState != InnerNetClient.GameStates.Started || client.IsGameOver || player?.Data == null || player.Data.Disconnected)
        {
            sending = false;
            return;
        }
        bool meeting = MeetingHud.Instance != null || ExileController.Instance != null || HudManager.Instance?.IsIntroDisplayed != false;
        if (!ShouldStep(active, walkEnabled, player.IsAlive(), meeting, SHRAntiBlackout.Active))
        {
            if (sending && player.IsAlive() && !meeting && !SHRAntiBlackout.Active)
                SHRVanillaRpcRouter.Teleport(player, anchor, force: true);
            sending = false;
            return;
        }
        if (Time.unscaledTime < nextFrame) return;
        nextFrame = Time.unscaledTime + 0.1f;
        var net = player.NetTransform;
        ushort sequence = unchecked((ushort)(net.lastSequenceId + 128));
        bool hasViewer = false;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (viewer == player.Player || !SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            if (client.GetClientIdFromCharacter(viewer) < 0) continue;
            hasViewer = true;
            break;
        }
        if (!hasViewer) return;
        var writer = MessageWriter.Get(SendOption.None);
        try
        {
            writer.StartMessage(Tags.GameData);
            writer.Write(client.GameId);
            WriteStep(writer, net.NetId, sequence, anchor.x, anchor.y);
            writer.EndMessage();
            client.SendOrDisconnect(writer);
            net.SnapTo(anchor, unchecked((ushort)(sequence + 1)));
            sending = true;
        }
        finally { writer.Recycle(); }
    }

    internal static void WriteStep(MessageWriter writer, uint netId, ushort sequence, float x, float y)
    {
        writer.StartMessage((byte)GameDataTypes.RpcFlag);
        writer.WritePacked(netId);
        writer.Write((byte)RpcCalls.SnapTo);
        NetHelpers.WriteVector2(new Vector2(x, y), writer);
        writer.Write(sequence);
        writer.EndMessage();
        writer.StartMessage((byte)GameDataTypes.DataFlag);
        writer.WritePacked(netId);
        WriteFrames(unchecked((ushort)(sequence + 1)), x, y, value => writer.Write(value), value => writer.WritePacked(value),
            (px, py) => NetHelpers.WriteVector2(new Vector2(px, py), writer));
        writer.EndMessage();
    }
}
