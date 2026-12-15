using SkyrimForge.Events;
using SkyrimForge.Game;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>A dialogue branch created by <see cref="IDialogueBranchFactory"/>.</summary>
/// <remarks>Call members on the game's thread.</remarks>
public interface IDialogueBranch
{
    /// <summary>Shows the branch in conversations with <paramref name="speaker"/> only, replacing any earlier speaker.</summary>
    /// <remarks>
    /// A call during a conversation with the speaker shows the topics after the next reply. A save starting to load or a new game beginning hides the branch.
    /// The branch clears its speaker in its own <see cref="IGameEvents.OnSaveLoaded"/> handler, subscribed when the branch is created,
    /// so subscribe a handler that calls this after creating the branch.
    /// The branch identifies the speaker by its address, which the game can reuse once the speaker is deleted, so hide the branch before deleting the speaker.
    /// </remarks>
    void Show<TSpeaker>(TSpeaker speaker) where TSpeaker : IActor;

    /// <summary>Shows the branch in conversations with the actor <paramref name="getSpeaker"/> returns, and hides the branch while it returns null.</summary>
    /// <remarks>
    /// <paramref name="getSpeaker"/> is called on each frame while no conversation with the current speaker is open.
    /// The function replaces any earlier speaker, and remains in place when a save starts loading or a new game begins.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="getSpeaker"/> is <c>null</c>.</exception>
    void Show(Func<Actor?> getSpeaker);

    /// <summary>
    /// Shows the branch in conversations with the actor that fills <paramref name="speaker"/>,
    /// and hides the branch while the alias is empty or <paramref name="condition"/> returns false.
    /// </summary>
    /// <remarks>
    /// <paramref name="condition"/> is called on each frame while no conversation with the current speaker is open.
    /// The alias replaces any earlier speaker, and remains in place when a save starts loading or a new game begins.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="speaker"/> is <c>null</c>.</exception>
    void Show(QuestReferenceAlias speaker, Func<bool>? condition = null);

    /// <summary>Shows the branch in conversations with each actor <paramref name="speakerFilter"/> accepts, one conversation at a time.</summary>
    /// <remarks>
    /// <paramref name="speakerFilter"/> is called for the actor under the crosshair at once, and then each time the crosshair lands on an actor,
    /// except during a conversation with the current speaker.
    /// It is also called for the current speaker on each frame the crosshair is on that actor, and once as a conversation ends.
    /// The filter replaces any earlier speaker, and remains in place when a save starts loading or a new game begins.
    /// A conversation the actor starts, such as a force greet, shows the branch only if the crosshair last landed on that actor.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="speakerFilter"/> is <c>null</c>.</exception>
    void Show(Func<Actor, bool> speakerFilter);

    /// <summary>Hides every topic of the branch, after the next reply if a conversation is open.</summary>
    void Hide();

    /// <summary>Says the branch's lines between two actors outside a conversation with the player, beginning with the greeting line <paramref name="speaker"/> says.</summary>
    /// <remarks>
    /// After each line, the other actor says the line chosen from the first of that line's choices the menu would show for that actor.
    /// Lines are chosen as the remarks of <see cref="DialogueLine"/> describe, and the choices after a topic's line are the line's and then the topic's.
    /// The exchange ends after a line whose <see cref="DialogueLine.IsGoodbye"/>, or whose topic's <see cref="DialogueTopic.IsGoodbye"/>, is true,
    /// or when no line passes for the actor whose turn it is. It also ends before a line if either actor has no 3D loaded, is dead, is in combat,
    /// or is in a conversation with the player. While it lasts, <see cref="IDialogueBranchFactory.GetExchangeListener"/> returns each actor for the other.
    /// Each line is said as <see cref="IObjectReferenceSpeech.SayAsync{TActor}(Actor, TActor, ObjectReference?, IEnumerable{TopicResponse})"/> says it,
    /// with the speaker looking at the listener. As the speaker begins a line, the line counts as said, and its topic's <see cref="DialogueTopic.BeginCallback"/> runs,
    /// then its own <see cref="DialogueLine.BeginCallback"/>. The end callbacks run once the responses and the begin callbacks have ended.
    /// A line with no responses begins at once.
    /// If the game would not say one of a line's responses, for a reason <see cref="SayOutcome"/> lists, the exchange ends, after the line's end callbacks if the line began.
    /// The game raises the story event ADIA for two actors near each other, naming them "Actor 1" and "Actor 2," and <see cref="IStoryEvents.OnStoryEvent"/> passes it on.
    /// </remarks>
    /// <returns>
    /// A task that completes when the exchange ends. It is canceled when a save starts loading or a new game begins.
    /// It faults with <see cref="ReferenceFreedException"/> if the game frees a line's speaker before the line's end callbacks run,
    /// and with <see cref="InvalidOperationException"/> if the game does not say a response within 2 seconds of unpaused time for a reason <see cref="SayOutcome"/> does not list.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="speaker"/> and <paramref name="listener"/> are the same actor.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="speaker"/> or <paramref name="listener"/> is in an exchange already.</exception>
    Task SayExchangeAsync(Actor speaker, Actor listener);

    /// <summary>Forgets every topic of the branch the player has chosen, with every speaker, and every line of the branch said.</summary>
    /// <remarks>
    /// A topic whose <see cref="DialogueTopic.IsSaidOnce"/> is true is shown again once no conversation with the speaker is open,
    /// and a line whose <see cref="DialogueLine.IsSaidOnce"/> is true can be said again.
    /// </remarks>
    void ForgetSaidTopics();

    /// <summary>The topics of the branch the player chose in the open conversation, or in the last one once it has ended, in the order chosen.</summary>
    /// <remarks>It is emptied as a conversation with the speaker opens, and as a save starts loading or a new game begins.</remarks>
    IReadOnlyList<DialogueTopic> ChosenTopics { get; }

    /// <summary>Raised on the game's thread once a conversation in which the branch showed a topic ends.</summary>
    IGameEvent<ConversationEndEventArgs> OnConversationEnd { get; }
}
