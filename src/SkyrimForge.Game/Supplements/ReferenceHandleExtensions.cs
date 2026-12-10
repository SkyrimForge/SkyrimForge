using System;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="ReferenceHandle{TReference}"/>.</summary>
public static class ReferenceHandleExtensions
{
    extension<TReference>(ReferenceHandle<TReference> handle) where TReference : struct, IObjectReference
    {
        /// <summary>The reference the handle identifies, which each read looks up.</summary>
        /// <exception cref="ReferenceFreedException">The game has freed the reference.</exception>
        /// <exception cref="InvalidOperationException">The reference is not a <typeparamref name="TReference"/>.</exception>
        /// <exception cref="ArgumentException"><see cref="FormCasts"/> declares no cast to <typeparamref name="TReference"/>.</exception>
        public TReference Reference
        {
            get
            {
                ObjectReference reference = ObjectReference.LookupByHandle(handle.Value) ?? throw new ReferenceFreedException(handle);
                return FormCasts.CastOrNull<ObjectReference, TReference>(reference)
                    ?? throw new InvalidOperationException($"The handle {handle} identifies a reference that is not a {typeof(TReference).Name}.");
            }
        }

        /// <summary>
        /// The reference the handle identifies, which each read looks up. Null means the game has freed the reference or the reference is not a <typeparamref name="TReference"/>.
        /// </summary>
        /// <exception cref="ArgumentException"><see cref="FormCasts"/> declares no cast to <typeparamref name="TReference"/>.</exception>
        public TReference? ReferenceOrNull => ObjectReference.LookupByHandle(handle.Value) is { } reference ? FormCasts.CastOrNull<ObjectReference, TReference>(reference) : null;
    }
}
