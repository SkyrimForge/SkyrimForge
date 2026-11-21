using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

internal sealed class CalendarTimerFactory : ICalendarTimerFactory
{
    private readonly IGameSession session;
    private readonly IPerPluginSavedState savedState;
    private readonly ILog log;
    private readonly Func<TimeSpan> getTimePassed;
    private readonly List<CalendarTimer> timers = [];

    private TimeSpan? nextDueTime;

    internal CalendarTimerFactory(IGameEvents events, IGameSession session, IPerPluginSavedState savedState, ILog log, Func<TimeSpan> getTimePassed)
    {
        this.session = session;
        this.savedState = savedState;
        this.log = log;
        this.getTimePassed = getTimePassed;
        events.OnFrame.Subscribe(_ => Check());
        events.OnGameBegin.Subscribe(_ => UpdateNextDueTime());
    }

    /// <inheritdoc/>
    public ICalendarTimer Create(string key)
    {
        const string keyPrefix = "SkyrimForge.CalendarTimer.";
        ArgumentNullException.ThrowIfNull(key);
        if (timers.Any(timer => timer.Key == key))
        {
            throw new ArgumentException($"This plugin already created a calendar timer with the key \"{key}\".", nameof(key));
        }
        var timer = new CalendarTimer(key, savedState.GetRecordPair<SavedCalendarTimer>(keyPrefix + key), getTimePassed, UpdateNextDueTime, log);
        timers.Add(timer);
        // A timer created in a game in progress can be running in it.
        UpdateNextDueTime();
        return timer;
    }

    private void UpdateNextDueTime() => nextDueTime = timers.Min(timer => timer.DueTime);

    private void Check()
    {
        // Frames run at the main menu and during a load.
        if (!session.IsGameInProgress || nextDueTime is not { } dueTime)
        {
            return;
        }
        TimeSpan now = getTimePassed();
        if (now < dueTime)
        {
            return;
        }
        // Copied since a handler can create a timer.
        foreach (CalendarTimer timer in timers.ToArray())
        {
            timer.RaiseIfDue(now);
        }
        UpdateNextDueTime();
    }
}
