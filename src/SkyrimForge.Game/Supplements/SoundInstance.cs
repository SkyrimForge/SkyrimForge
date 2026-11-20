using System;

namespace SkyrimForge.Game;

/// <summary>A playback the game started.</summary>
public readonly record struct SoundInstance
{
    internal SoundInstance(uint id)
    {
        Id = id;
    }

    /// <summary>The game's ID of the playback, which Papyrus's Sound.Play returns as an int.</summary>
    public uint Id { get; }

    /// <summary>Gets whether the playback is playing.</summary>
    /// <remarks>False until the audio manager's thread registers the playback, which happens after Play returns, and false once it ends. Read on the game's thread.</remarks>
    public bool IsPlaying => WithHandle(handle => handle.IsPlaying());

    /// <summary>Stops the playback, as Papyrus's Sound.StopInstance does.</summary>
    /// <remarks>Call on the game's thread.</remarks>
    public void Stop() => WithHandle(handle => handle.Stop());

    /// <summary>Sets the playback's volume, as Papyrus's Sound.SetInstanceVolume does.</summary>
    /// <param name="volume">The volume, from 0 to 1.</param>
    /// <remarks>Call on the game's thread.</remarks>
    public void SetVolume(float volume) => WithHandle(handle => handle.SetVolume(volume));

    /// <summary>Lowers the playback's volume to silence over <paramref name="duration"/> and then stops it, as BSSoundHandle.FadeOutAndRelease does.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative or longer than 65,535 milliseconds.</exception>
    /// <remarks>Call on the game's thread.</remarks>
    public void FadeOut(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(duration, TimeSpan.FromMilliseconds(ushort.MaxValue));
        WithHandle(handle => handle.FadeOutAndRelease((ushort)duration.TotalMilliseconds));
    }

    private T WithHandle<T>(Func<BSSoundHandle, T> call)
    {
        BSSoundHandle handle = BSSoundHandle.New();
        try
        {
            handle.SoundID = Id;
            return call(handle);
        }
        finally
        {
            handle.Delete();
        }
    }
}
