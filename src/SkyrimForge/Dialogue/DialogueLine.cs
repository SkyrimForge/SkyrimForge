using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>
/// A line of a <see cref="DialogueTopic"/>, of a dialogue branch's greeting or goodbye, or of the lines added with <see cref="IDialogueLineReplacer.Add"/>,
/// as a topic info is in the Creation Kit.
/// </summary>
/// <remarks>
/// Of a list of lines, the speaker says the first whose <see cref="Condition"/> passes.
/// If its <see cref="IsRandom"/> is true, it and the passing lines after it whose <see cref="IsRandom"/> is true form a random group,
/// and the speaker says a line of the group chosen at random.
/// The group ends before the first passing line whose <see cref="IsRandom"/> is false, or with the first passing line whose <see cref="IsRandomEnd"/> is also true.
/// A dialogue branch retains the line chosen while it is in the group, and makes a new choice once it is said.
/// Of added lines, a new choice is made each time the game chooses a line of their subtype.
/// <see cref="DialogueTopic.SaysAllBeforeRepeating"/> excludes a said line of the group until the group's other lines are said,
/// as do the matching parameters of <see cref="IDialogueBranchFactory"/>'s Create methods and of <see cref="IDialogueLineReplacer.Add"/>.
/// </remarks>
public sealed class DialogueLine
{
    private readonly Func<Actor, IEnumerable<TopicResponse>>? computeResponses;

    private readonly ChoiceCollection choices = [];

    /// <summary>Creates a line whose responses are fixed. A string converts to an unvoiced response, and with no responses the speaker says nothing.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueLine(params IEnumerable<TopicResponse> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        FixedResponses = [.. responses];
    }

    /// <summary>
    /// Creates a line whose responses are computed each time the branch chooses the line: for a greeting, on each frame with no conversation open,
    /// for a goodbye, on each frame, for a topic's line, each time the branch shows the topic, and in an exchange, before the speaker says the line.
    /// The responses of an added line are computed each time the game chooses the line, on the worker thread it chooses the line on.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueLine(Func<Actor, IEnumerable<TopicResponse>> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        computeResponses = responses;
        FixedResponses = [];
    }

    /// <summary>Returns whether the speaker can say the line. A null value always passes.</summary>
    /// <remarks>
    /// It is called each time the branch chooses a line, which can be on each frame.
    /// The condition of an added line is called on the game's worker threads, each time the game chooses a line of the subtype.
    /// </remarks>
    public Func<Actor, bool>? Condition { get; init; }

    /// <summary>
    /// Whether the conversation ends after the line's responses, with no goodbye line from the game, as after a topic whose <see cref="DialogueTopic.IsGoodbye"/> is true.
    /// A goodbye's line and an added line cannot have it.
    /// </summary>
    /// <remarks>The menu lists a topic with such a line among the topics whose <see cref="DialogueTopic.IsGoodbye"/> is false.</remarks>
    public bool IsGoodbye { get; init; }

    /// <summary>Whether the line is said only once, by any speaker, in this save and every later one.</summary>
    /// <remarks>
    /// A topic's line counts as said when the player chooses the topic, and a greeting's or goodbye's line, a line of an exchange, or an added line, when the speaker begins it.
    /// The saved state records the line's position in its list, and for a topic's line the topic's text, so a line moved to another position is said again.
    /// </remarks>
    public bool IsSaidOnce { get; init; }

    /// <summary>Whether the line belongs to a random group, as the remarks of <see cref="DialogueLine"/> describe.</summary>
    public bool IsRandom { get; init; }

    /// <summary>Whether the random group ends with this line when it passes, like a topic info's Random End flag. It has no effect unless <see cref="IsRandom"/> is true.</summary>
    public bool IsRandomEnd { get; init; }

    /// <summary>Runs on the game's thread after the speaker begins the line.</summary>
    /// <remarks>
    /// For a topic's line in a conversation, it runs when the player chooses the topic, after the topic's <see cref="DialogueTopic.BeginCallback"/> returns its task.
    /// The conditions of the topics the menu shows next are evaluated when it returns its task. A resumed conversation has no greeting, so it does not run.
    /// </remarks>
    public Func<DialogueLineContext, Task>? BeginCallback { get; init; }

    /// <summary>
    /// Runs once <see cref="BeginCallback"/> has completed and the responses have ended or the conversation has closed, on the thread that completed the later.
    /// </summary>
    /// <remarks>
    /// For a topic's line, it runs after the topic's <see cref="DialogueTopic.EndCallback"/> has returned its task.
    /// For a goodbye's line, the conversation has closed already, so it runs once the responses have ended. For an added line, it runs on the game's thread.
    /// A greeting's or goodbye's line, or an added line, that has not ended when a new game starts or a save loads does not run it.
    /// </remarks>
    public Func<DialogueLineContext, Task>? EndCallback { get; init; }

    /// <summary>The topics shown once the speaker says the line, in menu order, as the remarks of <see cref="IDialogueBranchFactory"/> describe.</summary>
    /// <remarks>
    /// For a topic's line, they are shown before the topic's own <see cref="DialogueTopic.Choices"/>.
    /// For a greeting's line, they are shown in place of the branch's starting topics while the line is the greeting the speaker says,
    /// and the speaker's other topics are hidden while they are shown. A goodbye's line and an added line cannot have choices.
    /// Add choices before <see cref="IDialogueBranchFactory"/> creates a branch that reaches the line. A change after it throws <see cref="InvalidOperationException"/>.
    /// </remarks>
    public IList<DialogueTopic> Choices => choices;

    internal IReadOnlyList<TopicResponse> FixedResponses { get; }

    internal void MakeChoicesReadOnly() => choices.IsReadOnly = true;

    internal IReadOnlyList<TopicResponse> GetResponses(Actor speaker) => computeResponses != null ? [.. computeResponses(speaker)] : FixedResponses;
}
