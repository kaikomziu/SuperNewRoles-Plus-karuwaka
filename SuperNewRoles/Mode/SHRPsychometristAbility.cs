using System;
using System.Collections.Generic;
using System.Linq;
using InnerNet;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Crewmate;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRPsychometristAbility : AbilityBase
{
    private sealed record ReadingResult(DeadBody Body, int Deviation);
    private readonly Dictionary<byte, ReadingResult> results = new();
    private readonly SHRCrewActionTimer timer = new();
    private bool initialized;
    private DeadBody reading;
    private Vector2 anchor;
    private PsychometristReadAbility Core => Player.GetAbility<PsychometristReadAbility>();
    internal bool Reading => reading != null && timer.Pending;
    internal bool FreezesMovement => Reading && Core?.Data.CannotMoveDuringReading == true;
    internal float Remaining => timer.Remaining(Time.unscaledTime);
    internal static int SecondsAgo(DateTime now, DateTime death, int deviation)
        => Math.Max(0, (int)(now - death).TotalSeconds + deviation);
    internal static bool WithinReadRange(float distance, bool reported) => !reported && distance <= 0.5f;

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || !SHRRoleTypes.HasImplementedSupport(RoleId.Psychometrist) || player?.Role != RoleId.Psychometrist
            || !SHRPlayerOptions.IsVanillaGuest(player.Player) || player.GetAbility<SHRPsychometristAbility>() != null) return;
        player.AttachAbility(new SHRPsychometristAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => StartReading(), CanUse), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(PreCalledMeetingEvent.Instance, _ => Clear());
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    private bool CanUse() => initialized && !timer.Pending && Remaining <= 0f && Core != null
        && SHRAbilityTriggerPatches.CanActivate(Player.Player) && FindBody() != null;

    private bool CanRead(DeadBody body)
    {
        if (body == null || !body.gameObject.activeInHierarchy || !Player.Player.CanMove) return false;
        Vector2 pos = body.TruePosition;
        return WithinReadRange(Vector2.Distance(pos - new Vector2(0.15f, 0.2f), Player.GetTruePosition()), body.Reported)
            && !PhysicsHelpers.AnythingBetween(Player.GetTruePosition(), pos, Constants.ShipAndObjectsMask, false);
    }

    private DeadBody FindBody() => UnityEngine.Object.FindObjectsOfType<DeadBody>().Where(CanRead)
        .OrderBy(body => Vector2.Distance(body.TruePosition - new Vector2(0.15f, 0.2f), Player.GetTruePosition())).FirstOrDefault();

    internal void StartReading()
    {
        if (!CanUse()) return;
        var target = FindBody();
        if (target == null || !timer.Queue(Time.unscaledTime, Core.Data.ReadTime)) return;
        reading = target;
        anchor = Player.transform.position;
        Send();
    }

    private void Send()
    {
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
        SHRRoleNameDisplay.Refresh();
    }

    private void Reset(bool initial)
    {
        reading = null;
        if (Core == null) return;
        timer.Reset(Time.unscaledTime, initial ? SHRKillRequests.InitialCooldown(Core.DefaultTimer, GameSettingOptions.InitialCooldown) : Core.DefaultTimer);
        Send();
    }

    private void Cancel()
    {
        if (!timer.Pending) return;
        reading = null;
        timer.Reset(Time.unscaledTime, 0f);
        Send();
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false
            || SHRAntiBlackout.Active || Core == null) return;
        if (!initialized) { initialized = true; Reset(true); }
        if (Player.IsDead() || MeetingHud.Instance != null || ExileController.Instance != null) { Clear(); return; }
        foreach (var id in results.Where(pair => pair.Value.Body == null).Select(pair => pair.Key).ToArray()) results.Remove(id);
        if (!timer.Pending) return;
        if (!CanRead(reading) || !SHRAbilityTriggerPatches.CanActivate(Player.Player)) { Cancel(); return; }
        if (FreezesMovement)
        {
            Player.MyPhysics.body.velocity = Vector2.zero;
            if (Vector2.Distance(Player.transform.position, anchor) > 0.1f) SHRVanillaRpcRouter.Teleport(Player, anchor);
        }
        if (!timer.Consume(Time.unscaledTime, Core.DefaultTimer)) return;
        var target = reading;
        reading = null;
        int deviation = Core.Data.TimeDeviation > 0 ? ModHelpers.GetRandomInt(-Core.Data.TimeDeviation, Core.Data.TimeDeviation) : 0;
        results[target.ParentId] = new ReadingResult(target, deviation);
        if (!Core.Data.IsReportCheckedDeadBody) PsychometristReportBlock.RpcSetReportBlocked(target.ParentId, true);
        Send();
    }

    internal string Status
    {
        get
        {
            if (!Player.IsAlive() || MeetingHud.Instance != null || ExileController.Instance != null || Core == null) return "";
            if (Reading) return " [" + ModTranslation.GetString("PsychometristButtonName") + $": {Mathf.CeilToInt(Remaining)}s]";
            float radius = ShipStatus.Instance?.CalculateLightRadius(Player.Data) ?? 0f;
            var result = results.Values.Where(result => result.Body != null
                && Vector2.Distance(Player.GetTruePosition(), result.Body.TruePosition) <= radius
                && !PhysicsHelpers.AnythingBetween(Player.GetTruePosition(), result.Body.TruePosition, Constants.ShadowMask, false))
                .OrderBy(result => Vector2.Distance(Player.GetTruePosition(), result.Body.TruePosition)).FirstOrDefault();
            if (result == null) return "";
            string info = Core.BuildDeathInfoText(result.Body.ParentId, result.Deviation);
            return string.IsNullOrEmpty(info) ? "" : "\n" + info;
        }
    }

    private void Clear()
    {
        Cancel();
        results.Clear();
        SHRRoleNameDisplay.Refresh();
    }

    public override void DetachToAlls() => Clear();
}
