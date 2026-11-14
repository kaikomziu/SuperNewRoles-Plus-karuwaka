using System;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRWaveCannonJackalAbility : AbilityBase
{
    private bool initialized;
    private float sidekickReadyAt;
    internal float SidekickRemaining => Math.Max(0f, sidekickReadyAt - Time.unscaledTime);
    private JackalAbility Jackal => Player.GetAbility<JackalAbility>();

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player.Role != RoleId.WaveCannonJackal || !SHRPlayerOptions.IsVanillaGuest(player.Player)
            || player.GetAbility<SHRWaveCannonJackalAbility>() != null) return;
        player.AttachAbility(new SHRWaveCannonJackalAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Phantom,
            _ => Player.GetAbility<WaveCannonAbility>()?.SHRController?.TryStart(),
            () => initialized && Player.GetAbility<WaveCannonAbility>()?.SHRController?.CanStart == true), new AbilityParentAbility(this));
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => CreateSidekick(),
            () => initialized && SidekickRemaining <= 0f && FindTarget() != null
                && Player.GetAbility<WaveCannonAbility>()?.SHRController?.Busy != true), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, () =>
        {
            if (initialized || HudManager.Instance?.IsIntroDisplayed != false
                || AmongUsClient.Instance?.GameState != InnerNet.InnerNetClient.GameStates.Started) return;
            initialized = true;
            sidekickReadyAt = Time.unscaledTime + SHRKillRequests.InitialCooldown(Jackal?.JackData.SidekickCooldown ?? 0f,
                CustomOptions.Categories.GameSettingOptions.InitialCooldown);
        });
        SubscribeWithAbility(WrapUpEvent.Instance, _ => sidekickReadyAt = Time.unscaledTime + (Jackal?.JackData.SidekickCooldown ?? 0f));
    }

    private ExPlayerControl FindTarget() => Jackal?.SidekickAbility is { } sidekick
        ? TargetCustomButtonBase.SetTarget(targetingPlayer: Player.Player, isTargetable: sidekick.CanCreateSidekickFor) : null;

    private void CreateSidekick()
    {
        var target = FindTarget();
        if (target == null || Jackal?.SidekickAbility.TryCreateSidekick(target) != true) return;
        sidekickReadyAt = Time.unscaledTime + Jackal.JackData.SidekickCooldown;
        SHRRoleNameDisplay.Refresh();
    }
}
