using SkyrimForge.Game;

namespace SkyrimForge.Papyrus;

/// <summary>Provides extension members for <see cref="IPapyrusObject"/>.</summary>
public static class PapyrusObjectExtensions
{
    extension<T>(T self) where T : IPapyrusObject
    {
        /// <summary>This object with its Papyrus functions callable on it: <c>await actor.Papyrus.GetLevel()</c>.</summary>
        /// <remarks>
        /// A call runs in the Papyrus VM a frame or two later, and its task completes in work queued on <see cref="ITaskQueue"/>.
        /// A view's own declaration of the same function returns on the calling thread.
        /// </remarks>
        public PapyrusScript<T> Papyrus => new(self);
    }
}
