using System;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="Sound"/>.</summary>
public static class SoundExtensions
{
    private static readonly TimeSpan startLimit = TimeSpan.FromSeconds(1);

    extension(Sound sound)
    {
        /// <summary>Plays the sound from <paramref name="source"/>, as Papyrus's Play does.</summary>
        /// <returns>The playback, or <c>null</c> if the game did not start the sound.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="source"/> has no 3D.</exception>
        /// <remarks>Call on the game's thread.</remarks>
        public SoundInstance? Play<TSource>(BSAudioManager audioManager, TSource source) where TSource : IObjectReference
        {
            // The flags Papyrus's Play passes to GetSoundHandle.
            const uint playFlags = 0x10;
            return GetDescriptor(sound) is { } descriptor ? descriptor.Play(audioManager, source, playFlags) : null;
        }

        /// <summary>Plays the sound from <paramref name="source"/> and waits for it to finish, as Papyrus's PlayAndWait does.</summary>
        /// <returns>True once the sound has finished, and false if the game did not start it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="timekeeper"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="source"/> has no 3D. The exception is stored in the returned task.</exception>
        /// <remarks>Canceling leaves the sound playing. A new game or a save load cancels the wait. Call on the game's thread.</remarks>
        public Task<bool> PlayAndWaitAsync<TSource>(BSAudioManager audioManager, ITimekeeper timekeeper, TSource source, CancellationToken cancellationToken = default)
            where TSource : IObjectReference
        {
            // The flags Papyrus's PlayAndWait passes to GetSoundHandle.
            const uint playAndWaitFlags = 0x11;
            ArgumentNullException.ThrowIfNull(timekeeper);
            return Core();

            async Task<bool> Core()
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (GetDescriptor(sound) is { } descriptor && descriptor.Play(audioManager, source, playAndWaitFlags) is { } instance)
                {
                    // The audio manager's thread registers a sound after Play returns, and IsPlaying returns false until then.
                    await timekeeper.WaitUntilAsync(() => instance.IsPlaying, startLimit, WaitClock.Real, cancellationToken);
                    await timekeeper.WaitUntilAsync(() => !instance.IsPlaying, Timeout.InfiniteTimeSpan, cancellationToken: cancellationToken);
                    return true;
                }
                return false;
            }
        }
    }

    private static SoundDescriptor? GetDescriptor(Sound sound)
    {
        if (!sound.IsInitialized())
        {
            sound.InitItem();
        }
        return sound.Descriptor;
    }
}
