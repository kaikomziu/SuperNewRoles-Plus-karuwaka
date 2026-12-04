using System;
using System.Collections.Generic;
using System.Linq;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.Roles.Impostor;

namespace SuperNewRoles.Mode;

internal static class SHRAbilityCountDisplay
{
    internal static string Format(IEnumerable<int> counts)
    {
        var values = counts.Where(count => count >= 0).ToArray();
        return string.Concat(values.Select(count => " (" + count + ")"));
    }

    internal static int? Remaining(AbilityBase ability, SHRBatchRoleAbility batch = null) => ability switch
    {
        StuntmanAbility or JumpDancerAbility or RepairSabotageAbility => null,
        NiceRedRidingHoodReviveAbility hood => hood.RemainingReviveCount,
        DoubleKillerAbility doubleKiller => doubleKiller.DoubleKillerAbilityData.DoubleKillerCount.HasValue ? doubleKiller.Count : null,
        ShiftActorAbility actor => actor.IsLimitUses ? batch?.DiscoveriesRemaining ?? actor.ShiftActorCount : null,
        JammerAbility jammer => jammer.SHRUsesRemaining,
        CustomButtonBase button when button is not IAbilityCount
            => button.showTextType == ShowTextType.ShowWithCount ? button.Count : null,
        IAbilityCount => ability.Count,
        _ => null,
    };

    internal static string GetText(ExPlayerControl player)
    {
        if (player?.roleBase == null) return "";
        var batch = player.GetAbility<SHRBatchRoleAbility>();
        return string.Concat(player.GetAbilities<AbilityBase>().Select(ability =>
        {
            int? count = Remaining(ability, batch);
            if (!count.HasValue || count.Value < 0) return "";
            var owner = Owner(ability.Parent) ?? player.roleBase;
            return ModHelpers.Cs(owner.RoleColor, Format([count.Value]));
        }));
    }

    internal static IRoleInformation Owner(AbilityParentBase parent) => parent switch
    {
        AbilityParentRole role => role.ParentRole,
        AbilityParentModifier modifier => modifier.ParentModifier,
        AbilityParentGhostRole ghost => ghost.ParentGhostRole,
        AbilityParentAbility ability => Owner(ability.ParentAbility?.Parent),
        _ => null,
    };
}
