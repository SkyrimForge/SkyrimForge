using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Infrastructure;

internal sealed class Timekeeper : ITimekeeper
{
    private readonly IGameSession session;
    private readonly Lock stateLock = new();

    private readonly List<PendingWait> waits = [];

    private readonly TimeProvider timeProvider;
    private readonly long startTimestamp;

    private TimeSpan elapsed;

    public Timekeeper(IGameEvents events, IGameSession session, TimeProvider timeProvider)
    {
        this.session = session;
        this.timeProvider = timeProvider;
        startTimestamp = timeProvider.GetTimestamp();
        events.OnFrame.Subscribe(OnFrame);
    }

    private TimeSpan RealElapsed => timeProvider.GetElapsedTime(startTimestamp);

    /// <inheritdoc/>
    public Task WaitAsync(TimeSpan duration, WaitClock clock = WaitClock.Unpaused, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), clock, "The clock is not a WaitClock value.");
        }
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }
        var newGameOrSaveLoadingToken = session.NewGameOrSaveLoading;
        var completionSource = new TaskCompletionSource();
        lock (stateLock)
        {
            TimeSpan start = clock == WaitClock.Real ? RealElapsed : elapsed;
            waits.Add(new(clock, start + duration, completionSource, cancellationToken, newGameOrSaveLoadingToken));
        }
        return completionSource.Task;
    }

    /// <inheritdoc/>
    public ICooldown CreateCooldown(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        return new Cooldown(this, duration);
    }

    // Ending waits are collected before any completes, so a continuation that waits again is not ended in this pass.
    // Each wait is tested once, so a cancellation token canceled mid-pass cannot remove a wait without completing it.
    private void OnFrame(FrameEventArgs args)
    {
        List<PendingWait> endingWaits = [];
        TimeSpan realElapsed = RealElapsed;
        lock (stateLock)
        {
            elapsed = args.UnpausedTime;
            waits.RemoveAll(wait =>
            {
                bool due = wait.DueTime <= (wait.Clock == WaitClock.Real ? realElapsed : elapsed);
                bool ends = due || wait.CancellationToken.IsCancellationRequested || wait.NewGameOrSaveLoading.IsCancellationRequested;
                if (ends)
                {
                    endingWaits.Add(wait);
                }
                return ends;
            });
        }
        foreach ((_, _, TaskCompletionSource completionSource, CancellationToken cancellationToken, CancellationToken newGameOrSaveLoadingToken) in endingWaits)
        {
            _ = cancellationToken.IsCancellationRequested ? completionSource.TrySetCanceled(cancellationToken)
                : newGameOrSaveLoadingToken.IsCancellationRequested ? completionSource.TrySetCanceled(newGameOrSaveLoadingToken)
                : completionSource.TrySetResult();
        }
    }

    private sealed class Cooldown(Timekeeper timekeeper, TimeSpan duration) : ICooldown
    {
        private TimeSpan dueTime;
        private CancellationToken newGameOrSaveLoadingToken;

        public bool IsActive
        {
            get
            {
                lock (timekeeper.stateLock)
                {
                    return IsActiveLocked();
                }
            }
        }

        public bool TryStart()
        {
            var newGameOrSaveLoadingToken = timekeeper.session.NewGameOrSaveLoading;
            lock (timekeeper.stateLock)
            {
                if (IsActiveLocked())
                {
                    return false;
                }
                dueTime = timekeeper.elapsed + duration;
                this.newGameOrSaveLoadingToken = newGameOrSaveLoadingToken;
                return true;
            }
        }

        // Called with stateLock held.
        private bool IsActiveLocked() => !newGameOrSaveLoadingToken.IsCancellationRequested && timekeeper.elapsed < dueTime;
    }

    private sealed record PendingWait(WaitClock Clock, TimeSpan DueTime, TaskCompletionSource CompletionSource, CancellationToken CancellationToken, CancellationToken NewGameOrSaveLoading);
}
