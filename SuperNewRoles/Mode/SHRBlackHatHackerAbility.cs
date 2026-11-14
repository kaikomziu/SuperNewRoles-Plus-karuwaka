using System;
using System.Collections.Generic;
using System.Linq;
using InnerNet;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRBlackHatHackerAbility : AbilityBase
{
    private sealed record Page(string Header, string[] Rows, bool Admin);
    private readonly SHRAdminPages pages = new();
    private readonly List<Page> content = new();
    private BlackHatHackerAbility Hacker => Player.GetAbility<BlackHatHackerAbility>();
    private float nextSnapshot;
    private float nextAutoPage;
    private bool frozen;
    internal float Remaining => Hacker?.SHRHackRemaining ?? 0f;
    internal bool FreezesMovement => Player.IsAlive() && MeetingHud.Instance == null && pages.Open
        && pages.Page < content.Count && content[pages.Page].Admin && Hacker?.Data.CanMoveWhenUsesAdmin == false;

    internal static int InfectionPercent(float timer, float duration)
        => duration > 0f && float.IsFinite(timer) ? (int)Math.Clamp(timer / duration * 100f, 0f, 100f) : 0;

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player.Role != RoleId.BlackHatHacker || !SHRPlayerOptions.IsVanillaGuest(player.Player)
            || player.GetAbility<SHRBlackHatHackerAbility>() != null) return;
        player.AttachAbility(new SHRBlackHatHackerAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Phantom, _ => Hacker?.TryHackSHR(Target()),
            () => !FreezesMovement && Target() != null), new AbilityParentAbility(this));
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => NextPage(), () => Player.IsAlive()), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(MeetingStartEvent.Instance, _ => { Close(); Capture(); pages.Next(content.Count); });
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Close());
    }

    private ExPlayerControl Target()
    {
        ExPlayerControl target = TargetCustomButtonBase.SetTarget(targetingPlayer: Player.Player);
        return Hacker?.CanHackSHR(target) == true ? target : null;
    }

    private void NextPage()
    {
        Capture();
        pages.Next(content.Count);
        ApplyMovement();
        SHRRoleNameDisplay.Refresh();
    }

    private void Close()
    {
        pages.Close();
        ApplyMovement();
        SHRRoleNameDisplay.Refresh();
    }

    private void ApplyMovement()
    {
        bool value = FreezesMovement;
        if (frozen == value) return;
        frozen = value;
        SHRPlayerOptions.Send(Player.Player);
    }

    private void Capture()
    {
        content.Clear();
        if (Hacker == null) { pages.Close(); return; }
        var hackers = Player.IsDead() ? ExPlayerControl.ExPlayerControls.Where(player => player.GetAbility<BlackHatHackerAbility>() != null)
            : new[] { Player }.AsEnumerable();
        foreach (var owner in hackers)
        {
            var hacker = owner.GetAbility<BlackHatHackerAbility>();
            var rows = new List<string>();
            foreach (var pair in hacker.InfectionTimer.OrderBy(pair => pair.Key))
            {
                var subject = ExPlayerControl.ById(pair.Key);
                if (subject?.Data == null || subject.Data.Disconnected) continue;
                string state = hacker.DeadPlayers.Contains(pair.Key) ? ModTranslation.GetString("FinalStatus.Dead")
                    : pair.Value >= hacker.Data.HackInfectiousTime ? ModTranslation.GetString("BlackHatHackerInfected")
                    : InfectionPercent(pair.Value, hacker.Data.HackInfectiousTime) + "%";
                rows.Add(SHRCamouflagerController.OriginalName(subject.Player) + ": " + state);
            }
            AddPages((Player.IsDead() ? SHRCamouflagerController.OriginalName(owner.Player) + " " : "")
                + ModTranslation.GetString("BlackHatHackerStatusOfInfection"), rows, false);
        }
        if (Player.IsAlive() && MeetingHud.Instance == null)
        {
            if (Hacker.Data.CanInfectedAdmin) CaptureAdmin();
            if (Hacker.Data.CanInfectedVitals)
                AddPages(FastDestroyableSingleton<TranslationController>.Instance.GetString(StringNames.VitalsLabel),
                    ExPlayerControl.ExPlayerControls.Where(subject => subject.Data != null && !subject.Data.Disconnected
                        && (subject == Player || Hacker.InfectedPlayerId.Contains(subject.PlayerId)))
                        .Select(subject => SHRCamouflagerController.OriginalName(subject.Player) + ": "
                            + ModTranslation.GetString(subject.IsAlive() ? "FinalStatus.Alive" : "FinalStatus.Dead")).ToList(), false);
        }
        pages.Clamp(content.Count);
    }

    private void CaptureAdmin()
    {
        var rows = new List<string>();
        string header = FastDestroyableSingleton<TranslationController>.Instance.GetString(StringNames.Admin);
        if (ModHelpers.IsComms()) { AddPages(header, rows, true); return; }
        if (ShipStatus.Instance?.FastRooms == null) return;
        var bodies = UnityEngine.Object.FindObjectsOfType<DeadBody>();
        foreach (var pair in ShipStatus.Instance.FastRooms)
        {
            if (pair.Value?.roomArea == null) continue;
            var icons = new List<string>();
            foreach (var subject in ExPlayerControl.ExPlayerControls)
                if (subject.Data != null && !subject.Data.Disconnected && subject.IsAlive()
                    && (subject == Player || Hacker.InfectedPlayerId.Contains(subject.PlayerId))
                    && subject.GetAbility<HideInAdminAbility>()?.IsHideInAdmin != true
                    && pair.Value.roomArea.OverlapPoint(subject.GetTruePosition())) icons.Add(AdminIcon(subject));
            foreach (var body in bodies)
                if (body != null && Hacker.InfectedPlayerId.Contains(body.ParentId) && pair.Value.roomArea.OverlapPoint(body.TruePosition))
                    icons.Add(AdminIcon(ExPlayerControl.ById(body.ParentId)));
            rows.Add(FastDestroyableSingleton<TranslationController>.Instance.GetString(pair.Key) + ": "
                + (Hacker.Data.IsAdminColor ? string.Concat(icons) : icons.Count.ToString()));
        }
        AddPages(header, rows, true);
    }

    private string AdminIcon(ExPlayerControl subject)
    {
        int color = subject?.Player?.CurrentOutfit?.ColorId ?? -1;
        return Hacker.Data.IsAdminColor && color >= 0 && color < Palette.PlayerColors.Length
            ? ModHelpers.Cs(Palette.PlayerColors[color], "●") : "●";
    }

    private void AddPages(string header, List<string> rows, bool admin)
    {
        if (rows.Count == 0) rows.Add("—");
        for (int i = 0; i < rows.Count; i += 5) content.Add(new Page(header, rows.Skip(i).Take(5).ToArray(), admin));
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false || SHRAntiBlackout.Active) return;
        if (ExileController.Instance != null) { Close(); return; }
        bool auto = Player.IsDead() || MeetingHud.Instance != null;
        if (!pages.Open && !auto) return;
        if (Time.unscaledTime < nextSnapshot) return;
        nextSnapshot = Time.unscaledTime + 0.5f;
        Capture();
        if (auto && Time.unscaledTime >= nextAutoPage)
        {
            if (!pages.Open) pages.Next(content.Count);
            else pages.Rotate(content.Count);
            nextAutoPage = Time.unscaledTime + 2.5f;
        }
        ApplyMovement();
        SHRRoleNameDisplay.Refresh();
    }

    internal string Status => " " + ModTranslation.GetString("BlackHatHackerHackNumText", Hacker?.HackButton?.Count ?? 0)
        + (!pages.Open || pages.Page >= content.Count ? "" : "\n" + content[pages.Page].Header
            + " (" + (pages.Page + 1) + "/" + content.Count + ")\n" + string.Join("\n", content[pages.Page].Rows));

    public override void DetachToAlls() => Close();
}
