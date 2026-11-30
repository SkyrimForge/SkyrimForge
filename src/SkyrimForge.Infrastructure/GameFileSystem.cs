using SkyrimForge.Events;
using SkyrimForge.Game.BSResource;
using System;
using System.IO;

namespace SkyrimForge.Infrastructure;

internal sealed class GameFileSystem : IGameFileSystem
{
    // Written by the data-loaded message, which arrives on another thread.
    private volatile bool dataLoaded;

    public GameFileSystem(IGameEvents events)
    {
        events.OnDataLoaded.Subscribe(_ => dataLoaded = true);
    }

    /// <inheritdoc/>
    public bool Exists(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        ThrowIfDataNotLoaded();
        return NativeGlobals.SF_GameFileSystem_Exists(GetGamePath(path));
    }

    /// <inheritdoc/>
    public unsafe byte[] ReadAllBytes(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        ThrowIfDataNotLoaded();
        ErrorCode error = NativeGlobals.SF_GameFileSystem_ReadAll(GetGamePath(path), out nint buffer, out nint data, out ulong length);
        if (error == ErrorCode.kNotExist)
        {
            throw new FileNotFoundException($"The game found no file at {path}.", path);
        }
        if (error != ErrorCode.kNone)
        {
            throw new IOException($"The game returned {error} reading {path}.");
        }
        try
        {
            return new ReadOnlySpan<byte>((void*)data, checked((int)length)).ToArray();
        }
        finally
        {
            NativeGlobals.SF_GameFileSystem_Release(buffer);
        }
    }

    private static string GetGamePath(string path) => path.Replace('/', '\\');

    // The game faults when it looks a file up during IPlugin.Start.
    private void ThrowIfDataNotLoaded()
    {
        if (!dataLoaded)
        {
            throw new InvalidOperationException("The game's files can be read only once IGameEvents.OnDataLoaded has been raised.");
        }
    }
}
