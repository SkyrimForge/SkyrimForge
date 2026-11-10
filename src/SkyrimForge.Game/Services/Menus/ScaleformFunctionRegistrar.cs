using SkyrimForge.Events;
using SkyrimForge.Hooks;
using SkyrimForge.Menus;
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

internal sealed class ScaleformFunctionRegistrar(ILog log) : IScaleformFunctionRegistrar
{
    private static readonly TokenRegistry<HandlerRegistration<Action<GFxFunctionHandler.Params>>> functionHandlersByToken = new();

    // Static because SKSE calls one callback for every plugin.
    private static readonly ConcurrentQueue<GameEvent<ScaleformMovieCreatedEventArgs>> movieEvents = new();

    private GameEvent<ScaleformMovieCreatedEventArgs>? onMovieCreated;

    public unsafe void Register(IGFxMovie movie, GFxValue target, string name, Action<GFxFunctionHandler.Params> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(handler);

        // SetMember copies the reference, so the function outlives this value. Once nothing references the function, its handler removes the entry.
        using (ScaleformValue function = ScaleformValue.Create())
        {
            // Recorded before the handler exists, since the movie can call the function as soon as it is a member.
            int token = functionHandlersByToken.Add(new HandlerRegistration<Action<GFxFunctionHandler.Params>>(handler, log));
            NativeSupplements.SF_Scaleform_SetFunctionHandlers(&Call, &Release);
            NativeSupplements.SF_Scaleform_CreateFunction(movie.Address, function.Value.Address, token);
            if (target.SetMember(name, function.Value))
            {
                return;
            }
        }
        throw new InvalidOperationException($"The Scaleform object rejected a member named \"{name}\".");
    }

    public void RegisterMenuCall(string typeName, string name, Action<FxDelegateArgs, Action> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(typeName);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(handler);

        // Recorded before the native call, since the game can build the menu's movie at once.
        int token = MenuCallRegistry.Add(handler, log);
        int status = NativeSupplements.SF_UI_RegisterMenuCall(typeName, name, token);
        if (status == 0)
        {
            return;
        }

        MenuCallRegistry.Remove(token);
        throw new InvalidOperationException(status switch
        {
            1 => VirtualTables.CreateNoAddressMessage(typeName, 0),
            2 => $"VTABLE_{typeName}[0] is not the table of an FxDelegateHandler at the start of {typeName}'s objects, so it has no Accept entry to replace.",
            3 => "The calls registered with menus number 256, which is the most there can be.",
            4 => $"The Accept entry of VTABLE_{typeName}[0] could not be replaced.",
            _ => $"Registering the call \"{name}\" with {typeName} returned the unrecognized status {status}."
        });
    }

    public unsafe IGameEvent<ScaleformMovieCreatedEventArgs> OnMovieCreated
    {
        get
        {
            if (onMovieCreated == null)
            {
                if (!NativeSupplements.SF_Scaleform_SetMovieHandler(&RaiseMovieCreated))
                {
                    throw new InvalidOperationException("The running SKSE has no Scaleform interface.");
                }
                onMovieCreated = new GameEvent<ScaleformMovieCreatedEventArgs>(ex => log.Write($"A movie handler threw and was removed: {ex}"));
                movieEvents.Enqueue(onMovieCreated);
            }
            return onMovieCreated;
        }
    }

    [UnmanagedCallersOnly]
    private static void Call(int token, nint parameters)
    {
        if (!functionHandlersByToken.TryGetValue(token, out var registration))
        {
            return;
        }
        try
        {
            if (GFxFunctionHandler.Params.OrNull(parameters) is { } callParams)
            {
                registration.Handler(callParams);
            }
        }
        catch (Exception ex)
        {
            registration.Log.Write($"A Scaleform function threw, and its return value was left unchanged: {ex}");
        }
    }

    [UnmanagedCallersOnly]
    private static void Release(int token) => functionHandlersByToken.TryRemove(token, out _);

    [UnmanagedCallersOnly]
    private static void RaiseMovieCreated(nint view, nint root)
    {
        if (GFxMovieView.OrNull(view) is not { } movie || GFxValue.OrNull(root) is not { } rootValue)
        {
            return;
        }
        // GameEvent.Raise catches a subscriber's exception, so none escapes this method.
        var args = new ScaleformMovieCreatedEventArgs(movie, rootValue);
        foreach (GameEvent<ScaleformMovieCreatedEventArgs> movieEvent in movieEvents)
        {
            movieEvent.Raise(args);
        }
    }
}

internal static unsafe partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial void SF_Scaleform_SetFunctionHandlers(delegate* unmanaged<int, nint, void> callHandler, delegate* unmanaged<int, void> releaseHandler);

    [LibraryImport(library)]
    internal static partial void SF_Scaleform_CreateFunction(nint movie, nint function, int token);

    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_Scaleform_SetMovieHandler(delegate* unmanaged<nint, nint, void> handler);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_UI_RegisterMenuCall(string typeName, string name, int token);
}
