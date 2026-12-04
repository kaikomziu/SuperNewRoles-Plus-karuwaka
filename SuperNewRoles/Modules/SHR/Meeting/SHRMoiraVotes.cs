using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Crewmate;
using SuperNewRoles.Roles.Neutral;

namespace SuperNewRoles.Mode;

internal sealed class SHRMoiraSelection
{
    internal enum Action { Vote, Arm, Select, Clear, Cancel, Swap }
    internal bool Armed { get; private set; }
    internal byte? First { get; private set; }
    internal void ClearFirst() => First = null;
    internal Action Receive(byte source, byte target)
    {
        if (!Armed)
        {
            if (source != target) return Action.Vote;
            Armed = true;
            return Action.Arm;
        }
        if (source == target || target >= 252)
        {
            Armed = false;
            First = null;
            return Action.Cancel;
        }
        if (First == target) { First = null; return Action.Clear; }
        if (!First.HasValue) { First = target; return Action.Select; }
        Armed = false;
        return Action.Swap;
    }
}

public static class SHRMoiraVotes
{
    internal static void AnnounceSwap(ExPlayerControl first, ExPlayerControl second)
    {
        if (first?.Data == null || second?.Data == null) return;
        string firstName = SHRCamouflagerController.OriginalName(first.Player);
        string secondName = SHRCamouflagerController.OriginalName(second.Player);
        string text = ModTranslation.GetString("MoiraSwapText", firstName, secondName);
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer))
                SHRMeetingChat.Reply(viewer, text, ModTranslation.GetString("GuesserBigNewsTitle"));
        RpcSwapNews(firstName, secondName);
    }

    [CustomRPC]
    public static void RpcSwapNews(string first, string second)
    {
        if (!ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        SHRMeetingChat.ShowLocalSystemMessage(ModTranslation.GetString("MoiraSwapText", first, second),
            ModTranslation.GetString("GuesserBigNewsTitle"));
    }
    private static readonly Dictionary<byte, SHRMoiraSelection> Selections = new();
    internal static int[] RemapAppliedAfterRemoval(IEnumerable<int> applied, int removed)
        => applied.Where(index => index != removed).Select(index => index > removed ? index - 1 : index).OrderBy(index => index).ToArray();

    internal static string Status(ExPlayerControl player)
    {
        var ability = player.GetAbility<MoiraMeetingAbility>();
        if (ability == null) return "";
        string text = "";
        if (MeetingHud.Instance != null && Selections.TryGetValue(player.PlayerId, out var selection) && selection.Armed)
            text += " [" + (selection.First.HasValue && ExPlayerControl.ById(selection.First.Value)?.Player is { } selected
                ? SHRCamouflagerController.OriginalName(selected) : "◇") + "]";
        return text;
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote))]
    public static class VotePatch
    {
        public static bool Prefix(MeetingHud __instance, [HarmonyArgument(0)] PlayerId source, [HarmonyArgument(1)] PlayerId target)
        {
            if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
                || !SHRPlayerOptions.IsVanillaGuest(ExPlayerControl.ById(source)?.Player) || BalancerAbility.BalancingAbility != null) return true;
            var player = ExPlayerControl.ById(source);
            if (player?.Role != RoleId.Moira || !player.IsAlive() || player.GetAbility<MoiraMeetingAbility>() is not { CanUseSHR: true } ability) return true;
            if (!Selections.TryGetValue(source, out var selection)) Selections[source] = selection = new();
            if (selection.First.HasValue && ExPlayerControl.ById(selection.First.Value)?.Data?.Disconnected != false) selection.ClearFirst();
            if (selection.Armed && target < 252 && target != source && ExPlayerControl.ById(target)?.IsAlive() != true)
            {
                __instance.RpcClearVote(source);
                return false;
            }
            var action = selection.Receive(source, target);
            if (action == SHRMoiraSelection.Action.Vote) return true;
            __instance.RpcClearVote(source);
            if (action is SHRMoiraSelection.Action.Arm or SHRMoiraSelection.Action.Clear)
                SHRVoteAbilityInstructions.Send(player, "SHR.VoteAbility.MoiraFirst");
            else if (action == SHRMoiraSelection.Action.Select)
                SHRVoteAbilityInstructions.Send(player, "SHR.VoteAbility.Second");
            if (action == SHRMoiraSelection.Action.Swap)
            {
                ability.TryUseSHR(ExPlayerControl.ById(selection.First.Value), ExPlayerControl.ById(target));
                Selections.Remove(source);
            }
            SHRRoleNameDisplay.Refresh();
            return false;
        }
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Close))]
    public static class ClearPatch { public static void Prefix() => Selections.Clear(); }
}
