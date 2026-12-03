using SkyrimForge.Events;
using SkyrimForge.World;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

internal sealed class TriggerZoneFactory : ITriggerZoneFactory
{
    private static readonly TimeSpan checkInterval = TimeSpan.FromSeconds(0.25);

    private readonly IGameSession session;
    private readonly IPerPluginSavedState savedState;
    private readonly ILog log;
    private readonly Func<WorldspaceOrCellPosition?> getPlayerPosition;
    private readonly Func<FormId<ObjectReference>, WorldspaceOrCellPosition?> getReferencePosition;
    private readonly List<Zone> zones = [];

    internal TriggerZoneFactory(IGameEvents events, IGameSession session, IPerPluginSavedState savedState, ILog log, Func<WorldspaceOrCellPosition?> getPlayerPosition,
        Func<FormId<ObjectReference>, WorldspaceOrCellPosition?> getReferencePosition)
    {
        this.session = session;
        this.savedState = savedState;
        this.log = log;
        this.getPlayerPosition = getPlayerPosition;
        this.getReferencePosition = getReferencePosition;
        events.OnFrame.SubscribeEvery(checkInterval, _ => Check());
    }

    internal static TriggerZoneFactory Create(GameTarget gameTarget, IGameEvents events, IGameSession session, IPerPluginSavedState savedState, ILog log) =>
        new(events, session, savedState, log, () => gameTarget.Player.Is3DLoaded() ? GetWorldspaceOrCellPosition(gameTarget.Player) : null, referenceId => referenceId.FormOrNull is { } reference ? GetWorldspaceOrCellPosition(reference) : null);

    /// <inheritdoc/>
    public ITriggerZone Create(string key, Func<FormId<ObjectReference>?> getCenterId, float radius, Func<FormId<ObjectReference>?>? getTrackedId = null)
    {
        const string keyPrefix = "SkyrimForge.TriggerZone.";
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(getCenterId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        if (zones.Any(zone => zone.Key == key))
        {
            throw new ArgumentException($"This plugin already created a trigger zone with the key \"{key}\".", nameof(key));
        }
        var zone = new Zone(key, getCenterId, radius, getTrackedId, savedState.GetPair<bool>(keyPrefix + key), log);
        zones.Add(zone);
        return zone;
    }

    private void Check()
    {
        // Frames run at the main menu, before the game may have built the player, and during a load, before the load has moved the player.
        if (!session.IsGameInProgress || zones.Count == 0 || getPlayerPosition() is not { } position)
        {
            return;
        }
        // Copied since a handler can create a zone.
        foreach (Zone zone in zones.ToArray())
        {
            zone.Update(position, getReferencePosition);
        }
    }

    private static WorldspaceOrCellPosition? GetWorldspaceOrCellPosition<TReference>(TReference reference) where TReference : IObjectReference =>
        reference.GetWorldspace() is { } worldspace ? new WorldspaceOrCellPosition(worldspace.FormId, reference.GetPosition())
        : reference.ParentCell is { } cell ? new WorldspaceOrCellPosition(cell.FormId, reference.GetPosition())
        : null;

    private sealed class Zone(string key, Func<FormId<ObjectReference>?> getCenterId, float radius, Func<FormId<ObjectReference>?>? getTrackedId, ISavedStatePair<bool> isInsidePair, ILog log) : ITriggerZone
    {
        private readonly GameEvent<TriggerZoneEventArgs> onEnter = new(ex => log.Write($"A subscriber to the OnEnter of the trigger zone \"{key}\" threw: {ex}"));
        private readonly GameEvent<TriggerZoneEventArgs> onLeave = new(ex => log.Write($"A subscriber to the OnLeave of the trigger zone \"{key}\" threw: {ex}"));
        private bool functionThrew;

        internal string Key { get; } = key;

        /// <inheritdoc/>
        public bool IsInside => isInsidePair.Value == true;

        /// <inheritdoc/>
        public IGameEvent<TriggerZoneEventArgs> OnEnter => onEnter;

        /// <inheritdoc/>
        public IGameEvent<TriggerZoneEventArgs> OnLeave => onLeave;

        internal void Update(WorldspaceOrCellPosition playerPosition, Func<FormId<ObjectReference>, WorldspaceOrCellPosition?> referencePosition)
        {
            if (functionThrew)
            {
                return;
            }
            FormId<ObjectReference>? centerId, trackedId;
            try
            {
                centerId = getCenterId();
                trackedId = getTrackedId?.Invoke();
            }
            catch (Exception ex)
            {
                functionThrew = true;
                log.Write($"A function given to the trigger zone \"{Key}\" threw, and the zone is no longer tested: {ex}");
                return;
            }
            WorldspaceOrCellPosition? trackedPosition = getTrackedId == null ? playerPosition : trackedId is { } tracked ? referencePosition(tracked) : null;
            bool isInside = centerId is { } center && referencePosition(center) is { } centerPosition && trackedPosition is { } position
                && centerPosition.WorldspaceOrCellId == position.WorldspaceOrCellId && centerPosition.Position.GetDistance(position.Position) <= radius;
            if (isInside == IsInside)
            {
                return;
            }
            // Stored as null outside, so a zone the tracked reference never entered stores nothing.
            isInsidePair.Value = isInside ? true : null;
            (isInside ? onEnter : onLeave).Raise(new TriggerZoneEventArgs(centerId));
        }
    }
}
