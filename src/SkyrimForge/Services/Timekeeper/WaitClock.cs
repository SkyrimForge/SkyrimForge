using SkyrimForge.Events;

namespace SkyrimForge;

/// <summary>The time a wait measures.</summary>
public enum WaitClock
{
    /// <summary><see cref="FrameEventArgs.UnpausedTime"/>, which does not advance while a menu pauses the game.</summary>
    Unpaused,

    /// <summary>Elapsed real time, which advances while a menu pauses the game.</summary>
    Real
}
