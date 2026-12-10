using System;

namespace SkyrimForge.Game;

/// <summary>The exception thrown when a <see cref="ReferenceHandle{TReference}"/>'s reference is read after the game has freed the reference.</summary>
/// <remarks>
/// The game frees references during play, such as a created reference after the player leaves its cell, or a deleted one.
/// An event handler that throws it is dropped, as for any other exception. Code that can continue without the reference reads the handle's <c>ReferenceOrNull</c>,
/// which returns null instead.
/// </remarks>
public sealed class ReferenceFreedException : InvalidOperationException
{
    internal ReferenceFreedException(ReferenceHandle<ObjectReference> handle)
        : base($"No reference has the handle {handle}, since the game has freed the reference.")
    {
    }
}
