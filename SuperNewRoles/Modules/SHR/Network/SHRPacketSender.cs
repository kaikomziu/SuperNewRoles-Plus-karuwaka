using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

public static class SHRPacketSender
{
    [ThreadStatic] private static bool sending;
    public static bool IsSending => sending;

    internal static IReadOnlyList<byte[]> Split(byte[] bytes, int limit = 1000)
    {
        if (limit < 16) throw new ArgumentOutOfRangeException(nameof(limit));
        if (bytes.Length <= limit) return new[] { bytes };
        var packets = new List<byte[]>();
        int position = 0;
        while (position < bytes.Length)
        {
            if (bytes.Length - position < 3) throw new FormatException("Incomplete message header");
            int end = position + 3 + bytes[position] + (bytes[position + 1] << 8);
            if (end > bytes.Length) throw new FormatException("Incomplete message payload");
            byte tag = bytes[position + 2];
            if (tag is not (5 or 6))
            {
                packets.Add(bytes.AsSpan(position, end - position).ToArray());
                position = end;
                continue;
            }
            int headerEnd = position + 7;
            if (headerEnd > end) throw new FormatException("Missing game identifier");
            if (tag == 6)
            {
                int count = 0;
                byte value;
                do
                {
                    if (headerEnd >= end || count++ == 5) throw new FormatException("Invalid recipient identifier");
                    value = bytes[headerEnd++];
                } while ((value & 128) != 0);
            }
            var output = new List<byte>(limit);
            output.AddRange(bytes.AsSpan(position, headerEnd - position).ToArray());
            int child = headerEnd;
            while (child < end)
            {
                if (end - child < 3) throw new FormatException("Incomplete game data header");
                int length = 3 + bytes[child] + (bytes[child + 1] << 8);
                if (child + length > end) throw new FormatException("Incomplete game data payload");
                if (output.Count + length > limit && output.Count > headerEnd - position)
                {
                    Save();
                    output.Clear();
                    output.AddRange(bytes.AsSpan(position, headerEnd - position).ToArray());
                }
                output.AddRange(bytes.AsSpan(child, length).ToArray());
                child += length;
            }
            Save();
            position = end;

            void Save()
            {
                int payload = output.Count - 3;
                output[0] = (byte)payload;
                output[1] = (byte)(payload >> 8);
                packets.Add(output.ToArray());
            }
        }
        return packets;
    }

    [HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.SendOrDisconnect))]
    public static class SendPatch
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(InnerNetClient __instance, MessageWriter msg)
        {
            if (sending || !__instance.AmHost || !ModeManager.IsMode(ModeId.SuperHostRoles)
                || msg.SendOption != SendOption.Reliable || msg.Length <= 1000) return true;
            IReadOnlyList<byte[]> packets;
            try { packets = Split(msg.ToByteArray(false)); }
            catch (FormatException error)
            {
                Logger.Error($"SHR packet parsing failed: {error.Message}");
                return true;
            }
            try
            {
                sending = true;
                foreach (var packet in packets)
                {
                    if (__instance.connection == null) break;
                    var writer = MessageWriter.Get(msg.SendOption);
                    try
                    {
                        writer.Write(packet);
                        __instance.SendOrDisconnect(writer);
                    }
                    finally { writer.Recycle(); }
                }
            }
            finally { sending = false; }
            Logger.Info($"Split bytes={msg.Length} packets={packets.Count}", "SHR.Transport");
            return false;
        }
    }
}
