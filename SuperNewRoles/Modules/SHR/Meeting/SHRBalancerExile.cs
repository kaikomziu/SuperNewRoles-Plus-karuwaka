using AmongUs.InnerNet.GameDataMessages;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Crewmate;

namespace SuperNewRoles.Mode;

internal static class SHRBalancerExile
{
    private static PlayerControl carrier;
    private static string originalName;
    internal static byte? CarrierId => carrier?.PlayerId;
    internal static NetworkedPlayerInfo CarrierData => carrier?.Data;
    internal static bool UsesDoubleExile(bool tie, bool balancing, bool leftAlive, bool rightAlive)
        => tie && balancing && leftAlive && rightAlive;

    internal static string FormatName(string message) => message + "<size=0>";

    internal static bool Prepare(bool tie)
    {
        Clear();
        var ability = BalancerAbility.BalancingAbility;
        var left = ability?.SHRLeft;
        var right = ability?.SHRRight;
        if (!UsesDoubleExile(tie, ability != null, left?.Data is { IsDead: false, Disconnected: false },
            right?.Data is { IsDead: false, Disconnected: false })) return false;
        carrier = left;
        originalName = SHRCamouflagerController.OriginalName(carrier);
        return true;
    }

    internal static bool SendVotingComplete(MeetingHud meeting, PlayerControl viewer,
        Il2CppStructArray<MeetingHud.VoterState> states, bool wasOverruled, ushort overruleNonce)
    {
        if (carrier?.Data == null || carrier.Data.Disconnected || !SHRPlayerOptions.IsVanillaGuest(viewer)) return false;
        var client = AmongUsClient.Instance;
        int id = client.GetClientIdFromCharacter(viewer);
        if (id < 0) return false;
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            writer.StartMessage(Tags.GameDataTo);
            writer.Write(client.GameId);
            writer.WritePacked(id);
            writer.StartMessage((byte)GameDataTypes.RpcFlag);
            writer.WritePacked(carrier.NetId);
            writer.Write((byte)RpcCalls.SetName);
            new RpcSetNameMessage(carrier.NetId, carrier.Data.NetId,
                FormatName(ModTranslation.GetString("SHR.Balancer.DoubleExile"))).SerializeRpcValues(writer);
            writer.EndMessage();
            writer.StartMessage((byte)GameDataTypes.RpcFlag);
            writer.WritePacked(meeting.NetId);
            writer.Write((byte)RpcCalls.VotingComplete);
            new RpcVotingCompleteMessage(meeting.NetId, states, carrier.PlayerId, false, wasOverruled, overruleNonce).SerializeRpcValues(writer);
            writer.EndMessage();
            writer.EndMessage();
            client.SendOrDisconnect(writer);
        }
        finally { writer.Recycle(); }
        return true;
    }

    internal static void Restore()
    {
        var subject = carrier;
        string name = originalName;
        Clear();
        if (subject?.Data == null || AmongUsClient.Instance?.AmHost != true || name == null) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer))
                subject.RpcSetNamePrivate(subject == viewer ? SHRRoleNameDisplay.GetSelfDisplayName(subject) : name, viewer);
        SHRRoleNameDisplay.Refresh();
    }

    internal static void Clear()
    {
        carrier = null;
        originalName = null;
    }
}
