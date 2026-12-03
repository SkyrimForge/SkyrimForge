using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>Says lines from an object reference that is not an actor, such as a statue, a door, or an activator, in an actor's voice.</summary>
/// <remarks>
/// The game plays each response's voice from the reference and shows its text as a subtitle under the reference.
/// Await each call before making the next for the same reference, since each call detects the end of its line from the line the reference is saying.
/// Call members on the game's thread.
/// </remarks>
public interface IObjectReferenceSpeech
{
    // The message of the compile error and of the exception for an actor.
    internal const string ActorError = "An Actor, a Character, or a PlayerCharacter cannot be passed as the reference. "
        + "IUnvoicedSpeech says the unvoiced lines of an Actor, a Character, or a PlayerCharacter, and a SceneLine in a QuestScene says their voiced lines.";

    /// <summary>Says <paramref name="responses"/> in order from <paramref name="reference"/>.</summary>
    /// <param name="reference">The reference the line is said from.</param>
    /// <param name="voiceActor">
    /// The actor whose voice type selects the recording of a response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/>.
    /// A response that names its own voice file, or none, sounds the same for any actor, such as the player.
    /// </param>
    /// <param name="responses">The responses said.</param>
    /// <returns>
    /// A task that completes when the last response ends. It is canceled when a save starts loading or a new game begins,
    /// and faults with <see cref="InvalidOperationException"/> if the game does not begin a response within 2 seconds of unpaused time.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="reference"/> is an <see cref="Actor"/>. <see cref="IUnvoicedSpeech"/> says the unvoiced lines of an <see cref="Actor"/>, a <see cref="Character"/>,
    /// or a <see cref="PlayerCharacter"/>, and a <see cref="Quests.SceneLine"/> in a <see cref="Quests.QuestScene"/> says their voiced lines.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">A response's voice file does not exist.</exception>
    /// <exception cref="InvalidOperationException">
    /// A response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>
    /// names a topic info or a response number that does not exist.
    /// </exception>
    Task SayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor;

    /// <summary>
    /// Makes a call with an actor fail to compile, since the game ignores a line an actor is given while it speaks, and then raises no end event for the line it was saying.
    /// </summary>
    /// <remarks>
    /// A <see cref="Character"/> or a <see cref="PlayerCharacter"/> converts to <see cref="Actor"/> and selects this overload too.
    /// </remarks>
    [Obsolete(ActorError, true, DiagnosticId = "SF0005")]
    Task SayAsync<TActor>(Actor reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor;
}
