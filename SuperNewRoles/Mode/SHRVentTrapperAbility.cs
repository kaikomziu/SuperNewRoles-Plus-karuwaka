using System.Linq;
using System.Collections.Generic;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.CrewMate;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRVentTrapperAbility : AbilityBase
{
    private readonly SHRCrewActionTimer timer = new();
    private bool initialized;
    private Vent planting;
    private Vector3 anchor;
    private readonly Dictionary<int, SHRBeaconDummy> markers = new();
    private float nextMarkers;
    private VentTrapperAbility Trap => Player.GetAbility<VentTrapperAbility>();
    internal float Remaining => timer.Remaining(Time.unscaledTime);
    internal bool Planting => planting != null && timer.Pending;
    internal string Status => Trap == null ? "" : $" [{Trap.Count}]" + (Remaining > 0f ? $" ({Mathf.CeilToInt(Remaining)}s)" : "");

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player?.Role != RoleId.VentTrapper || player.GetAbility<SHRVentTrapperAbility>() != null) return;
        player.AttachAbility(new SHRVentTrapperAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        if (SHRPlayerOptions.IsVanillaGuest(Player.Player))
            Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => TryPlant(),
                () => initialized && !Planting && Remaining <= 0f && Trap?.HasCount == true && Trap.FindSHRTarget() != null), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(PreCalledMeetingEvent.Instance, _ => Cancel());
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    private void Reset(bool initial)
    {
        planting = null;
        if (Trap == null) return;
        timer.Reset(Time.unscaledTime, initial ? SHRKillRequests.InitialCooldown(Trap.DefaultTimer,
            CustomOptions.Categories.GameSettingOptions.InitialCooldown) : Trap.DefaultTimer);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    internal bool TryPlant(bool fromVent = false)
    {
        if (!initialized || Trap?.HasCount != true || Planting || Remaining > 0f
            || !SHRAbilityTriggerPatches.CanActivate(Player.Player, allowVentInput: fromVent)) return false;
        var vent = Trap.FindSHRTarget();
        if (vent == null || !timer.Queue(Time.unscaledTime, Trap.Data.setupTime)) return false;
        planting = vent;
        anchor = Player.transform.position;
        VentTrapperAbility.RpcSHRPlantState(Trap, true, anchor, Trap.Data.setupTime);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: true);
        return true;
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false
            || SHRAntiBlackout.Active || Trap == null) return;
        if (!initialized) { initialized = true; Reset(true); }
        RefreshMarkers();
        if (!Planting) return;
        if (Player.IsDead() || MeetingHud.Instance != null || Player.Player.inVent || Player.Player.onLadder || Player.Player.inMovingPlat)
        {
            Cancel();
            return;
        }
        Player.MyPhysics.body.velocity = Vector2.zero;
        if (Vector2.Distance(Player.transform.position, anchor) > 0.1f) Player.NetTransform.RpcSnapTo(anchor);
        if (!timer.Consume(Time.unscaledTime, Trap.DefaultTimer)) return;
        int vent = planting.Id;
        planting = null;
        VentTrapperAbility.RpcSHRPlantState(Trap, false, anchor, 0f);
        VentTrapperAbility.RpcSHRFinishPlant(Trap, vent);
        RefreshMarkers(force: true);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
        SHRRoleNameDisplay.Refresh();
    }

    private void Cancel()
    {
        if (!Planting || Trap == null) return;
        planting = null;
        timer.Reset(Time.unscaledTime, Trap.DefaultTimer);
        VentTrapperAbility.RpcSHRPlantState(Trap, false, anchor, 0f);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    internal static bool TryTrigger(ExPlayerControl actor, int ventId)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || actor?.IsAlive() != true || SHRAntiBlackout.Active) return false;
        if (SHRVentTrapEffects.IsStunned(actor.Player)) return true;
        bool triggered = false;
        foreach (var owner in ExPlayerControl.ExPlayerControls.ToArray())
        {
            if (owner?.GetAbility<VentTrapperAbility>() is not { } trap || !trap.CanTriggerSHR(actor, ventId)) continue;
            trap.TrappedVentRPC(ventId);
            SHRVentTrapEffects.Stun(actor, trap.Data.stunTime);
            triggered = true;
        }
        return triggered;
    }

    private void RefreshMarkers(bool force = false)
    {
        if (!SHRPlayerOptions.IsVanillaGuest(Player.Player)) return;
        if (Player.IsDead() || MeetingHud.Instance != null || ExileController.Instance != null)
        {
            foreach (var marker in markers.Values) marker?.Dispose();
            markers.Clear();
            return;
        }
        if (!force && Time.unscaledTime < nextMarkers) return;
        nextMarkers = Time.unscaledTime + 1f;
        foreach (var vent in Trap.PlacedVents)
        {
            if (vent == null || markers.TryGetValue(vent.Id, out var marker) && marker?.IsDisposed == false) continue;
            markers[vent.Id] = SHRBeaconDummy.Create(Player.Player, vent.transform.position, ModHelpers.Cs(Player.roleBase.RoleColor, "×"));
        }
    }

    public override void DetachToAlls()
    {
        Cancel();
        foreach (var marker in markers.Values) marker?.Dispose();
        markers.Clear();
    }
}
