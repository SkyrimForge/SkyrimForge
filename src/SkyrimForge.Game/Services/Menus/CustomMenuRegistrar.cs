using SkyrimForge.Events;
using SkyrimForge.Hooks;
using SkyrimForge.Menus;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

internal sealed class CustomMenuRegistrar(ILog log) : ICustomMenuRegistrar
{
    private static readonly TokenRegistry<HandlerRegistration<Func<UI_MESSAGE_TYPE, UI_MESSAGE_RESULTS>>> menuHandlersByToken = new();

    public unsafe void Register(string name, Func<UI_MESSAGE_TYPE, UI_MESSAGE_RESULTS> handler, string? movieFile = null, UI_MENU_FLAGS flags = UI_MENU_FLAGS.kNone, sbyte depth = 3,
        UserEvents.INPUT_CONTEXT_IDS.INPUT_CONTEXT_ID context = UserEvents.INPUT_CONTEXT_IDS.INPUT_CONTEXT_ID.kMenuMode, IReadOnlyDictionary<string, Action<FxDelegateArgs>>? calls = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(handler);
        KeyValuePair<string, Action<FxDelegateArgs>>[] callList = calls == null ? [] : [.. calls];
        if (callList.Any(call => string.IsNullOrEmpty(call.Key) || call.Value == null))
        {
            throw new ArgumentException("A call has an empty name or a null handler.", nameof(calls));
        }

        // Recorded before the native call, since the game can construct the menu at once.
        int token = menuHandlersByToken.Add(new HandlerRegistration<Func<UI_MESSAGE_TYPE, UI_MESSAGE_RESULTS>>(handler, log));
        int[] callTokens = [.. callList.Select(call => MenuCallRegistry.Add((args, _) => call.Value(args), log))];
        string[] callNames = [.. callList.Select(call => call.Key)];

        NativeSupplements.SF_ManagedMenu_SetHandler(&OnMessage);
        int status = NativeSupplements.SF_UI_RegisterManagedMenu(name, token, movieFile, (uint)flags, depth, (uint)context, callNames, callTokens, callNames.Length);
        if (status == 0)
        {
            return;
        }

        menuHandlersByToken.TryRemove(token, out _);
        foreach (int callToken in callTokens)
        {
            MenuCallRegistry.Remove(callToken);
        }
        throw status switch
        {
            1 => new InvalidOperationException("The game has not built its interface yet."),
            2 => new ArgumentException($"The game already registers a menu called \"{name}\". To change a built-in menu, replace its virtual table entries through {nameof(IFunctionHooks)}.{nameof(IFunctionHooks.ReplaceVirtualTableEntry)}.", nameof(name)),
            3 => new InvalidOperationException("Every managed menu registration is in use."),
            4 => new InvalidOperationException($"Registering the {callNames.Length} calls of \"{name}\" would bring the calls registered with menus past 256."),
            _ => new InvalidOperationException($"Registering \"{name}\" returned the unrecognized status {status}.")
        };
    }

    [UnmanagedCallersOnly]
    private static int OnMessage(int token, uint messageType)
    {
        if (!menuHandlersByToken.TryGetValue(token, out var registration))
        {
            return (int)UI_MESSAGE_RESULTS.kPassOn;
        }
        try
        {
            return (int)registration.Handler((UI_MESSAGE_TYPE)messageType);
        }
        catch (Exception ex)
        {
            registration.Log.Write($"A menu handler threw, and the message was passed on: {ex}");
        }
        return (int)UI_MESSAGE_RESULTS.kPassOn;
    }
}

internal static unsafe partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial void SF_ManagedMenu_SetHandler(delegate* unmanaged<int, uint, int> handler);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_UI_RegisterManagedMenu(string name, int token, string? movieFile, uint flags, sbyte depth, uint context,
        [In] string[] callNames, [In] int[] callTokens, int callCount);
}
