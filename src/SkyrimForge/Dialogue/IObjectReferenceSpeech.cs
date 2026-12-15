using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>Says lines from an object reference, such as an actor, a statue, a door, or an activator, outside a scene and with no quest alias.</summary>
/// <remarks>
/// The game shows each response's text as a subtitle under the reference.
/// Before each response of an actor, the call waits until the actor is not talking, since the game ignores a line given to an actor while it talks.
/// During that wait and after it, the call tests the actor for the states <see cref="SayOutcome"/> lists, in which the game says no line,
/// and ends without passing the response to the game if one applies.
/// The game makes none of these tests for a reference that is not an actor, and says its response even with its 3D unloaded.
/// Await each call before making the next for the same reference, since each call detects the end of its line from the line the reference is saying.
/// Call members on the game's thread.
/// </remarks>
public interface IObjectReferenceSpeech
{
    /// <summary>Says <paramref name="responses"/> in order from <paramref name="reference"/>.</summary>
    /// <param name="reference">The reference the line is said from.</param>
    /// <param name="voiceActor">
    /// The actor whose voice type selects the recording of a response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/>.
    /// A response that names its own voice file, or none, sounds the same for any actor, such as the player.
    /// </param>
    /// <param name="responses">The responses said.</param>
    /// <returns>
    /// A task that completes when the last response ends. It is canceled when a save starts loading or a new game begins.
    /// It faults with <see cref="ReferenceFreedException"/> if, before a response is said, the game has freed <paramref name="reference"/>,
    /// or <paramref name="voiceActor"/> where <paramref name="reference"/> is not an actor, and with <see cref="InvalidOperationException"/> if the game would not say a response,
    /// for a reason <see cref="SayOutcome"/> lists and <see cref="TrySayAsync{TActor}(ObjectReference, TActor, IEnumerable{TopicResponse})"/> returns,
    /// or does not say one within 2 seconds of unpaused time.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    /// <exception cref="System.IO.FileNotFoundException">A response's voice file does not exist.</exception>
    /// <exception cref="InvalidOperationException">
    /// A response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>
    /// names a topic info or a response number that does not exist.
    /// </exception>
    Task SayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor;

    /// <summary>Says <paramref name="responses"/> in order from <paramref name="reference"/> until the game would not say one.</summary>
    /// <inheritdoc cref="SayAsync{TActor}(ObjectReference, TActor, IEnumerable{TopicResponse})" path="/param"/>
    /// <returns>
    /// A task that completes when the last response ends, with <see cref="SayOutcome.Said"/> as its <see cref="SayResult.Outcome"/>,
    /// or before the first response the game would not say, with the reason as the outcome.
    /// It is canceled when a save starts loading or a new game begins.
    /// It faults with <see cref="ReferenceFreedException"/> if, before a response is said, the game has freed <paramref name="reference"/>,
    /// or <paramref name="voiceActor"/> where <paramref name="reference"/> is not an actor,
    /// and with <see cref="InvalidOperationException"/> if the game does not say a response within 2 seconds of unpaused time for a reason <see cref="SayOutcome"/> does not list.
    /// </returns>
    /// <inheritdoc cref="SayAsync{TActor}(ObjectReference, TActor, IEnumerable{TopicResponse})" path="/exception"/>
    Task<SayResult> TrySayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor;

    /// <summary>Says <paramref name="responses"/> in order from <paramref name="speaker"/>.</summary>
    /// <param name="speaker">The actor that says the responses.</param>
    /// <param name="voiceActor">
    /// The actor whose voice type selects the recording of a response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/>, usually <paramref name="speaker"/>.
    /// </param>
    /// <param name="lookAt">
    /// The reference <paramref name="speaker"/> looks at until the last response ends, after which its look target is cleared. Null leaves its look target unchanged.
    /// </param>
    /// <param name="responses">The responses said.</param>
    /// <returns>
    /// A task that completes when the last response ends. It is canceled when a save starts loading or a new game begins.
    /// It faults with <see cref="ReferenceFreedException"/> if, before a response is said, the game has freed <paramref name="speaker"/>,
    /// and with <see cref="InvalidOperationException"/> if the game would not say a response,
    /// for a reason <see cref="SayOutcome"/> lists and <see cref="TrySayAsync{TActor}(Actor, TActor, ObjectReference?, IEnumerable{TopicResponse})"/> returns,
    /// or does not say one within 2 seconds of unpaused time.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    /// <exception cref="System.IO.FileNotFoundException">A response's voice file does not exist.</exception>
    /// <exception cref="InvalidOperationException">
    /// A response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>
    /// names a topic info or a response number that does not exist.
    /// </exception>
    Task SayAsync<TActor>(Actor speaker, TActor voiceActor, ObjectReference? lookAt, params IEnumerable<TopicResponse> responses) where TActor : IActor;

    /// <summary>Says <paramref name="responses"/> in order from <paramref name="speaker"/> until the game would not say one.</summary>
    /// <inheritdoc cref="SayAsync{TActor}(Actor, TActor, ObjectReference?, IEnumerable{TopicResponse})" path="/param"/>
    /// <returns>
    /// A task that completes when the last response ends, with <see cref="SayOutcome.Said"/> as its <see cref="SayResult.Outcome"/>,
    /// or before the first response the game would not say, with the reason as the outcome.
    /// It is canceled when a save starts loading or a new game begins.
    /// It faults with <see cref="ReferenceFreedException"/> if, before a response is said, the game has freed <paramref name="speaker"/>,
    /// and with <see cref="InvalidOperationException"/> if the game does not say a response within 2 seconds of unpaused time for a reason <see cref="SayOutcome"/> does not list.
    /// </returns>
    /// <inheritdoc cref="SayAsync{TActor}(Actor, TActor, ObjectReference?, IEnumerable{TopicResponse})" path="/exception"/>
    Task<SayResult> TrySayAsync<TActor>(Actor speaker, TActor voiceActor, ObjectReference? lookAt, params IEnumerable<TopicResponse> responses) where TActor : IActor;
}
