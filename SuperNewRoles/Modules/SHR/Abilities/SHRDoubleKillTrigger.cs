using System;

namespace SuperNewRoles.Mode;

internal enum SHRDoubleKillAction { Waiting, Single, Double }

internal sealed class SHRDoubleKillTrigger<T> where T : class
{
    private T target;
    private float deadline;
    internal const float Window = 0.5f;

    internal (SHRDoubleKillAction Action, T Target) Press(T selected, float now)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (target == null)
        {
            target = selected;
            deadline = now + Window;
            return (SHRDoubleKillAction.Waiting, null);
        }
        var first = target;
        target = null;
        return (now <= deadline ? SHRDoubleKillAction.Double : SHRDoubleKillAction.Single, first);
    }

    internal T Expire(float now)
    {
        if (target == null || now <= deadline) return null;
        var first = target;
        target = null;
        return first;
    }

    internal void Cancel() => target = null;
}
