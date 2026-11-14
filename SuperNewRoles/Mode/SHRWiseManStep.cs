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
        bool sent = false;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (viewer == player.Player || !SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            int id = client.GetClientIdFromCharacter(viewer);
            if (id < 0) continue;
            var writer = MessageWriter.Get(SendOption.None);
            try
            {
                writer.StartMessage(Tags.GameDataTo);
                writer.Write(client.GameId);
                writer.WritePacked(id);
                writer.StartMessage((byte)GameDataTypes.RpcFlag);
                writer.WritePacked(net.NetId);
                writer.Write((byte)RpcCalls.SnapTo);
                NetHelpers.WriteVector2(anchor, writer);
                writer.Write(sequence);
                writer.EndMessage();
                writer.StartMessage((byte)GameDataTypes.DataFlag);
                writer.WritePacked(net.NetId);
                WriteFrames(unchecked((ushort)(sequence + 1)), anchor.x, anchor.y, value => writer.Write(value), value => writer.WritePacked(value),
                    (x, y) => NetHelpers.WriteVector2(new Vector2(x, y), writer));
                writer.EndMessage();
                writer.EndMessage();
                client.SendOrDisconnect(writer);
                sent = true;
            }
            finally { writer.Recycle(); }
        }
        if (sent)
        {
            sequence = unchecked((ushort)(sequence + 1));
            net.SnapTo(anchor, sequence);
            if (!player.AmOwner)
            {
                int ownerId = client.GetClientIdFromCharacter(player.Player);
                if (ownerId >= 0)
                {
                    var writer = client.StartRpcImmediately(net.NetId, (byte)RpcCalls.SnapTo, SendOption.Reliable, ownerId);
                    NetHelpers.WriteVector2(anchor, writer);
                    writer.Write(sequence);
                    client.FinishRpcImmediately(writer);
                }
            }
            sending = true;
        }
    }
}
