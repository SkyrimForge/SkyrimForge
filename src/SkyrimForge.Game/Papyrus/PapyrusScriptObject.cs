using SkyrimForge.Events;
using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace SkyrimForge.Papyrus;

/// <summary>
/// A Papyrus script object, the instance of a script that Papyrus code runs on, retained until it is disposed.
/// An instance that a generated script class's <c>FromScriptObject</c> returns calls the script's functions and properties on this object,
/// not through the object to which the script is bound.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="PapyrusValue.GetScriptObject"/> retains one from a native's receiver or argument,
/// and <see cref="PapyrusScriptDispatcher.GetScriptObject"/> retains the one bound to an object.
/// The object remains usable after the game unbinds it from its receiver, as the game unbinds an active magic effect's scripts before their OnEffectFinish runs.
/// Its properties can still be read and written, and its functions called.
/// </para>
/// <para>
/// <see cref="Dispose"/> releases the object in work queued on <see cref="ITaskQueue"/>, since the game deletes an object when the last reference to it is released.
/// An object not yet released is released as the game ends, when <see cref="IGameEvents.OnGameEnd"/> is raised and before any plugin's handler of it runs.
/// Its members, and those of an instance created from it, then throw <see cref="ObjectDisposedException"/>, or return a task faulted with it.
/// A release that drops the last reference deletes the object, so dispose it only once no other thread is using it.
/// </para>
/// </remarks>
public sealed class PapyrusScriptObject : IPapyrusReceiver, IDisposable
{
    // Natives on multiple worker threads retain objects at the same time.
    private static readonly ConcurrentDictionary<PapyrusScriptObject, byte> unreleased = new();

    private static ITaskQueue? taskQueue;

    // Zero once the object is released.
    private nint address;

    private int disposed;

    private PapyrusScriptObject(nint address) => this.address = address;

    /// <summary>The name of the script this object is an instance of.</summary>
    /// <exception cref="ObjectDisposedException">The object was released.</exception>
    public string ScriptName => Object_.FromAddress(Address).GetTypeInfo()!.Value.GetName();

    internal nint Address => Volatile.Read(ref disposed) == 0 && Volatile.Read(ref address) is var current and not 0
        ? current : throw new ObjectDisposedException(nameof(PapyrusScriptObject), "The script object was released, by Dispose or as the game ended.");

    // Runs before any plugin loads, so the write needs no barrier.
    internal static void Install(ITaskQueue queue) => taskQueue = queue;

    internal static PapyrusScriptObject Retain(Object_ scriptObject)
    {
        scriptObject.IncRef();
        return Adopt(scriptObject.Address);
    }

    /// <summary>Returns an instance that releases the reference the caller has taken to the script object at <paramref name="address"/>.</summary>
    internal static PapyrusScriptObject Adopt(nint address)
    {
        var retained = new PapyrusScriptObject(address);
        unreleased.TryAdd(retained, 0);
        return retained;
    }

    /// <summary>Releases every object not yet released. Runs as the game ends.</summary>
    internal static void ReleaseAll()
    {
        foreach (PapyrusScriptObject scriptObject in unreleased.Keys)
        {
            scriptObject.Release();
        }
    }

    /// <summary>Returns the object to which this script object is bound, or <c>null</c> once the game has unbound it or if that object is not a <typeparamref name="T"/>.</summary>
    /// <remarks>
    /// Each call looks the object up through the handle this script object stores.
    /// The script object of an item in a container that has no reference, such as an item added from its base object, is bound to the item,
    /// so this returns <c>null</c> for it with <see cref="ObjectReference"/> as <typeparamref name="T"/>.
    /// </remarks>
    /// <typeparam name="T">The view of the bound object, such as <see cref="ObjectReference"/>, <see cref="ReferenceAlias"/>, or <see cref="ActiveMagicEffect"/>.</typeparam>
    /// <exception cref="ObjectDisposedException">The object was released.</exception>
    /// <exception cref="NotSupportedException">Papyrus has no class for <typeparamref name="T"/>.</exception>
    public T? GetBoundObject<T>() where T : struct, IPapyrusObject
    {
        PapyrusObjectType view = PapyrusObjectType.FromView(typeof(T));
        nint bound = Object_.FromAddress(Address).Resolve((uint)view.TypeId);
        return bound == 0 ? null : (T?)view.CreateView(bound);
    }

    /// <summary>Returns whether this object is an instance of <paramref name="className"/> or of a script that extends it.</summary>
    internal bool IsInstance(string className) => NativePapyrus.SF_Papyrus_IsInstance(Address, className);

    /// <summary>Releases the object in work queued on <see cref="ITaskQueue"/>. Members throw <see cref="ObjectDisposedException"/> from this call on.</summary>
    public void Dispose()
    {
        // The object remains in the list until the queued release runs, so a game end before it runs releases the object instead.
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            taskQueue!.AddTask(Release);
        }
    }

    // Both the queued release and the release as the game ends call this, and only the first to exchange the address releases the object.
    private void Release()
    {
        nint released = Interlocked.Exchange(ref address, 0);
        if (released == 0)
        {
            return;
        }
        unreleased.TryRemove(this, out _);
        Object_ scriptObject = Object_.FromAddress(released);
        // DecRef returns the count that remains. At zero no reference to the object remains, and the game's smart pointer deletes it at that point.
        if (scriptObject.DecRef() == 0)
        {
            scriptObject.Delete();
        }
    }
}

internal static partial class NativePapyrus
{
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_Papyrus_IsInstance(nint scriptObject, string className);
}
