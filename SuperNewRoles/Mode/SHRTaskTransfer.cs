using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

internal static class SHRTaskTransfer
{
    private sealed record Snapshot(byte[] Types, bool[] Complete);
    private static Snapshot Capture(ExPlayerControl player)
    {
        var tasks = player.Data.Tasks?.ToArray() ?? System.Array.Empty<NetworkedPlayerInfo.TaskInfo>();
        return new(tasks.Select(task => task.TypeId).ToArray(), tasks.Select(task => task.Complete).ToArray());
    }

    internal static void Swap(ExPlayerControl first, ExPlayerControl second)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || first?.Data == null || second?.Data == null) return;
        var firstTasks = Capture(first);
        var secondTasks = Capture(second);
        Apply(first, secondTasks);
        Apply(second, firstTasks);
    }

    private static void Apply(ExPlayerControl player, Snapshot tasks)
    {
        player.Data.RpcSetTasks(new Il2CppStructArray<byte>(tasks.Types));
        for (int i = 0; i < tasks.Complete.Length; i++)
            if (tasks.Complete[i]) player.Player.RpcCompleteTask((uint)i);
    }
}
