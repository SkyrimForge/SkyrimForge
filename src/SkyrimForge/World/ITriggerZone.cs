using SkyrimForge.Events;

namespace SkyrimForge.World;

/// <summary>A zone <see cref="ITriggerZoneFactory"/> creates.</summary>
/// <remarks>Members can be called on any thread, and the events are raised on the game's thread.</remarks>
public interface ITriggerZone
{
    /// <summary>Whether the tracked reference was inside at the latest check, as stored in the loaded game.</summary>
    bool IsInside { get; }

    /// <summary>Raised at the check that finds the tracked reference inside after outside.</summary>
    IGameEvent<TriggerZoneEventArgs> OnEnter { get; }

    /// <summary>Raised at the check that finds the tracked reference outside after inside.</summary>
    /// <remarks>A center or tracked function returning null, or a center or tracked reference the game no longer has, counts as outside.</remarks>
    IGameEvent<TriggerZoneEventArgs> OnLeave { get; }
}
