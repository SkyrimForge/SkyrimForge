using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>
/// Registers a delegate passed for a std::function parameter. The std::function the shim constructs calls a generated entry point in <c>CallbackFunctions</c>.
/// After the delegate throws, the entry point does not invoke it again and returns the default value.
/// </summary>
internal static unsafe class NativeCallbacks
{
    private static readonly TokenRegistry<CallbackRegistration> registrationsByToken = new();
    private static ILog? hostLog;

    static NativeCallbacks()
    {
        NativeRuntime.SF_Callbacks_SetRelease((nint)(delegate* unmanaged<int, void>)&Release);
    }

    internal static int RegistrationCount => registrationsByToken.Count;

    internal static void Install(ILog log) => hostLog = log;

    internal static TResult Invoke<TResult>(Delegate callback, Func<nint, TResult> call, [CallerArgumentExpression(nameof(callback))] string? paramName = null)
    {
        ArgumentNullException.ThrowIfNull(callback, paramName);
        var registration = new CallbackRegistration(callback);
        nint reference = NativeRuntime.SF_Callbacks_Create(registrationsByToken.Add(registration));
        TResult result;
        ExceptionDispatchInfo? fault;
        try
        {
            result = call(reference);
        }
        finally
        {
            fault = registration.EndCall();
            NativeRuntime.SF_Callbacks_Release(reference);
        }
        if (fault != null)
        {
            if (result is IDisposable disposable)
            {
                disposable.Dispose();
            }
            fault.Throw();
        }
        return result;
    }

    internal static void Invoke(Delegate callback, Action<nint> call, [CallerArgumentExpression(nameof(callback))] string? paramName = null)
    {
        Invoke(callback, reference =>
        {
            call(reference);
            return true;
        }, paramName);
    }

    // A registration is released only after every copy of its std::function is destroyed, so every token an entry point receives is registered.
    internal static CallbackRegistration Resolve(int token)
    {
        if (registrationsByToken.TryGetValue(token, out CallbackRegistration? registration))
        {
            return registration;
        }
        Environment.FailFast($"No delegate is registered under token {token}.");
        throw new UnreachableException();
    }

    internal static void Fault(CallbackRegistration registration, Exception exception)
    {
        if (registration.Fault(exception))
        {
            hostLog?.Write($"A delegate passed to a CommonLib function threw after the function returned, and it will not be invoked again: {exception}");
        }
    }

    [UnmanagedCallersOnly]
    private static void Release(int token) => registrationsByToken.TryRemove(token, out _);
}
