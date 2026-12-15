using SkyrimForge.Game;
using System.Collections.Generic;

namespace SkyrimForge.Dialogue;

/// <summary>
/// The outcome of <see cref="IObjectReferenceSpeech.TrySayAsync{TActor}(ObjectReference, TActor, IEnumerable{TopicResponse})"/>.
/// Each value other than <see cref="Said"/> is a state in which the game does not say an actor's line, listed in the order the game tests them.
/// </summary>
public enum SayOutcome
{
    /// <summary>The game said every response.</summary>
    Said,

    /// <summary>The actor has no AI process, as for a disabled actor.</summary>
    NoAIProcess,

    /// <summary>The actor is dead.</summary>
    Dead,

    /// <summary>The player is sleeping or waiting.</summary>
    PlayerSleepingOrWaiting,

    /// <summary>The actor's AI process level is not <see cref="PROCESS_TYPE.kHigh"/>, as for an actor whose cell is not loaded.</summary>
    ProcessLevelNotHigh,

    /// <summary>
    /// The actor is essential or protected and in the life state <see cref="ACTOR_LIFE_STATE.kEssentialDown"/>,
    /// which the game sets in place of an essential actor's death while the INI setting bEssentialTakeNoDamage:GamePlay is on.
    /// </summary>
    EssentialDown
}
