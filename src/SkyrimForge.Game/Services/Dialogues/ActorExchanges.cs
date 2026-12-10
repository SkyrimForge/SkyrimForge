using SkyrimForge.Events;
using System;
using System.Collections.Generic;

namespace SkyrimForge.Game;

// Shared by every plugin's dialogue branches, so that an actor is in one exchange at a time.
// Call members on the game's thread.
internal sealed class ActorExchanges
{
    // Each actor's listener as a handle, since the game can free an actor during an exchange.
    private readonly Dictionary<FormId<Actor>, ReferenceHandle<Actor>> listeners = [];

    public ActorExchanges(IGameEvents events) =>
        // A load ends every exchange, and the game can reuse the actors' form IDs.
        events.OnNewGameOrSaveLoading.Subscribe(_ => listeners.Clear());

    internal Actor? GetListener(Actor speaker) => listeners.TryGetValue(speaker.FormId, out ReferenceHandle<Actor> listenerHandle) ? listenerHandle.ReferenceOrNull : null;

    internal void Begin(Actor speaker, Actor listener)
    {
        if (speaker.FormId == listener.FormId)
        {
            throw new ArgumentException($"The speaker and the listener of an exchange are the same actor, {speaker.FormId}.", nameof(listener));
        }
        bool listenersContainsSpeaker = listeners.ContainsKey(speaker.FormId);
        bool listenersContainsListener = listeners.ContainsKey(listener.FormId);
        if (listenersContainsSpeaker || listenersContainsListener)
        {
            throw new InvalidOperationException($"The actor {(listenersContainsSpeaker ? speaker.FormId : listener.FormId)} is in an exchange already.");
        }
        listeners[speaker.FormId] = listener.Handle;
        listeners[listener.FormId] = speaker.Handle;
    }

    // Call only for an exchange that no load has ended, since the actors can be in another exchange after a load.
    internal void End(FormId<Actor> speakerId, FormId<Actor> listenerId)
    {
        listeners.Remove(speakerId);
        listeners.Remove(listenerId);
    }
}
