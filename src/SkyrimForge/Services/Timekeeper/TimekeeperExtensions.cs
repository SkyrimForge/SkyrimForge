using SkyrimForge.Events;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge;

/// <summary>Provides extension members for <see cref="ITimekeeper"/>.</summary>
public static class TimekeeperExtensions
{
    extension(ITimekeeper timekeeper)
    {
        /// <summary>Waits for the next frame, so the code after the await runs on the game's thread. A new game or a save load cancels the wait.</summary>
        public Task WaitForGameThreadAsync(CancellationToken cancellationToken = default) => timekeeper.WaitAsync(TimeSpan.Zero, cancellationToken: cancellationToken);

        /// <summary>
        /// Waits for <paramref name="seconds"/> of the time <paramref name="clock"/> measures. Zero or less completes on the next frame.
        /// A new game or a save load cancels the wait.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="clock"/> is not a <see cref="WaitClock"/> value.</exception>
        public Task WaitSecondsAsync(float seconds, WaitClock clock = WaitClock.Unpaused, CancellationToken cancellationToken = default) =>
            timekeeper.WaitAsync(TimeSpan.FromSeconds(seconds), clock, cancellationToken);

        /// <summary>Waits until <paramref name="condition"/> returns true, testing it at the call and then once a frame.</summary>
        /// <param name="condition">Returns whether the wait is over. It runs on the game's thread.</param>
        /// <param name="timeout">
        /// The span of the time <paramref name="clock"/> measures after which the wait ends, or <see cref="Timeout.InfiniteTimeSpan"/> for no limit.
        /// Zero ends it on the next frame.
        /// </param>
        /// <param name="clock">
        /// The clock that measures <paramref name="timeout"/>. Use <see cref="WaitClock.Real"/> for a timeout that passes inside a menu that pauses the game.
        /// </param>
        /// <param name="cancellationToken">Cancels the wait on the next frame. A new game or a save load also cancels it.</param>
        /// <returns>A task whose result is true once <paramref name="condition"/> returns true, or false if <paramref name="timeout"/> passes first.</returns>
        /// <remarks>Subscribe to an event instead where the game raises one for what is awaited. Call on the game's thread.</remarks>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="timeout"/> is negative and not <see cref="Timeout.InfiniteTimeSpan"/>, or <paramref name="clock"/> is not a <see cref="WaitClock"/> value.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="condition"/> is <c>null</c>.</exception>
        public Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout, WaitClock clock = WaitClock.Unpaused, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(condition);
            if (timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "The timeout is negative and not Timeout.InfiniteTimeSpan.");
            }
            if (!Enum.IsDefined(clock))
            {
                throw new ArgumentOutOfRangeException(nameof(clock), clock, "The clock is not a WaitClock value.");
            }
            return Core();

            async Task<bool> Core()
            {
                cancellationToken.ThrowIfCancellationRequested();
                Task? timeoutTask = timeout == Timeout.InfiniteTimeSpan ? null : timekeeper.WaitAsync(timeout, clock, cancellationToken);
                while (!condition())
                {
                    if (timeoutTask is { IsCompleted: true })
                    {
                        // Awaited so a wait canceled by the token or a load throws rather than reporting a timeout.
                        await timeoutTask;
                        return false;
                    }
                    await timekeeper.WaitAsync(TimeSpan.Zero, cancellationToken: cancellationToken);
                }
                return true;
            }
        }
    }
}
