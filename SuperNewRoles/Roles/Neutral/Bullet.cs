using System;
using System.Collections.Generic;
using SuperNewRoles.CustomOptions;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Modules.Events;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.WaveCannonObj;
using UnityEngine;

namespace SuperNewRoles.Roles.Neutral;

class Bullet : RoleBase<Bullet>
{
    public override RoleId Role { get; } = RoleId.Bullet;
    public override Color32 RoleColor { get; } = Jackal.Instance.RoleColor;
    public override List<Func<AbilityBase>> Abilities { get; } = [
        () => new JSidekickAbility(canUseVent: WaveCannonJackal.WaveCannonJackalCanUseVent),
        () => new BulletAbility(WaveCannonJackal.WaveCannonJackalBulletLoadBulletCooltime, WaveCannonJackal.WaveCannonJackalBulletLoadedChargeTime)
    ];

    public override QuoteMod QuoteMod { get; } = QuoteMod.SuperNewRoles;

    public override AssignedTeamType AssignedTeam { get; } = AssignedTeamType.Neutral;

    public override WinnerTeamType WinnerTeam { get; } = WinnerTeamType.Neutral;

    public override TeamTag TeamTag { get; } = TeamTag.Neutral;

    public override RoleTag[] RoleTags { get; } = [];

    public override short IntroNum { get; } = 1;

    public override RoleOptionMenuType OptionTeam { get; } = RoleOptionMenuType.Hidden;
}

public class BulletAbility : TargetCustomButtonBase
{
    public float CoolDown { get; }
    public float EffectDuration { get; }

    public override Color32 OutlineColor => Bullet.Instance.RoleColor;

    public override bool OnlyCrewmates => false;

    public override float DefaultTimer => CoolDown;

    public override string buttonText => ModTranslation.GetString("BulletButton");


    public override Sprite Sprite => AssetManager.GetAsset<Sprite>("BulletLoadBulletButton.png");

    protected override KeyType keytype => KeyType.Ability1;
    public override Func<ExPlayerControl, bool> IsTargetable => (player) => player == _parent?.Player;

    private AbilityParentRole _parent;
    private WaveCannonAbility _waveCannonAbility;
    private float shrReadyAt;
    internal float SHRRemaining => Mathf.Max(0f, shrReadyAt - Time.unscaledTime);
    internal ExPlayerControl SHRParent => _parent?.Player;
    internal bool SHRLoaded => _waveCannonAbility?.bullet == Player;
    internal bool SHRBlocksEmergency => _waveCannonAbility?.WaveCannonObject is WaveCannonObjectBullet;
    internal string SHRStatus => SHRLoaded ? " ☆" : SHRRemaining > 0f ? $" ({Mathf.CeilToInt(SHRRemaining)}s)" : "";


    public BulletAbility(float coolDown, float effectDuration)
    {
        CoolDown = coolDown;
        EffectDuration = effectDuration;
    }
    public override void AttachToAlls()
    {
        base.AttachToAlls();
        // PromoteOnParentDeathAbilityのアタッチを待つために1F遅延させる
        new LateTask(() =>
        {
            _parent = Player.GetAbility<PromoteOnParentDeathAbility>()?.Owner;
            _waveCannonAbility = _parent?.Player?.GetAbility<WaveCannonAbility>();
        }, 0f, "BulletAbilityAttachParent");
        SubscribeWithAbility(PlayerPhysicsFixedUpdateEvent.Instance, OnPlayerPhysicsFixedUpdate);
        SubscribeWithAbility(NameTextUpdateEvent.Instance, OnNameTextUpdate);
        SubscribeWithAbility(MeetingStartEvent.Instance, OnMeetingStart);
        SubscribeWithAbility(EmergencyCheckEvent.Instance, OnEmergencyCheck);
        if (ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true)
        {
            shrReadyAt = Time.unscaledTime + CoolDown;
            SubscribeWithAbility(WrapUpEvent.Instance, _ => shrReadyAt = Time.unscaledTime + CoolDown);
            if (SHRPlayerOptions.IsVanillaGuest(Player.Player))
                Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => TryLoadSHR(), CanLoadSHR), new AbilityParentAbility(this));
        }
    }
    public override void DetachToAlls()
    {
        bool loaded = SHRLoaded;
        base.DetachToAlls();
        if (_waveCannonAbility != null && _waveCannonAbility.bullet == Player)
            _waveCannonAbility.bullet = null;
        if (loaded && ModeManager.IsMode(ModeId.SuperHostRoles) && Player.IsAlive())
        {
            if (Player.AmOwner) Player.Player.moveable = true;
            if (AmongUsClient.Instance?.AmHost == true) SHRPlayerOptions.Send(Player.Player);
        }
    }
    private void OnNameTextUpdate(NameTextUpdateEventData data)
    {
        if (data.Player == Player || data.Player == _parent?.Player)
        {
            if (Player.AmOwner || _parent?.Player?.AmOwner == true)
            {
                NameText.AddNameText(data.Player, ModHelpers.Cs(Bullet.Instance.RoleColor, "☆"), true);
            }
        }

        // 親の位置がわかる設定
        if (WaveCannonJackal.WaveCannonJackalBulletCanSeeParent && data.Player == _parent?.Player && Player.AmOwner)
        {
            NameText.AddNameText(data.Player, ModHelpers.Cs(Color.yellow, "★"), true);
        }

        // 弾の位置がわかる設定
        if (WaveCannonJackal.WaveCannonJackalCanSeeBullet && data.Player == Player && _parent?.Player?.AmOwner == true)
        {
            NameText.AddNameText(data.Player, ModHelpers.Cs(Color.cyan, "●"), true);
        }
    }
    private void OnMeetingStart(MeetingStartEventData data)
    {
        if (_waveCannonAbility?.bullet == Player)
        {
            _waveCannonAbility.bullet = null;
            if (ModeManager.IsMode(ModeId.SuperHostRoles) && Player.IsAlive())
            {
                if (Player.AmOwner) Player.Player.moveable = true;
                if (AmongUsClient.Instance?.AmHost == true) SHRPlayerOptions.Send(Player.Player);
            }
        }
    }
    private void OnEmergencyCheck(EmergencyCheckEventData data)
    {
        if (_waveCannonAbility?.WaveCannonObject != null && _waveCannonAbility.WaveCannonObject is WaveCannonObjectBullet bulletObject)
        {
            data.RefEmergencyTexts.Add(ModTranslation.GetString("BulletEmergencyText"));
            data.RefEnabledEmergency = false;
        }
    }
    private void OnPlayerPhysicsFixedUpdate(PlayerPhysicsFixedUpdateEventData data)
    {
        if (data.Instance.myPlayer.PlayerId != Player.PlayerId) return;
        if (Player.IsDead() || _parent?.Player?.IsDead() == true) return;
        if (_waveCannonAbility?.bullet == Player)
        {
            if (ModeManager.IsMode(ModeId.SuperHostRoles))
            {
                if (AmongUsClient.Instance?.AmHost != true) return;
                Player.NetTransform.RpcSnapTo(_parent.Player.transform.position);
            }
            Player.transform.position = _parent.Player.transform.position;
            Player.NetTransform.SnapTo(_parent.Player.transform.position);
            Player.MyPhysics.body.velocity = Vector2.zero;
        }
    }

    public override bool CheckIsAvailable()
    {
        return Target != null && _waveCannonAbility?.Type != WaveCannonType.Bullet;
    }
    public override bool CheckHasButton()
    {
        return base.CheckHasButton() && _waveCannonAbility?.Type != WaveCannonType.Bullet;
    }

    public override void OnClick()
    {
        if (ModeManager.IsMode(ModeId.SuperHostRoles))
        {
            RpcRequestSHRLoad(this);
            return;
        }
        RpcBullet();
    }

    private bool CanLoadSHR() => SHRRemaining <= 0f && Player.IsAlive() && _parent?.Player?.IsAlive() == true
        && _waveCannonAbility != null && _waveCannonAbility.Type != WaveCannonType.Bullet
        && _waveCannonAbility.SHRController?.Busy != true
        && TargetCustomButtonBase.SetTarget(targetingPlayer: Player.Player, isTargetable: IsTargetable) != null;

    private void TryLoadSHR()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || !SHRAbilityTriggerPatches.CanActivate(Player.Player) || !CanLoadSHR()) return;
        RpcBullet();
        shrReadyAt = Time.unscaledTime + CoolDown;
        _waveCannonAbility.SHRController?.MakeReadyFromBullet();
        SHRPlayerOptions.Send(Player.Player);
        SHRRoleNameDisplay.Refresh();
    }

    [CustomRPC]
    public static void RpcRequestSHRLoad(BulletAbility ability)
    {
        ability?.TryLoadSHR();
    }
    [CustomRPC]
    public void RpcBullet()
    {
        if (_waveCannonAbility == null) return;
        _waveCannonAbility.bullet = Player;
        _waveCannonAbility.bulletDuration = EffectDuration;
        _waveCannonAbility.Timer = 0.00001f;
        if (ModeManager.IsMode(ModeId.SuperHostRoles) && Player.AmOwner) Player.Player.moveable = false;
    }
}
