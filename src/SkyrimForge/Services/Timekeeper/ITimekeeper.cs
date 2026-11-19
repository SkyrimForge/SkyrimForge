using SkyrimForge.Events;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge;

/// <summary>Waits measured by <see cref="FrameEventArgs.UnpausedTime"/> or by real time, and cooldowns measured by <see cref="FrameEventArgs.UnpausedTime"/>.</summary>
public interface ITimekeeper
{
    /// <summary>
    /// Waits for <paramref name="duration"/> of the time <paramref name="clock"/> measures, completing on the first frame at or after it ends.
    /// Zero or less completes on the next frame.
    /// </summary>
    /// <param name="duration">How long to wait.</param>
    /// <param name="clock">The clock that measures <paramref name="duration"/>. Use <see cref="WaitClock.Real"/> for a delay or a retry inside a menu that pauses the game.</param>
    /// <param name="cancellationToken">Cancels the wait on the next frame.</param>
    /// <remarks>
    /// The task completes inside <see cref="IGameEvents.OnFrame"/>, so the continuation may call the game.
    /// A new game or a save load also cancels the wait on the next frame. Do not block on a task on the game's thread.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="clock"/> is not a <see cref="WaitClock"/> value.</exception>
    Task WaitAsync(TimeSpan duration, WaitClock clock = WaitClock.Unpaused, CancellationToken cancellationToken = default);

    /// <summary>Creates an <see cref="ICooldown"/> for <paramref name="duration"/> of <see cref="FrameEventArgs.UnpausedTime"/> from each start.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is zero or less.</exception>
    ICooldown CreateCooldown(TimeSpan duration);
}
