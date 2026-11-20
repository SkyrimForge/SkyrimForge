using System;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="SoundDescriptor"/>.</summary>
public static class SoundDescriptorExtensions
{
    // CommonLib's default for BSAudioManager.GetSoundHandle's flags.
    private const uint defaultFlags = 0x1A;

    extension(SoundDescriptor descriptor)
    {
        /// <summary>Plays the sound without setting a position, for a sound that needs none, such as an interface sound.</summary>
        /// <param name="audioManager">The game's audio manager.</param>
        /// <param name="flags">The flags passed to BSAudioManager.GetSoundHandle. The default is CommonLib's default for that call.</param>
        /// <returns>The playback, or <c>null</c> if the game did not start the sound.</returns>
        /// <remarks>Call on the game's thread.</remarks>
        public SoundInstance? Play(BSAudioManager audioManager, uint flags = defaultFlags) => Start(descriptor, audioManager, flags, null);

        /// <summary>Plays the sound at <paramref name="source"/>'s position, following its 3D as it moves.</summary>
        /// <param name="audioManager">The game's audio manager.</param>
        /// <param name="source">The reference the sound plays from.</param>
        /// <param name="flags">The flags passed to BSAudioManager.GetSoundHandle. The default is CommonLib's default for that call.</param>
        /// <returns>The playback, or <c>null</c> if the game did not start the sound.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="source"/> has no 3D.</exception>
        /// <remarks>Call on the game's thread.</remarks>
        public SoundInstance? Play<TSource>(BSAudioManager audioManager, TSource source, uint flags = defaultFlags) where TSource : IObjectReference
        {
            if (source.GetCurrent3D() is not { } node)
            {
                throw new InvalidOperationException("The source reference has no loaded 3D.");
            }
            return Start(descriptor, audioManager, flags, handle =>
            {
                handle.SetPosition(source.GetPosition());
                handle.SetObjectToFollow(node);
            });
        }
    }

    // The sound continues to play after the handle is deleted.
    private static SoundInstance? Start(SoundDescriptor descriptor, BSAudioManager audioManager, uint flags, Action<BSSoundHandle>? place)
    {
        BSSoundHandle handle = BSSoundHandle.New();
        try
        {
            if (audioManager.GetSoundHandle(handle, descriptor.AsBSISoundDescriptor(), flags))
            {
                // SetPosition and Play return false only for a handle without a sound ID, which GetSoundHandle has assigned by this point.
                place?.Invoke(handle);
                handle.Play();
                return new SoundInstance(handle.SoundID);
            }
            return null;
        }
        finally
        {
            handle.Delete();
        }
    }
}
