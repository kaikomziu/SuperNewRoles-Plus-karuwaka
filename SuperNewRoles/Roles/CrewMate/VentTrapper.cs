using System;
using System.Collections.Generic;
using UnityEngine;
using AmongUs.GameOptions;
using SuperNewRoles.CustomOptions;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using System.Linq;
using SuperNewRoles.Events;
using SuperNewRoles.Modules.Events;
using SuperNewRoles.Mode;

namespace SuperNewRoles.Roles.CrewMate;

class VentTrapper : RoleBase<VentTrapper>
{
    public override RoleId Role { get; } = RoleId.VentTrapper;
    public override Color32 RoleColor { get; } = new Color32(149, 208, 228, byte.MaxValue);
    public override List<Func<AbilityBase>> Abilities { get; } = [() => new VentTrapperAbility(new VentTrapperData(
        coolTime: VentTrapperCoolTime,
        useLimit: VentTrapperUseLimit,
        setupTime: VentTrapperSetupTime,
        stunTime: VentTrapperStunTime,
        canUseVent: VentTrapperCanUseVent
    )), () => new CustomVentAbility(() => VentTrapperCanUseVent)];
    public override QuoteMod QuoteMod { get; } = QuoteMod.SuperNewRoles;
    public override RoleTypes IntroSoundType { get; } = RoleTypes.Crewmate;
    public override short IntroNum { get; } = 1;
    public override AssignedTeamType AssignedTeam { get; } = AssignedTeamType.Crewmate;
    public override WinnerTeamType WinnerTeam { get; } = WinnerTeamType.Crewmate;
    public override TeamTag TeamTag { get; } = TeamTag.Crewmate;
    public override RoleTag[] RoleTags { get; } = [];
    public override RoleOptionMenuType OptionTeam { get; } = RoleOptionMenuType.Crewmate;

    [CustomOptionFloat("VentTrapperCoolTime", 2.5f, 60f, 2.5f, 20f, translationName: "CoolTime")]
    public static float VentTrapperCoolTime = 20f;

    [CustomOptionInt("VentTrapperUseLimit", 1, 20, 1, 1, translationName: "UseLimit")]
    public static int VentTrapperUseLimit = 1;

    [CustomOptionFloat("VentTrapperSetupTime", 0f, 10f, 1f, 3f)]
    public static float VentTrapperSetupTime = 3f;

    [CustomOptionFloat("VentTrapperStunTime", 1f, 20f, 1f, 5f)]
    public static float VentTrapperStunTime = 5f;

    [CustomOptionBool("VentTrapperCanUseVent", false, translationName: "CanUseVent")]
    public static bool VentTrapperCanUseVent = false;
}

public record VentTrapperData(
    float coolTime,
    int useLimit,
    float setupTime,
    float stunTime,
    bool canUseVent
);

public class VentTrapperAbility : CustomButtonBase, IButtonEffect, IAbilityCount
{
    private List<Vent> _trappedVents = new();
    private readonly SHRVentTrapLedger _trappingVents = new();
    private readonly VentTrapperData _data;
    private Vent _targetVent;
    internal VentTrapperData Data => _data;
    internal IEnumerable<Vent> PlacedVents => _trappedVents;
    internal Vent FindSHRTarget() => ShipStatus.Instance?.AllVents != null
        && TryGetNearbyVent(ShipStatus.Instance.AllVents.Where(x => !_trappedVents.Any(y => y.Id == x.Id)), out var vent) ? vent : null;
    internal bool CanTriggerSHR(ExPlayerControl actor, int vent) => _trappingVents.CanTrigger(vent, actor == Player);

    // IButtonEffect implementation for planting stun
    public bool isEffectActive { get; set; }
    public float EffectTimer { get; set; }
    public Action OnEffectEnds => FinishPlanting;
    public float EffectDuration => _data.setupTime;

    public VentTrapperAbility(VentTrapperData data)
    {
        _data = data;
        Count = data.useLimit;
    }

    public override Sprite Sprite => AssetManager.GetAsset<Sprite>("VentTrapperButton.png");
    public override string buttonText => ModTranslation.GetString("VentTrapperButtonText");
    protected override KeyType keytype => KeyType.Ability1;
    public override float DefaultTimer => _data.coolTime;
    public override ShowTextType showTextType => ShowTextType.ShowWithCount;
    public override bool CheckHasButton() => base.CheckHasButton() && Count > 0;
    private Vector3 _lastPosition;
    public override bool CheckIsAvailable()
    {
        if (isEffectActive) return false;
        if (!Player.Player.CanMove) return false;
        // Ventの近傍でのみ設置
        return TryGetNearbyVent(ShipStatus.Instance.AllVents.Where(x => !_trappedVents.Any(y => y.Id == x.Id)), out _targetVent);
    }

    public override void AttachToAlls()
    {
        base.AttachToAlls();
        SubscribeWithAbility(PlayerPhysicsRpcEnterVentPrefixEvent.Instance, OnVentUsePrefix);
    }

    public override void AttachToLocalPlayer()
    {
        base.AttachToLocalPlayer();
        SubscribeWithAbility(PlayerPhysicsFixedUpdateEvent.Instance, OnFixedUpdate);
        SubscribeWithAbility(MeetingStartEvent.Instance, OnMeetingStart);
    }

    private void OnFixedUpdate(PlayerPhysicsFixedUpdateEventData data)
    {
        if (!Player.AmOwner || !data.Instance.AmOwner) return;
        if (isEffectActive)
        {
            Player.Player.transform.position = _lastPosition;
            data.Instance.body.velocity = Vector2.zero;
        }
    }

    private void OnMeetingStart(MeetingStartEventData data)
    {
        CancelPlanting();
    }

    private void OnVentUsePrefix(PlayerPhysicsRpcEnterVentPrefixEventData data)
    {
        if (ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        if (Player.AmOwner) return;
        if (_trappingVents.CanTrigger(data.ventId, false))
        {
            data.result = false;
            PlayerControl.LocalPlayer.moveable = false;
            PlayerControl.LocalPlayer.MyPhysics.body.velocity = Vector2.zero;
            new LateTask(() =>
            {
                PlayerControl.LocalPlayer.moveable = true;
            }, _data.stunTime, "VentTrapperAbility");
            TrappedVentRPC(data.ventId);
            new CustomMessage(ModTranslation.GetString("VentTrapperStunMessage"), _data.stunTime);
            ShipStatus.Instance.AllVents.FirstOrDefault(x => x.Id == data.ventId)?.SetButtons(false);
        }
    }

    public override void OnClick()
    {
        if (ModeManager.IsMode(ModeId.SuperHostRoles))
        {
            RpcSHRRequestPlant(this);
            return;
        }
        if (_data.canUseVent && Player.Player.inVent)
        {
            // Ventから退出
            Player.Player.MyPhysics?.RpcExitVent(Vent.currentVent.Id);
            return;
        }
        if (!TryGetNearbyVent(ShipStatus.Instance.AllVents.Where(x => !_trappedVents.Any(y => y.Id == x.Id)), out _targetVent)) return;
        // Player.Player.moveable = false;
        Player.MyPhysics.body.velocity = Vector2.zero;
        _lastPosition = Player.Player.transform.position;
    }

    private void FinishPlanting()
    {
        if (ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        Player.Player.moveable = true;
        this.UseAbilityCount();
        GameObject batu = new("Batu");
        batu.transform.position = _targetVent.transform.position - new Vector3(0, 0.05f, 0.01f);
        batu.transform.localScale = Vector3.one * 0.3f;
        batu.AddComponent<SpriteRenderer>().sprite = AssetManager.GetAsset<Sprite>("VentTrapped.png");
        SetTrapRPC(_targetVent.Id);
        ResetTimer();
    }

    private void CancelPlanting()
    {
        if (!isEffectActive) return;

        ResetTimer();
        _targetVent = null;
    }

    private bool TryGetNearbyVent(IEnumerable<Vent> vents, out Vent vent)
    {
        Vector3 center = Player.Player.Collider.bounds.center;
        foreach (Vent v in vents)
        {
            if (Vector2.Distance(center, v.transform.position) <= v.UsableDistance &&
                !PhysicsHelpers.AnythingBetween(Player.Player.Collider, center, v.transform.position, Constants.ShipOnlyMask, useTriggers: false))
            {
                vent = v;
                return true;
            }
        }
        vent = null;
        return false;
    }

    [CustomRPC]
    public void SetTrapRPC(int ventId)
    {
        Vent vent = ShipStatus.Instance.AllVents.FirstOrDefault(x => x.Id == ventId);
        if (vent == null)
        {
            Logger.Error($"Vent not found: {ventId}");
            return;
        }
        if (!_trappingVents.Place(ventId)) return;
        _trappedVents.Add(vent);
    }
    [CustomRPC]
    public void TrappedVentRPC(int ventId)
    {
        _trappingVents.Consume(ventId);
    }

    [CustomRPC]
    public static void RpcSHRRequestPlant(VentTrapperAbility ability)
    {
        if (AmongUsClient.Instance?.AmHost == true && ModeManager.IsMode(ModeId.SuperHostRoles))
            ability?.Player.GetAbility<SHRVentTrapperAbility>()?.TryPlant();
    }

    [CustomRPC]
    public static void RpcSHRPlantState(VentTrapperAbility ability, bool active, Vector3 anchor, float duration)
    {
        if (ability == null) return;
        ability.isEffectActive = active;
        ability.EffectTimer = duration;
        ability._lastPosition = anchor;
        if (!active) ability.Timer = ability.DefaultTimer;
        if (ability.Player.AmOwner && ability.Player.IsAlive() && MeetingHud.Instance == null && ExileController.Instance == null)
            ability.Player.Player.moveable = !active;
        if (!active && ability.actionButton != null) ability.actionButton.cooldownTimerText.color = Palette.EnabledColor;
    }

    [CustomRPC]
    public static void RpcSHRFinishPlant(VentTrapperAbility ability, int ventId)
    {
        if (ability == null || ShipStatus.Instance?.AllVents == null || !ability.HasCount) return;
        var vent = ShipStatus.Instance.AllVents.FirstOrDefault(vent => vent.Id == ventId);
        if (vent == null || !ability._trappingVents.Place(ventId)) return;
        ability._trappedVents.Add(vent);
        ability.Count--;
        if (!ability.Player.AmOwner) return;
        var marker = new GameObject("Batu");
        marker.transform.position = vent.transform.position - new Vector3(0, 0.05f, 0.01f);
        marker.transform.localScale = Vector3.one * 0.3f;
        marker.AddComponent<SpriteRenderer>().sprite = AssetManager.GetAsset<Sprite>("VentTrapped.png");
    }
}
