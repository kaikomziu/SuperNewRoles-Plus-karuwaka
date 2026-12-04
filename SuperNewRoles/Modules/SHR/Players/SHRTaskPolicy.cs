using AmongUs.GameOptions;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;

namespace SuperNewRoles.Mode;

internal static class SHRTaskPolicy
{
    internal static bool ShowsProgress(bool shr, RoleId role, bool trigger, bool counts)
        => trigger && (counts || shr && role is RoleId.Safecracker or RoleId.Workperson);
    internal static bool ExcludesTasks(bool shr, AssignedTeamType team, RoleTypes? controls, bool canReturnToCrew)
        => shr && team == AssignedTeamType.Crewmate && !canReturnToCrew
            && controls is RoleTypes.Impostor or RoleTypes.Shapeshifter or RoleTypes.Phantom;

    internal static bool ExcludesTasks(ExPlayerControl player)
        => ModeManager.IsMode(ModeId.SuperHostRoles) && player?.roleBase != null
            && ExcludesTasks(true, player.roleBase.AssignedTeam, SHRRoleTypes.GetInitialRole(player.Role), player.Role == RoleId.Chief);
}
