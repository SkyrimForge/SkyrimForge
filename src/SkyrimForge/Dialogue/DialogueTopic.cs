using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>A player dialogue topic in a dialogue branch that <see cref="IDialogueBranchFactory"/> creates.</summary>
/// <remarks>
/// After a topic with no choices that pass, unless it or its line is a goodbye, the menu shows the branch's starting topics that pass.
/// If none passes, the branch shows no topic until the conversation ends or the branch is hidden and shown again.
/// </remarks>
public sealed class DialogueTopic
{
    private readonly Func<Actor, string>? computeText;

    private readonly ChoiceCollection choices = [];

    /// <summary>Creates a topic whose responses are fixed. A string converts to an unvoiced response.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueTopic(string text, params IEnumerable<TopicResponse> responses) : this(Require(text), null, [new DialogueLine(responses)], false) { }

    /// <summary>Creates a topic whose responses are computed each time the branch shows it.</summary>
    /// <remarks>For a choice, <paramref name="responses"/> runs after the <see cref="BeginCallback"/> of the topic before it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueTopic(string text, Func<Actor, IEnumerable<TopicResponse>> responses) : this(Require(text), null, [new DialogueLine(responses)], false) { }

    /// <summary>Creates a topic whose text is computed each time the branch shows it, and whose responses are fixed. A string converts to an unvoiced response.</summary>
    /// <remarks>
    /// For a choice, <paramref name="text"/> runs after the <see cref="BeginCallback"/> of the topic before it. It also runs on each frame <see cref="Condition"/> is called.
    /// The game never frees the record created for each distinct text, so return few distinct texts.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueTopic(Func<Actor, string> text, params IEnumerable<TopicResponse> responses) : this(null, Require(text), [new DialogueLine(responses)], false) { }

    /// <summary>Creates a topic whose text and responses are computed each time the branch shows it.</summary>
    /// <remarks>
    /// For a choice, both run after the <see cref="BeginCallback"/> of the topic before it. <paramref name="text"/> also runs on each frame <see cref="Condition"/> is called.
    /// The game never frees the record created for each distinct text, so return few distinct texts.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="responses"/> is <c>null</c>.</exception>
    public DialogueTopic(Func<Actor, string> text, Func<Actor, IEnumerable<TopicResponse>> responses) : this(null, Require(text), [new DialogueLine(responses)], false) { }

    /// <summary>Creates a topic whose responses are those of the line chosen from <paramref name="lines"/>, as the remarks of <see cref="DialogueLine"/> describe.</summary>
    /// <remarks>
    /// The menu shows the topic only while one of <paramref name="lines"/> passes, and dims it while the chosen line has been said by any speaker,
    /// rather than once the player chooses it with the speaker.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="lines"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="lines"/> is empty.</exception>
    public DialogueTopic(string text, IEnumerable<DialogueLine> lines) : this(Require(text), null, RequireLines(lines), true) { }

    /// <summary>
    /// Creates a topic whose text is computed each time the branch shows it,
    /// and whose responses are those of the line chosen from <paramref name="lines"/>, as the remarks of <see cref="DialogueLine"/> describe.
    /// </summary>
    /// <remarks>
    /// The menu shows the topic only while one of <paramref name="lines"/> passes, and dims it while the chosen line has been said by any speaker,
    /// rather than once the player chooses it with the speaker.
    /// For a choice, <paramref name="text"/> runs after the <see cref="BeginCallback"/> of the topic before it. It also runs on each frame <see cref="Condition"/> is called.
    /// The game never frees the record created for each distinct text, so return few distinct texts.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="lines"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="lines"/> is empty.</exception>
    public DialogueTopic(Func<Actor, string> text, IEnumerable<DialogueLine> lines) : this(null, Require(text), RequireLines(lines), true) { }

    private DialogueTopic(string? text, Func<Actor, string>? computeText, DialogueLine[] lines, bool isCreatedWithLines)
    {
        Text = text;
        this.computeText = computeText;
        Lines = lines;
        IsCreatedWithLines = isCreatedWithLines;
    }

    /// <summary>The text the dialogue menu shows. The value is null for a computed text.</summary>
    public string? Text { get; }

    /// <summary>Whether the conversation ends after the speaker's responses, with no goodbye line from the game, whichever of the topic's lines is chosen.</summary>
    public bool IsGoodbye { get; init; }

    /// <summary>Whether the topic is shown only until the player chooses it with the speaker, in this save and every later one.</summary>
    /// <remarks>The saved state records the speaker and the text, so a topic whose text changes is shown again, as is the same topic with another speaker.</remarks>
    public bool IsSaidOnce { get; init; }

    /// <summary>
    /// Whether a said line of the topic's random group is excluded from the choice until the group's other lines are said by any speaker, like Do All Before Repeating.
    /// </summary>
    /// <remarks>
    /// A topic created with responses ignores it. A line counts as said when the player chooses the topic.
    /// Said lines are stored in memory and cleared when a new game starts or a save loads.
    /// </remarks>
    public bool SaysAllBeforeRepeating { get; init; }

    /// <summary>Whether the speaker's other topics are hidden while the branch shows this topic among its starting topics for that speaker.</summary>
    /// <remarks>
    /// While the branch shows a chosen topic's <see cref="Choices"/>, the speaker's other topics are hidden whatever this value is.
    /// If multiple branches hide the other topics of one speaker, the topics of those branches all remain.
    /// </remarks>
    public bool HidesOtherTopics { get; init; }

    /// <summary>Returns whether the menu shows the topic for the speaker. A null value always shows the topic.</summary>
    /// <remarks>
    /// It is called on each frame for a topic the branch shows with no conversation open.
    /// In a conversation, after a chosen topic whose <see cref="IsGoodbye"/> is false returns its <see cref="BeginCallback"/> task,
    /// it is called for the chosen topic's choices and, if none passes, for the branch's starting topics.
    /// </remarks>
    public Func<Actor, bool>? Condition { get; init; }

    /// <summary>Runs on the game's thread when the player chooses the topic, as the speaker's responses start.</summary>
    /// <remarks>
    /// The conditions of the topics the menu shows next are evaluated when it returns its task, so only state changed before its first await affects them.
    /// In an exchange, it runs as the speaker begins the topic's line, as <see cref="IDialogueBranch.SayExchangeAsync"/> describes.
    /// </remarks>
    public Func<DialogueTopicContext, Task>? BeginCallback { get; init; }

    /// <summary>
    /// Runs once <see cref="BeginCallback"/> has completed and the speaker's responses have ended or the conversation has closed,
    /// on the thread that completed the later of the two.
    /// </summary>
    public Func<DialogueTopicContext, Task>? EndCallback { get; init; }

    /// <summary>The topics shown once the player chooses this one, in menu order, as the remarks of <see cref="IDialogueBranchFactory"/> describe.</summary>
    /// <remarks>
    /// For a topic created with lines, they follow the chosen line's <see cref="DialogueLine.Choices"/>. While they are shown, the speaker's other topics are hidden.
    /// A choice may be a topic shown earlier, which returns the conversation to that topic, and a topic may be a choice of multiple topics.
    /// A change after <see cref="IDialogueBranchFactory"/> creates a branch that reaches the topic throws <see cref="InvalidOperationException"/>.
    /// </remarks>
    public IList<DialogueTopic> Choices => choices;

    internal IReadOnlyList<DialogueLine> Lines { get; }

    // Whether the topic's dimmed state is keyed by its chosen line, rather than by the speaker and the topic's text.
    internal bool IsCreatedWithLines { get; }

    internal void MakeChoicesReadOnly() => choices.IsReadOnly = true;

    internal string GetText(Actor speaker) => computeText != null ? computeText(speaker) : Text!;

    private static T Require<T>(T value, [CallerArgumentExpression(nameof(value))] string? name = null) where T : class => value ?? throw new ArgumentNullException(name);

    private static DialogueLine[] RequireLines(IEnumerable<DialogueLine> lines, [CallerArgumentExpression(nameof(lines))] string? name = null)
    {
        DialogueLine[] array = [.. Require(lines, name)];
        return array.Length > 0 ? array : throw new ArgumentException("A topic created with lines needs at least one line.", name);
    }
}
