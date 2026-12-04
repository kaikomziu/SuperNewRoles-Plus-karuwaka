using System;
using Hazel;
using InnerNet;

namespace SuperNewRoles.Mode;

internal sealed class SHRGameDataBatch : IDisposable
{
    private readonly AmongUsClient client;
    private readonly int game;
    private readonly int recipient;
    private readonly SendOption delivery;
    private MessageWriter packet;
    private bool disposed;

    internal SHRGameDataBatch(AmongUsClient client, int recipient, SendOption delivery = SendOption.Reliable)
    {
        this.client = client;
        game = client.GameId;
        this.recipient = recipient;
        this.delivery = delivery;
    }

    internal void Add(Action<MessageWriter> write)
    {
        if (disposed) throw new ObjectDisposedException(nameof(SHRGameDataBatch));
        var child = MessageWriter.Get(delivery);
        byte[] bytes;
        try { write(child); bytes = child.ToByteArray(false); }
        finally { child.Recycle(); }
        if (bytes.Length == 0) return;
        if (packet != null && packet.Length + bytes.Length > 1000) Flush();
        if (packet == null)
        {
            packet = MessageWriter.Get(delivery);
            packet.StartMessage(recipient < 0 ? Tags.GameData : Tags.GameDataTo);
            packet.Write(game);
            if (recipient >= 0) packet.WritePacked(recipient);
        }
        packet.Write(bytes);
    }

    internal void Flush()
    {
        if (packet == null) return;
        var outgoing = packet;
        packet = null;
        try
        {
            outgoing.EndMessage();
            if (AmongUsClient.Instance == client && client.GameId == game && client.AmHost && client.connection != null)
                client.SendOrDisconnect(outgoing);
        }
        finally { outgoing.Recycle(); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Flush();
    }
}
