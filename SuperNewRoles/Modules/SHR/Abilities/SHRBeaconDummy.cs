using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SuperNewRoles.Mode;

internal sealed class SHRBeaconDummy : IDisposable
{
    private static readonly HashSet<SHRBeaconDummy> Active = new();
    private static readonly Queue<float> recentCreates = new();
    private readonly PlayerControl viewer;
    private readonly int viewerId;
    private readonly int gameId;
    private readonly Vector2 position;
    private readonly string label;
    private readonly bool allowDead;
    private readonly int bodyColor;
    private PlayerControl dummy;
    private InnerNetObject[] components = Array.Empty<InnerNetObject>();
    private bool disposed;
    internal bool IsDisposed => disposed;
    internal static string FormatName(string label) => "<br><br>" + label;

    private SHRBeaconDummy(PlayerControl viewer, Vector2 position, string label, bool allowDead, int bodyColor)
    {
        this.viewer = viewer;
        this.position = position;
        this.label = label ?? ModTranslation.GetString("SHR.Conjurer.Beacon");
        this.allowDead = allowDead;
        this.bodyColor = bodyColor;
        var client = AmongUsClient.Instance;
        viewerId = client.GetClientIdFromCharacter(viewer);
        gameId = client.GameId;
    }

    internal static SHRBeaconDummy Create(PlayerControl viewer, Vector2 position, string label = null, bool allowDead = false, int bodyColor = 0)
    {
        // 失敗して作り直しが続くと出現・消滅の送信が積み重なり、サーバーに Hacking で切断される。
        // 1秒に作れる数を制限して、送信過多を防ぐ
        float now = Time.unscaledTime;
        while (recentCreates.Count > 0 && now - recentCreates.Peek() > 1f) recentCreates.Dequeue();
        if (recentCreates.Count >= 6) return null;
        recentCreates.Enqueue(now);
        var marker = new SHRBeaconDummy(viewer, position, label, allowDead, bodyColor);
        try
        {
            if (marker.viewerId < 0) return null;
            marker.Spawn();
            Active.Add(marker);
            new LateTask(marker.Configure, 0.1f, "SHR beacon dummy appearance");
            return marker;
        }
        catch (Exception error)
        {
            marker.Dispose();
            Logger.Error($"SHR beacon dummy spawn failed: {error}");
            return null;
        }
    }

    private bool Current => !disposed && AmongUsClient.Instance?.AmHost == true
        && AmongUsClient.Instance.GameId == gameId && ModeManager.IsMode(ModeId.SuperHostRoles)
        && viewer?.Data != null && !viewer.Data.Disconnected && (allowDead || !viewer.Data.IsDead)
        && MeetingHud.Instance == null && ExileController.Instance == null;

    private MessageWriter StartMessage()
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(Tags.GameDataTo);
        writer.Write(gameId);
        writer.WritePacked(viewerId);
        return writer;
    }

    private void Send(MessageWriter writer)
    {
        writer.EndMessage();
        if (writer.Length > 1200) throw new InvalidOperationException("SHR beacon packet exceeds 1200 bytes.");
        AmongUsClient.Instance.SendOrDisconnect(writer);
    }

    private void Spawn()
    {
        if (!Current) throw new InvalidOperationException("SHR beacon owner is unavailable.");
        var client = AmongUsClient.Instance;
        dummy = Object.Instantiate(client.PlayerPrefab, new Vector3(50f, 50f, 0f), Quaternion.identity);
        dummy.PlayerId = 254;
        dummy.isNew = false;
        dummy.notRealPlayer = true;
        dummy.CachedPlayerData = PlayerControl.LocalPlayer.Data;
        dummy.NetTransform.SnapTo(new Vector2(50f, 50f));
        client.NetIdCnt += 1U;
        var writer = StartMessage();
        try
        {
            writer.StartMessage(4);
            var spawn = client.CreateSpawnMessage(dummy, -2, SpawnFlags.None);
            components = spawn.childNetObjects.ToArray();
            spawn.SerializeValues(writer);
            foreach (var component in components)
            {
                component.DespawnOnDestroy = false;
                component.DirtyBits = 0U;
            }
            writer.EndMessage();
            if (!ModHelpers.IsCustomServer())
                foreach (var component in components)
                {
                    writer.StartMessage(4);
                    writer.WritePacked(2U);
                    writer.WritePacked(-2);
                    writer.Write((byte)SpawnFlags.None);
                    writer.WritePacked(1);
                    writer.WritePacked(component.NetId);
                    writer.StartMessage(1);
                    writer.EndMessage();
                    writer.EndMessage();
                }
            Send(writer);
        }
        finally
        {
            writer.Recycle();
            PlayerControl.AllPlayerControls.Remove(dummy);
            dummy.gameObject.SetActive(false);
        }
    }

    private void Configure()
    {
        if (!Current || dummy == null) { Dispose(); return; }
        var template = PlayerControl.LocalPlayer;
        if (template?.Data == null) { Dispose(); return; }
        var outfit = template.Data.DefaultOutfit;
        string name = outfit.PlayerName, hat = outfit.HatId, skin = outfit.SkinId, pet = outfit.PetId, visor = outfit.VisorId;
        int color = outfit.ColorId;
        var writer = StartMessage();
        try
        {
            WriteIdentity(viewer.PlayerId);
            StartRpc(RpcCalls.MurderPlayer);
            writer.WritePacked(dummy.NetId);
            writer.Write((int)MurderResultFlags.FailedError);
            writer.EndMessage();
            WriteIdentity(254);
            try
            {
                outfit.PlayerName = FormatName(label);
                outfit.ColorId = bodyColor;
                outfit.HatId = outfit.SkinId = outfit.PetId = outfit.VisorId = "";
                WriteTemplate();
                StartRpc(RpcCalls.Shapeshift);
                writer.WritePacked(template.NetId);
                writer.Write(false);
                writer.EndMessage();
            }
            finally
            {
                outfit.PlayerName = name;
                outfit.ColorId = color;
                outfit.HatId = hat;
                outfit.SkinId = skin;
                outfit.PetId = pet;
                outfit.VisorId = visor;
            }
            WriteTemplate();
            writer.StartMessage(2);
            writer.WritePacked(dummy.NetTransform.NetId);
            writer.Write((byte)RpcCalls.SnapTo);
            NetHelpers.WriteVector2(position, writer);
            writer.Write(unchecked((ushort)(dummy.NetTransform.lastSequenceId + 128)));
            writer.EndMessage();
            Send(writer);
        }
        catch (Exception error)
        {
            Logger.Error($"SHR beacon dummy appearance failed: {error}");
            Dispose();
        }
        finally { writer.Recycle(); }

        void StartRpc(RpcCalls call)
        {
            writer.StartMessage(2);
            writer.WritePacked(dummy.NetId);
            writer.Write((byte)call);
        }
        void WriteIdentity(byte id)
        {
            writer.StartMessage(1);
            writer.WritePacked(dummy.NetId);
            writer.Write(id);
            writer.EndMessage();
        }
        void WriteTemplate()
        {
            writer.StartMessage(1);
            writer.WritePacked(template.Data.NetId);
            if (!template.Data.Serialize(writer, true)) throw new InvalidOperationException("SHR beacon template was not serialized.");
            writer.EndMessage();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Active.Remove(this);
        var client = AmongUsClient.Instance;
        try
        {
            if (client?.AmHost == true && client.GameId == gameId && viewer?.Data != null && !viewer.Data.Disconnected && components.Length > 0)
            {
                var writer = StartMessage();
                try
                {
                    foreach (var component in components)
                    {
                        if (component == null) continue;
                        writer.StartMessage(5);
                        writer.WritePacked(component.NetId);
                        writer.EndMessage();
                    }
                    Send(writer);
                }
                finally { writer.Recycle(); }
            }
        }
        catch (Exception error)
        {
            Logger.Error($"SHR beacon dummy despawn failed: {error}");
        }
        finally
        {
            foreach (var component in components)
                if (component != null && client != null)
                    try { client.RemoveNetObject(component); }
                    catch (Exception error) { Logger.Error($"SHR beacon local cleanup failed: {error}"); }
            if (dummy != null)
            {
                PlayerControl.AllPlayerControls.Remove(dummy);
                Object.Destroy(dummy.gameObject);
                dummy = null;
            }
        }
    }

    private static void Clear()
    {
        foreach (var marker in Active.ToArray()) marker.Dispose();
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        public static void Postfix()
        {
            foreach (var marker in Active.ToArray())
                if (!marker.Current || AmongUsClient.Instance.IsGameOver
                    || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started) marker.Dispose();
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    public static class EndPatch { public static void Prefix() => Clear(); }

    [HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HandleDisconnect))]
    public static class DisconnectPatch { public static void Prefix() => Clear(); }
}
