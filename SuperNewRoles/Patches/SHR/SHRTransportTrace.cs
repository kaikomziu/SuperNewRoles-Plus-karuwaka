using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal static class SHRTransportTrace
{
    private static readonly Dictionary<byte, int> Rpcs = new();
    private static readonly Dictionary<byte, int> Data = new();
    private static readonly Queue<string> Recent = new();
    private static int game;
    private static float until;
    private static int reliable;
    private static int unreliable;
    private static int bytes;
    private static int largest;
    private static int snapSamples;
    private sealed record PositionOperation(float Time, uint Source, uint? Target, int Recipient, string Operation);
    private static readonly Queue<PositionOperation> PositionOperations = new();

    internal static string PositionContext(uint netId)
        => string.Join("; ", PositionOperations.Where(entry => entry.Time >= Time.unscaledTime - 3f
                && (entry.Source == netId || entry.Target == netId)).TakeLast(8)
            .Select(entry => $"t={entry.Time:F2} {entry.Operation} recipient={entry.Recipient}"));

    internal static bool ShouldLogSnap(int sample, float x, float y)
        => sample < 128 || SHRSpawnPositionGuard.IsAirshipWaitingPosition(x, y);

    private static void RememberPositionOperation(uint source, int recipient, byte rpc, MessageReader reader)
    {
        if (rpc != (byte)RpcCalls.SetRole && rpc != (byte)RpcCalls.MurderPlayer
            && rpc != (byte)RpcCalls.Exiled && rpc != (byte)RpcCalls.ProtectPlayer) return;
        uint? target = null;
        string operation = ((RpcCalls)rpc).ToString();
        if (rpc == (byte)RpcCalls.SetRole) operation += $" role={reader.ReadUInt16()} override={reader.ReadBoolean()}";
        if (rpc is (byte)RpcCalls.MurderPlayer or (byte)RpcCalls.ProtectPlayer)
        {
            target = reader.ReadPackedUInt32();
            operation += $" source={source} target={target} value={reader.ReadInt32()}";
        }
        PositionOperations.Enqueue(new(Time.unscaledTime, source, target, recipient, operation));
        while (PositionOperations.Count > 256) PositionOperations.Dequeue();
    }

    [HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.SendOrDisconnect))]
    internal static class SendPatch
    {
        public static void Postfix(InnerNetClient __instance, MessageWriter msg, bool __runOriginal)
        {
            if (!__runOriginal || !__instance.AmHost || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
            if (game != __instance.GameId) { Reset(); game = __instance.GameId; }
            if (Time.unscaledTime >= until) Flush();
            if (msg.SendOption == SendOption.Reliable) reliable++; else unreliable++;
            bytes += msg.Length;
            largest = Math.Max(largest, msg.Length);
            var reader = MessageReader.Get(msg.ToByteArray(false));
            try
            {
                while (reader.Position < reader.Length)
                {
                    var outer = reader.ReadMessage();
                    try
                    {
                        if (outer.Tag is not (5 or 6)) continue;
                        outer.ReadInt32();
                        int recipient = outer.Tag == 6 ? outer.ReadPackedInt32() : -1;
                        while (outer.Position < outer.Length)
                        {
                            var child = outer.ReadMessage();
                            try
                            {
                                Data[child.Tag] = Data.GetValueOrDefault(child.Tag) + 1;
                                if (child.Tag != 2) continue;
                                uint netId = child.ReadPackedUInt32();
                                byte rpc = child.ReadByte();
                                Rpcs[rpc] = Rpcs.GetValueOrDefault(rpc) + 1;
                                RememberPositionOperation(netId, recipient, rpc, child);
                                if (rpc == (byte)RpcCalls.SnapTo)
                                {
                                    var position = NetHelpers.ReadVector2(child);
                                    ushort sequence = child.ReadUInt16();
                                    if (ShouldLogSnap(snapSamples++, position.x, position.y))
                                        Logger.Info($"Outgoing SnapTo net={netId} recipient={recipient} position={position} sequence={sequence}", "SHR.Position");
                                }
                            }
                            finally { child.Recycle(); }
                        }
                    }
                    finally { outer.Recycle(); }
                }
            }
            catch (Exception error) { Logger.Warning($"Transport trace parse failed: {error.GetType().Name}", "SHR.Transport"); }
            finally { reader.Recycle(); }
        }
    }

    private static void Flush()
    {
        if (reliable + unreliable != 0)
        {
            string rpcs = string.Join(",", Rpcs.OrderByDescending(p => p.Value).Select(p => $"{(RpcCalls)p.Key}:{p.Value}"));
            string data = string.Join(",", Data.OrderBy(p => p.Key).Select(p => $"{p.Key}:{p.Value}"));
            string summary = $"t={Time.unscaledTime:F2} reliable={reliable} unreliable={unreliable} bytes={bytes} largest={largest} data=[{data}] rpc=[{rpcs}]";
            Recent.Enqueue(summary);
            while (Recent.Count > 3) Recent.Dequeue();
            Logger.Info(summary, "SHR.Transport");
        }
        Rpcs.Clear(); Data.Clear();
        reliable = unreliable = bytes = largest = 0;
        until = Time.unscaledTime + 1f;
    }

    private static void Reset()
    {
        Rpcs.Clear(); Data.Clear(); Recent.Clear();
        reliable = unreliable = bytes = largest = 0;
        until = 0f;
        snapSamples = 0;
        PositionOperations.Clear();
    }

    [HarmonyPatch(typeof(CustomNetworkTransform), nameof(CustomNetworkTransform.HandleRpc))]
    internal static class ReceivedSnapPatch
    {
        public static void Postfix(CustomNetworkTransform __instance, byte callId)
        {
            if (callId != (byte)RpcCalls.SnapTo || AmongUsClient.Instance?.AmHost != true
                || !ModeManager.IsMode(ModeId.SuperHostRoles) || __instance.myPlayer?.Data == null) return;
            var position = __instance.transform.position;
            if (!ShouldLogSnap(snapSamples++, position.x, position.y)) return;
            Logger.Info($"Received SnapTo player={__instance.myPlayer.PlayerId} net={__instance.NetId} position={__instance.transform.position} sequence={__instance.lastSequenceId}", "SHR.Position");
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
    internal static class DisconnectPatch
    {
        public static void Prefix()
        {
            Flush();
            foreach (string summary in Recent) Logger.Info("Before disconnect " + summary, "SHR.Transport");
            Reset();
        }
    }
}
