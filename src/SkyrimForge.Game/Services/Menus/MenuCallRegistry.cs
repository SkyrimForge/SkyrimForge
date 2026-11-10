using SkyrimForge.Events;
using System;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

internal static unsafe class MenuCallRegistry
{
    private static readonly TokenRegistry<HandlerRegistration<Action<FxDelegateArgs, Action>>> handlersByToken = new();

    internal static int Add(Action<FxDelegateArgs, Action> handler, ILog log)
    {
        NativeSupplements.SF_MenuCall_SetHandler(&OnCall);
        return handlersByToken.Add(new HandlerRegistration<Action<FxDelegateArgs, Action>>(handler, log));
    }

    internal static void Remove(int token) => handlersByToken.TryRemove(token, out _);

    [UnmanagedCallersOnly]
    private static void OnCall(int token, nint args, nint displaced)
    {
        if (!handlersByToken.TryGetValue(token, out var registration))
        {
            return;
        }
        try
        {
            registration.Handler(FxDelegateArgs.FromAddress(args), () =>
            {
                if (displaced != 0)
                {
                    ((delegate* unmanaged<nint, void>)displaced)(args);
                }
            });
        }
        catch (Exception ex)
        {
            registration.Log.Write($"A menu call handler threw: {ex}");
        }
    }
}

internal static unsafe partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial void SF_MenuCall_SetHandler(delegate* unmanaged<int, nint, nint, void> handler);
}
