using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace SkyrimForge.Game;

internal sealed class CallbackRegistration(Delegate target)
{
    private readonly Lock faultLock = new();
    private bool calling = true;
    private volatile ExceptionDispatchInfo? fault;

    internal Delegate Target { get; } = target;

    internal bool IsFaulted => fault != null;

    // A later exception can come from an invocation still running on another thread.
    internal bool Fault(Exception exception)
    {
        lock (faultLock)
        {
            if (fault != null)
            {
                return false;
            }
            fault = ExceptionDispatchInfo.Capture(exception);
            return !calling;
        }
    }

    internal ExceptionDispatchInfo? EndCall()
    {
        lock (faultLock)
        {
            calling = false;
            return fault;
        }
    }
}
