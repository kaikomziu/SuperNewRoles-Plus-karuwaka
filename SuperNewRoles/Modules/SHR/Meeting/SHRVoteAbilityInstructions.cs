using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Crewmate;
using SuperNewRoles.Roles.Neutral;

namespace SuperNewRoles.Mode;

internal static class SHRVoteAbilityInstructions
{
    internal static bool UsesSelfVote(RoleId role) => role is RoleId.MeetingSheriff or RoleId.Balancer or RoleId.Moira;

    internal static void Send(ExPlayerControl player, string key)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player?.Data == null || player.Data.Disconnected || !player.IsAlive()) return;
        SHRChatCommands.Reply(player.Player, ModTranslation.GetString(player.Role.ToString()), ModTranslation.GetString(key));
    }

    internal static void SendMeetingInstructions()
    {
        if (BalancerAbility.BalancingAbility != null || SHRBalancerMeeting.Active) return;
        foreach (var player in ExPlayerControl.ExPlayerControls)
        {
            if (player?.Data == null || player.Data.Disconnected || !player.IsAlive() || !UsesSelfVote(player.Role)) continue;
            bool available = player.Role switch
            {
                RoleId.MeetingSheriff => player.GetAbility<MeetingSheriffAbility>()?.CanShootSHR == true,
                RoleId.Balancer => SHRPlayerOptions.IsVanillaGuest(player.Player)
                    && player.GetAbility<BalancerAbility>() is { HasCount: true, isAbilityUsed: false },
                RoleId.Moira => SHRPlayerOptions.IsVanillaGuest(player.Player)
                    && player.GetAbility<MoiraMeetingAbility>()?.CanBeginSHR == true,
                _ => false,
            };
            if (available) Send(player, "SHR.VoteAbility.SelfVote");
        }
    }
}
