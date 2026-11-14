using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Crewmate;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRSquidAbility : AbilityBase
{
    private readonly SHRCrewEffectTimer timer = new();
    private bool initialized;
    private float boostUntil;
    private bool boostWasActive;
    private SquidVigilanceAbility Squid => Player.GetAbility<SquidVigilanceAbility>();
    internal float Remaining => timer.Remaining(Time.unscaledTime);
    internal bool Boosting => Player.IsAlive() && Time.unscaledTime < boostUntil;
    internal float SpeedMultiplier => Squid?.Data.BoostSpeedMultiplier ?? 1f;
    internal static bool GuardsAgainst(bool active, RoleId attacker) => active && attacker != RoleId.OverKiller;

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player?.Role != RoleId.Squid || !SHRRoleTypes.HasImplementedSupport(RoleId.Squid)
            || player.GetAbility<SHRSquidAbility>() != null) return;
        player.AttachAbility(new SHRSquidAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        if (SHRPlayerOptions.IsVanillaGuest(Player.Player))
            Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => Activate(),
                () => initialized && Player.IsAlive() && !timer.Active && Remaining <= 0f), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(PreCalledMeetingEvent.Instance, _ => Clear());
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    internal void Activate()
    {
        if (!initialized || Squid == null || !Player.IsAlive() || timer.Active || Remaining > 0f) return;
        SquidVigilanceAbility.RpcSetVigilance(Squid, true);
    }

    internal void VigilanceChanged(bool active)
    {
        if (Squid == null) return;
        if (active)
        {
            if (!initialized || !SHRAbilityTriggerPatches.CanActivate(Player.Player)
                || !timer.Activate(Time.unscaledTime, Squid.Data.Duration))
            {
                SquidVigilanceAbility.RpcSetVigilance(Squid, false);
                return;
            }
        }
        else timer.Reset(Time.unscaledTime, Squid.Data.Cooldown);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    internal void GuardTriggered()
    {
        if (Squid == null) return;
        timer.Reset(Time.unscaledTime, Squid.Data.Cooldown);
        boostUntil = Time.unscaledTime + Squid.Data.BoostSpeedDuration;
        boostWasActive = Boosting;
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: true);
        SHRCrewRoleAbility.Flash(Player.Player, 0.5f);
    }

    private void Reset(bool initial)
    {
        if (Squid == null) return;
        float cooldown = initial ? SHRKillRequests.InitialCooldown(Squid.Data.Cooldown,
            CustomOptions.Categories.GameSettingOptions.InitialCooldown) : Squid.Data.Cooldown;
        timer.Reset(Time.unscaledTime, cooldown);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false
            || SHRAntiBlackout.Active || Squid == null) return;
        if (!initialized) { initialized = true; Reset(true); }
        if (Player.IsDead() || MeetingHud.Instance != null) { Clear(); return; }
        if (timer.Expire(Time.unscaledTime, Squid.Data.Cooldown)) SquidVigilanceAbility.RpcSetVigilance(Squid, false);
        bool boosting = Boosting;
        if (boosting == boostWasActive) return;
        boostWasActive = boosting;
        SHRPlayerOptions.Send(Player.Player);
    }

    private void Clear()
    {
        bool changed = timer.Active || boostWasActive;
        boostUntil = 0f;
        boostWasActive = false;
        if (Squid != null && Squid.isEffectActive) SquidVigilanceAbility.RpcSetVigilance(Squid, false);
        if (changed && AmongUsClient.Instance?.AmHost == true) SHRPlayerOptions.Send(Player.Player);
    }

    public override void DetachToAlls() => Clear();
}
