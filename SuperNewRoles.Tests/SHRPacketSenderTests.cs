using System;
using System.Collections.Generic;
using System.Linq;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPacketSenderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SplittingPreservesRecipientsAndEveryChildInOrder(bool targeted)
    {
        byte[] header = targeted ? new byte[] { 0, 0, 6, 1, 2, 3, 4, 130, 1 }
            : new byte[] { 0, 0, 5, 1, 2, 3, 4 };
        var children = Enumerable.Range(0, 15).Select(index => Frame((byte)index,
            Enumerable.Repeat((byte)index, 180).ToArray())).ToArray();
        var input = header.Concat(children.SelectMany(child => child)).ToArray();
        SetLength(input);
        var packets = SHRPacketSender.Split(input);
        Assert.True(packets.Count > 1);
        var restored = new List<byte>();
        foreach (var packet in packets)
        {
            Assert.InRange(packet.Length, header.Length + 3, 1000);
            Assert.Equal(packet.Length - 3, packet[0] + (packet[1] << 8));
            Assert.Equal(header.Skip(2), packet.Skip(2).Take(header.Length - 2));
            restored.AddRange(packet.Skip(header.Length));
        }
        Assert.Equal(children.SelectMany(child => child), restored);
    }

    [Fact]
    public void SmallPacketsRemainUntouchedAndLargeChildrenRemainWhole()
    {
        var small = Frame(5, new byte[] { 1, 2, 3, 4 });
        Assert.Same(small, Assert.Single(SHRPacketSender.Split(small)));
        var child = Frame(2, new byte[1200]);
        var input = Frame(6, new byte[] { 1, 2, 3, 4, 1 }.Concat(child).ToArray());
        Assert.Equal(input, Assert.Single(SHRPacketSender.Split(input)));
    }

    [Fact]
    public void MalformedLargePacketsAreRejectedBeforeAnySend()
    {
        var input = Frame(5, new byte[1200]);
        input[7] = 255;
        input[8] = 255;
        Assert.Throws<FormatException>(() => SHRPacketSender.Split(input));
    }

    private static byte[] Frame(byte tag, byte[] payload)
    {
        var result = new byte[payload.Length + 3];
        result[2] = tag;
        payload.CopyTo(result, 3);
        SetLength(result);
        return result;
    }

    private static void SetLength(byte[] bytes)
    {
        bytes[0] = (byte)(bytes.Length - 3);
        bytes[1] = (byte)((bytes.Length - 3) >> 8);
    }
}
