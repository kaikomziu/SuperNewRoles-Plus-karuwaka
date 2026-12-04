using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SuperNewRoles.Modules;
using SuperNewRoles.Mode;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.Events.PCEvents;
using SuperNewRoles.Roles.Neutral;
using SuperNewRoles.Events;
using SuperNewRoles.Patches;

namespace SuperNewRoles.Roles.Ability;

public class BlackHatHackerAbility : AbilityBase
{
    public BlackHatHackerData Data { get; private set; }

    // DevicesPatchからアクセスするための静的プロパティ
    public static BlackHatHackerAbility LocalInstance { get; private set; }
    public BlackHatHackerHackButton HackButton { get; private set; }
    public PortableAdminAbility AdminAbility { get; set; }
    private BlackHatHackerVitalsButton VitalsAbility { get; set; }

    public BlackHatHackerTaskPanel TaskPanel { get; private set; }

    // 感染タイマー管理
    public Dictionary<byte, float> InfectionTimer { get; private set; }
    public float NotInfectiousTimer { get; private set; }
    public float SharedTimer { get; private set; } = 1f;
    public List<byte> DeadPlayers { get; private set; }
    public List<byte> _SelfPropagationPlayerId { get; private set; }
    public List<byte> _InfectedPlayerId { get; private set; }
    private float shrHackReady;
    private bool shrInitialized;
    internal float SHRHackRemaining => Math.Max(0f, shrHackReady - Time.unscaledTime);


    public List<byte> SelfPropagationPlayerId
    {
        get
        {
            foreach (var x in InfectionTimer)
            {
                if (!_SelfPropagationPlayerId.Contains(x.Key) && IsSelfPropagation(x.Value))
                    _SelfPropagationPlayerId.Add(x.Key);
            }
            return _SelfPropagationPlayerId;
        }
    }

    public List<byte> InfectedPlayerId
    {
        get
        {
            foreach (var x in InfectionTimer)
            {
                if (!_InfectedPlayerId.Contains(x.Key) && x.Value >= Data.HackInfectiousTime)
                    _InfectedPlayerId.Add(x.Key);
            }
            return _InfectedPlayerId;
        }
    }

    public BlackHatHackerAbility(BlackHatHackerData data)
    {
        Data = data;
        InitializeTimers();
    }

    private void InitializeTimers()
    {
        InfectionTimer = new Dictionary<byte, float>();
        NotInfectiousTimer = Data.NotInfectiousTime;
        SharedTimer = 1f;
        DeadPlayers = new List<byte>();
        _SelfPropagationPlayerId = new List<byte>();
        _InfectedPlayerId = new List<byte>();
    }

    public override void AttachToAlls()
    {
        HackButton = new BlackHatHackerHackButton(this);
        AdminAbility = new PortableAdminAbility(new PortableAdminData(
            CanUseAdmin: () => Data.CanInfectedAdmin,
            canMoveWhileUsingAdmin: () => Data.CanMoveWhenUsesAdmin
        ));
        VitalsAbility = new BlackHatHackerVitalsButton(this);
        TaskPanel = new BlackHatHackerTaskPanel(this);

        AbilityParentAbility parentAbility = new(this);
        Player.AttachAbility(HackButton, parentAbility);
        Player.AttachAbility(AdminAbility, parentAbility);
        Player.AttachAbility(VitalsAbility, parentAbility);
        Player.AttachAbility(TaskPanel, parentAbility);

        // ローカルプレイヤーの場合、静的参照を設定
        if (Player.AmOwner || ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true)
        {
            if (Player.AmOwner) LocalInstance = this;
            // 他プレイヤーの感染タイマーを初期化
            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            {
                if (player == Player.Player) continue;
                InfectionTimer[player.PlayerId] = 0f;
            }
        }
        if (ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true)
        {
            SubscribeWithAbility(FixedUpdateEvent.Instance, OnFixedUpdate);
            SubscribeWithAbility(WrapUpEvent.Instance, OnWrapUp);
        }
    }

    public override void AttachToLocalPlayer()
    {
        base.AttachToLocalPlayer();
        if (ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        // イベントリスナーの登録
        SubscribeWithAbility(FixedUpdateEvent.Instance, OnFixedUpdate);
        SubscribeWithAbility(WrapUpEvent.Instance, OnWrapUp);
    }

    public override void DetachToLocalPlayer()
    {
        base.DetachToLocalPlayer();

        // 静的参照をクリア
        if (LocalInstance == this)
            LocalInstance = null;
    }

    private void OnFixedUpdate()
    {
        if (Player?.Data == null || Player.Data.Disconnected) return;
        if (ModeManager.IsMode(ModeId.SuperHostRoles))
        {
            if (AmongUsClient.Instance?.AmHost != true || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started
                || AmongUsClient.Instance.IsGameOver || !SHRGameLifecycle.IsReady || SHRAntiBlackout.Active || Player.IsWaitingSpawn()) return;
            if (!shrInitialized)
            {
                shrInitialized = true;
                shrHackReady = Time.unscaledTime + SHRKillRequests.InitialCooldown(Data.HackCooldown, GameSettingOptions.InitialCooldown);
                RpcSyncHackState(this, HackButton.Count, SHRHackRemaining);
                SHRKillRequests.SetRemainingCooldown(Player.Player, SHRHackRemaining);
                SHRPlayerOptions.Send(Player.Player, resetAbility: Player.IsAlive());
            }
        }

        // 共有タイマーの更新
        SharedTimer -= Time.fixedDeltaTime;
        if (SharedTimer <= 0)
        {
            RpcSetInfectionTimer(InfectionTimer);
            if (ModeManager.IsMode(ModeId.SuperHostRoles)) RpcSyncHackState(this, HackButton.Count, SHRHackRemaining);
            SharedTimer = 10f;
        }

        // 勝利判定
        if (IsAllInfected() && (Data.CanDeadWin || !Player.IsDead()))
        {
            // BlackHatHacker勝利
            if (BlackHatHacker.Instance == null) return;
            EndGamer.RpcEndGameWithWinner(
                CustomGameOverReason.BlackHatHackerWin,
                WinType.SingleNeutral,
                [Player],
                BlackHatHacker.Instance.RoleColor,
                "BlackHatHacker"
            );
            return;
        }

        if (Player.IsDead() && !Data.CanDeadWin) return;

        // 非感染タイマーの更新
        NotInfectiousTimer -= Time.fixedDeltaTime;
        if (NotInfectiousTimer > 0) return;

        // 会議中は感染進行停止
        if (DestroyableSingleton<HudManager>.Instance.IsIntroDisplayed) return;
        if (MeetingHud.Instance) return;
        if (ModeManager.IsMode(ModeId.SuperHostRoles) && ExileController.Instance != null) return;

        // 自己増殖処理
        foreach (byte id in SelfPropagationPlayerId)
        {
            if (InfectionTimer.ContainsKey(id))
                InfectionTimer[id] += Time.fixedDeltaTime / 5;
        }

        // 感染拡散処理
        float scope = BlackHatHackerInfectionScope.GetDistance(Data.InfectionScope);
        var allPlayers = PlayerControl.AllPlayerControls;
        foreach (byte id in InfectedPlayerId)
        {
            PlayerControl player = GameData.Instance.GetPlayerById(id)?.Object;
            if (!player || player.Data.IsDead) continue;

            Vector3 sourcePosition = player.transform.position;
            for (int i = 0; i < allPlayers.Count; i++)
            {
                PlayerControl target = allPlayers[i];
                if (target == null || target.Data == null || target.Data.Disconnected || target == Player.Player || Vector3.Distance(sourcePosition, target.transform.position) > scope)
                    continue;

                if (InfectionTimer.TryGetValue(target.PlayerId, out float timer))
                    InfectionTimer[target.PlayerId] = timer + Time.fixedDeltaTime;
            }
        }
    }

    private void OnWrapUp(WrapUpEventData data)
    {
        NotInfectiousTimer = this.Data.NotInfectiousTime;
        DeadPlayers = ExPlayerControl.ExPlayerControls
            .Where(x => x.IsDead() || data?.exiled?.PlayerId == x.PlayerId)
            .Select(x => x.PlayerId).ToList();

        // 感染者がいない場合、かつ設定が有効な場合にハック回数を補充
        if (HackButton != null &&
            Data.IsNotInfectionIncrease &&
            // 感染者がいるかを判定
            InfectionTimer.Any(kvp => kvp.Value >= Data.HackInfectiousTime) &&
            // 感染者全員が死亡しているかを判定
            !InfectionTimer.Any(kvp => kvp.Value >= Data.HackInfectiousTime && !DeadPlayers.Contains(kvp.Key)) &&
            HackButton.Count <= 0)
        {
            HackButton.Count = 1; // 設定されている最大回数に戻す
        }
        if (ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true)
        {
            shrHackReady = Time.unscaledTime + Data.HackCooldown;
            RpcSyncHackState(this, HackButton.Count, SHRHackRemaining);
            SHRKillRequests.SetRemainingCooldown(Player.Player, SHRHackRemaining);
            SHRPlayerOptions.Send(Player.Player, resetAbility: Player.IsAlive());
        }
    }

    public bool IsSelfPropagation(float timer)
    {
        if (timer <= 0f) return false;
        return timer >= Data.HackInfectiousTime * ((int)Data.StartSelfPropagation / 100f);
    }

    public bool IsAllInfected()
    {
        if (ModeManager.IsMode(ModeId.SuperHostRoles))
            return ExPlayerControl.ExPlayerControls.Where(player => player != Player && player.IsAlive())
                .All(player => InfectionTimer.TryGetValue(player.PlayerId, out float timer) && timer >= Data.HackInfectiousTime);
        return InfectionTimer.All(x =>
        {
            // DeadPlayersリストを使用して生死を判定
            ExPlayerControl player = ExPlayerControl.ById(x.Key);
            return player == null || player == Player || player.IsDead() || x.Value >= Data.HackInfectiousTime;
        });
    }

    [CustomRPC]
    public void RpcSetInfectionTimer(Dictionary<byte, float> infectionData)
    {
        this.InfectionTimer = infectionData;
    }

    internal bool CanHackSHR(ExPlayerControl target) => shrInitialized && Player.IsAlive() && HackButton?.Count > 0 && SHRHackRemaining <= 0f
        && target?.Data != null && target != Player && target.IsAlive() && InfectionTimer.GetValueOrDefault(target.PlayerId) < Data.HackInfectiousTime;

    internal bool TryHackSHR(ExPlayerControl target)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || !SHRAbilityTriggerPatches.CanActivate(Player.Player)
            || Player.GetAbility<SHRBlackHatHackerAbility>()?.FreezesMovement == true || !CanHackSHR(target)) return false;
        if (TargetCustomButtonBase.SetTarget(targetingPlayer: Player.Player, isTargetable: candidate => candidate == target) != target.Player) return false;
        InfectionTimer[target.PlayerId] = Data.HackInfectiousTime;
        HackButton.UseAbilityCount();
        shrHackReady = Time.unscaledTime + Data.HackCooldown;
        RpcSetInfectionTimer(InfectionTimer);
        RpcSyncHackState(this, HackButton.Count, SHRHackRemaining);
        SHRRoleNameDisplay.Refresh();
        return true;
    }

    [CustomRPC]
    public void RpcRequestSHRHack(ExPlayerControl target) => TryHackSHR(target);

    [CustomRPC]
    public static void RpcSyncHackState(BlackHatHackerAbility ability, int count, float remaining)
    {
        if (ability?.HackButton == null) return;
        ability.HackButton.Count = count;
        if (!ability.Player.AmOwner || AmongUsClient.Instance?.AmHost == true) return;
        ability.HackButton.Timer = remaining;
    }
}

public class BlackHatHackerData
{
    public float HackCooldown { get; }
    public int HackCount { get; }
    public bool IsNotInfectionIncrease { get; }
    public float HackInfectiousTime { get; }
    public float NotInfectiousTime { get; }
    public BlackHatHackerSelfPropagationType StartSelfPropagation { get; }
    public BlackHatHackerInfectionScopeType InfectionScope { get; }
    public bool CanInfectedAdmin { get; }
    public bool CanMoveWhenUsesAdmin { get; }
    public bool IsAdminColor { get; }
    public bool CanInfectedVitals { get; }
    public bool CanDeadWin { get; }

    public BlackHatHackerData(
        float hackCooldown,
        int hackCount,
        bool isNotInfectionIncrease,
        float hackInfectiousTime,
        float notInfectiousTime,
        BlackHatHackerSelfPropagationType startSelfPropagation,
        BlackHatHackerInfectionScopeType infectionScope,
        bool canInfectedAdmin,
        bool canMoveWhenUsesAdmin,
        bool isAdminColor,
        bool canInfectedVitals,
        bool canDeadWin)
    {
        HackCooldown = hackCooldown;
        HackCount = hackCount;
        IsNotInfectionIncrease = isNotInfectionIncrease;
        HackInfectiousTime = hackInfectiousTime;
        NotInfectiousTime = notInfectiousTime;
        StartSelfPropagation = startSelfPropagation;
        InfectionScope = infectionScope;
        CanInfectedAdmin = canInfectedAdmin;
        CanMoveWhenUsesAdmin = canMoveWhenUsesAdmin;
        IsAdminColor = isAdminColor;
        CanInfectedVitals = canInfectedVitals;
        CanDeadWin = canDeadWin;
    }
}
