using System;
using AmongUs.GameOptions;
using InnerNet;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.Roles.Neutral;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRNeutralActionAbility : AbilityBase
{
    private float readyAt;
    private bool initialized;
    private ExPlayerControl douseTarget;
    private float douseEnds;
    private RoleTypes lastControlRole = RoleTypes.Phantom;
    private bool ActionAvailable => Player.Role switch
    {
        RoleId.PartTimer => Player.GetAbility<PartTimerAbility>()?.Employer == null,
        RoleId.Cupid or RoleId.Truelover => Player.GetAbility<CreateLoversAbility>()?.Created != true,
        RoleId.PavlovsOwner => Player.GetAbility<PavlovsOwnerAbility>()?.HasRemainingDogCount() != false,
        _ => true,
    };
    internal RoleTypes ControlRole => ControlRoleFor(Player.Role, ActionAvailable);
    internal static RoleTypes ControlRoleFor(RoleId role, bool available)
        => !available && role is RoleId.PartTimer or RoleId.Cupid or RoleId.Truelover or RoleId.PavlovsOwner
            ? RoleTypes.Crewmate : RoleTypes.Phantom;
    internal static bool Supports(RoleId role) => role is RoleId.PartTimer or RoleId.FalseCharges or RoleId.Cupid or RoleId.Truelover or RoleId.Arsonist or RoleId.PavlovsOwner;
    internal float Remaining => douseTarget == null && Player.GetAbility<ArsonistAbility>()?.CanIgniteSHR == true ? 0f
        : Math.Max(0f, (douseTarget != null ? douseEnds : readyAt) - Time.unscaledTime);
    private float Cooldown => Player.Role switch
    {
        RoleId.PartTimer => Player.GetAbility<PartTimerAbility>()?.DefaultTimer ?? PartTimer.PartTimerInitialCooldown,
        RoleId.FalseCharges => FalseCharges.FalseChargesCoolTime,
        RoleId.Cupid => Cupid.CupidCoolTime,
        RoleId.Truelover => Truelover.TrueLoverCoolTime,
        RoleId.Arsonist => Arsonist.ArsonistDouseCooldown,
        RoleId.PavlovsOwner => PavlovsOwner.PavlovsOwnerSidekickCooldown,
        _ => 0f,
    };

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || !SHRPlayerOptions.IsVanillaGuest(player.Player) || !Supports(player.Role)
            || player.GetAbility<SHRNeutralActionAbility>() != null) return;
        player.AttachAbility(new SHRNeutralActionAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Phantom, _ => Use(), CanUse), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    private bool CanUse() => initialized && Player.IsAlive() && Remaining <= 0f && douseTarget == null
        && Player.GetAbility<CreateLoversAbility>()?.Created != true
        && (Player.Role != RoleId.PartTimer || Player.GetAbility<PartTimerAbility>()?.Employer == null)
        && HasTarget();

    private bool HasTarget()
    {
        if (Player.Role == RoleId.Arsonist) return Player.GetAbility<ArsonistAbility>()?.CanIgniteSHR == true || DouseTarget() != null;
        return TargetCustomButtonBase.SetTarget(onlyCrewmates: false, targetingPlayer: Player.Player,
            isTargetable: candidate => Player.GetAbility<CreateLoversAbility>()?.CanTargetSHR(candidate)
                ?? Player.GetAbility<PartTimerAbility>()?.IsTargetable?.Invoke(candidate)
                ?? Player.GetAbility<PavlovsOwnerAbility>()?.SidekickAbility?.CanCreateSidekickFor(candidate) ?? true) != null;
    }

    private void Use()
    {
        if (!CanUse()) return;
        bool used = Player.Role switch
        {
            RoleId.PartTimer => Player.GetAbility<PartTimerAbility>()?.TryEmploySHR() == true,
            RoleId.FalseCharges => Player.GetAbility<FalseChargesAbility>()?.TryUseSHR() == true,
            RoleId.Cupid or RoleId.Truelover => Player.GetAbility<CreateLoversAbility>()?.TryUseSHR() == true,
            RoleId.Arsonist => StartDousing(),
            RoleId.PavlovsOwner => CreateDog(),
            _ => false,
        };
        if (!used) return;
        readyAt = Time.unscaledTime + Cooldown;
        RefreshControlRole();
        SHRRoleNameDisplay.Refresh();
    }

    private void RefreshControlRole()
    {
        var role = ControlRole;
        if (lastControlRole == role || !Player.IsAlive()) return;
        lastControlRole = role;
        SHRRoleAssignment.RefreshChangedRole(Player);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: role == RoleTypes.Phantom);
    }

    private void Reset(bool initial)
    {
        douseTarget = null;
        readyAt = Time.unscaledTime + (initial ? SHRKillRequests.InitialCooldown(Cooldown, GameSettingOptions.InitialCooldown) : Cooldown);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance == null || HudManager.Instance.IsIntroDisplayed) return;
        if (!initialized) { initialized = true; Reset(true); }
        if (Player.IsAlive() && MeetingHud.Instance == null && ExileController.Instance == null && !SHRAntiBlackout.Active && !Player.IsWaitingSpawn())
            RefreshControlRole();
        if (douseTarget == null) return;
        if (!Player.IsAlive() || MeetingHud.Instance != null || ExileController.Instance != null || SHRAntiBlackout.Active
            || douseTarget.IsDead() || douseTarget.Data.Disconnected || DouseTarget() != douseTarget)
        {
            douseTarget = null;
            readyAt = Time.unscaledTime;
            if (Player.IsAlive()) SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: true);
            return;
        }
        if (Time.unscaledTime < douseEnds) return;
        ArsonistAbility.RpcDousePlayer(Player.GetAbility<ArsonistAbility>(), douseTarget);
        douseTarget = null;
        readyAt = Time.unscaledTime + Cooldown;
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: true);
        SHRRoleNameDisplay.Refresh();
    }

    private ExPlayerControl DouseTarget() => TargetCustomButtonBase.SetTarget(onlyCrewmates: false, targetingPlayer: Player.Player,
        isTargetable: target => Player.GetAbility<ArsonistAbility>()?.IsDousedSHR(target) == false);

    private bool StartDousing()
    {
        var arsonist = Player.GetAbility<ArsonistAbility>();
        if (arsonist == null) return false;
        if (arsonist.CanIgniteSHR) { ArsonistAbility.RpcIgniteAndWin(Player); return true; }
        douseTarget = DouseTarget();
        if (douseTarget == null) return false;
        douseEnds = Time.unscaledTime + Arsonist.ArsonistDouseDuration;
        return true;
    }

    private bool CreateDog()
    {
        var ability = Player.GetAbility<PavlovsOwnerAbility>()?.SidekickAbility;
        if (ability == null) return false;
        ExPlayerControl target = TargetCustomButtonBase.SetTarget(onlyCrewmates: false, targetingPlayer: Player.Player,
            isTargetable: ability.CanCreateSidekickFor);
        return target != null && ability.TryCreateSidekick(target);
    }

    internal string Status => Player.GetAbility<PartTimerAbility>() is { } part
        ? part.Employer is { } employer ? " [" + SHRCamouflagerController.OriginalName(employer.Player) + "]"
            : " (" + part.DeathTurnsRemaining + ")"
        : Player.GetAbility<PavlovsOwnerAbility>() is { } owner ? owner.SHRStatus
        : Player.GetAbility<ArsonistAbility>() is { } arsonist ? " " + arsonist.SHRStatus
            + (douseTarget != null ? " (" + Mathf.CeilToInt(Remaining) + ")" : "")
        : Player.GetAbility<CreateLoversAbility>() is { Created: false, _enabledTimeLimit: true } lovers
            ? " (" + Mathf.CeilToInt(lovers.TimeRemaining) + ")" : "";
}
