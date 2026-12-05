using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>A line of a <see cref="DialogueTopic"/> or of a dialogue branch's greeting or goodbye, like a topic info in the Creation Kit.</summary>
/// <remarks>
/// Of a list of lines, the speaker says the first whose <see cref="Condition"/> passes. If its <see cref="IsRandom"/> is true, the speaker says a random line of its group:
/// it and the passing random lines after it, ending before the first passing line that is not random or with the first whose <see cref="IsRandomEnd"/> is true.
/// The choice is kept until it is said. <see cref="DialogueTopic.SaysAllBeforeRepeating"/> and the matching parameters of <see cref="IDialogueBranchFactory"/>'s Create methods
/// exclude a said line of the group until the group's other lines are said.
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

    /// <summary>Creates a line whose responses are computed each time the branch chooses the line.</summary>
    /// <remarks>
    /// A greeting's line is chosen on each frame with no conversation open, a goodbye's on each frame, a topic's each time the branch shows the topic,
    /// and an exchange's before the speaker says it.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueLine(Func<Actor, IEnumerable<TopicResponse>> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        computeResponses = responses;
        FixedResponses = [];
    }

    /// <summary>Returns whether the speaker can say the line. A null value always passes.</summary>
    /// <remarks>It is called each time the branch chooses a line, which can be on each frame.</remarks>
    public Func<Actor, bool>? Condition { get; init; }

    /// <summary>Whether the conversation ends after the line's responses, with no goodbye line from the game.</summary>
    /// <remarks>
    /// A goodbye's line cannot have it. The menu lists a topic with such a line among the topics whose <see cref="DialogueTopic.IsGoodbye"/> is false.
    /// </remarks>
    public bool IsGoodbye { get; init; }

    /// <summary>Whether the line is said only once, by any speaker, in this save and every later one.</summary>
    /// <remarks>
    /// A topic's line counts as said when the player chooses the topic, and a greeting's, a goodbye's, or an exchange's line when the speaker begins it.
    /// The saved state identifies the line by its position, and a topic's line also by the topic's text, so a moved line is said again.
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
    /// For a topic's line, it runs after the topic's <see cref="DialogueTopic.EndCallback"/> returns its task. For a goodbye's line, it runs once the responses end.
    /// A greeting's or goodbye's line still running when a new game starts or a save loads does not run it.
    /// </remarks>
    public Func<DialogueLineContext, Task>? EndCallback { get; init; }

    /// <summary>The topics shown once the speaker says the line, in menu order, as the remarks of <see cref="IDialogueBranchFactory"/> describe.</summary>
    /// <remarks>
    /// For a topic's line, they precede the topic's own <see cref="DialogueTopic.Choices"/>. For a greeting's line, they replace the branch's starting topics
    /// while the line is the speaker's greeting, and hide the speaker's other topics. A goodbye's line cannot have choices.
    /// A change after <see cref="IDialogueBranchFactory"/> creates a branch that reaches the line throws <see cref="InvalidOperationException"/>.
    /// </remarks>
    public IList<DialogueTopic> Choices => choices;

    internal IReadOnlyList<TopicResponse> FixedResponses { get; }

    internal void MakeChoicesReadOnly() => choices.IsReadOnly = true;

    internal IReadOnlyList<TopicResponse> GetResponses(Actor speaker) => computeResponses != null ? [.. computeResponses(speaker)] : FixedResponses;
}
