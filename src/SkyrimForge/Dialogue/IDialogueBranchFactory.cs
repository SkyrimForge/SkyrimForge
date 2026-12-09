using SkyrimForge.Game;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;

namespace SkyrimForge.Dialogue;

/// <summary>Creates dialogue branches at runtime, without an .esp file, from <see cref="DialogueTopic"/> trees.</summary>
/// <remarks>
/// Topics of multiple branches shown for one speaker appear in an unspecified order. To list topics in a fixed order, pass them to one branch as its starting topics.
/// A branch lists goodbye topics after every other topic.
/// An exception thrown by a function given to a branch reaches the caller of IDialogueBranch.Show when that call runs the function,
/// and faults the task of <see cref="IDialogueBranch.SayExchangeAsync"/> when an exchange runs the function.
/// Elsewhere it is logged and ends the handler that ran it, such as the branch's update on each frame or its tracking of the crosshair.
/// Call members on the game's thread.
/// </remarks>
public interface IDialogueBranchFactory
{
    /// <summary>Creates a hidden branch with one starting topic.</summary>
    /// <param name="key">
    /// The name under which the topics the player has chosen, the lines of those topics, and the lines said once are stored.
    /// Use a name unique among this plugin's branches and the same in every version of the plugin.
    /// </param>
    /// <param name="startingTopic">The topic the branch starts with.</param>
    /// <param name="greeting">
    /// The lines said in place of the speaker's greeting as a conversation opens while the branch is shown for the speaker,
    /// chosen as the remarks of <see cref="DialogueLine"/> describe. If none passes, the speaker says the greeting it would say without the branch.
    /// A game branch flagged Blocking that has a topic for the speaker opens the conversation with that topic instead,
    /// unless the branch hides the speaker's other topics as <see cref="DialogueTopic.HidesOtherTopics"/> describes.
    /// A game branch flagged Exclusive that an earlier conversation with the speaker entered can also open it.
    /// </param>
    /// <param name="goodbye">
    /// The lines said in place of the speaker's goodbye as the player leaves a conversation while the branch is shown for the speaker,
    /// unless a topic or line whose IsGoodbye is true ended it. If none passes, the speaker says the goodbye it would say without the branch.
    /// </param>
    /// <param name="greetingSaysAllBeforeRepeating">
    /// Whether a said line of a random group of the greeting's lines is excluded until every other line of the group has been said, by any speaker,
    /// as <see cref="DialogueTopic.SaysAllBeforeRepeating"/> describes. A line counts as said when the speaker begins it.
    /// </param>
    /// <param name="goodbyeSaysAllBeforeRepeating">The same for the goodbye's lines.</param>
    /// <param name="resumes">
    /// Whether a new conversation with the speaker of the last topic chosen shows the choices that followed it in place of the starting topic, with no greeting.
    /// Choosing a goodbye, starting a new game, and loading a save clear that topic.
    /// </param>
    /// <param name="questId">
    /// The ID of the quest that lists the topics, from an .esm, .esp, or .esl file.
    /// The game lists them only for a speaker who passes the quest's Dialogue Conditions, as the Creation Kit labels them.
    /// DialogueGeneric's, for example, require a voice type in DefaultNPCVoiceTypes.
    /// Null means a quest SkyrimForge creates, which has no Dialogue Conditions.
    /// If no quest has the ID once the game has loaded its data, the topics have no records, and the log states the reason.
    /// To show the branch for an alias of a runtime quest, pass the alias to <see cref="IDialogueBranch.Show(QuestReferenceAlias, Func{bool})"/>.
    /// </param>
    /// <param name="priority">
    /// When multiple branches shown for a speaker give a greeting, the speaker says the greeting of the branch with the highest priority,
    /// and among equal priorities, of the branch created last by any plugin. Goodbyes are chosen the same way.
    /// The empty greeting a branch gives a conversation that resumes is ranked by the same rule.
    /// </param>
    /// <exception cref="ArgumentException">
    /// This plugin created a branch with <paramref name="key"/> already, the branch shows more than 50 goodbye topics or 50 other topics at once,
    /// or a line of <paramref name="goodbye"/> has <see cref="DialogueLine.IsGoodbye"/> true or choices.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">
    /// A fixed response's voice file in the plugin's subdirectory of <see cref="TopicResponse.VoiceDirectory"/> does not exist,
    /// or, once the game's data has loaded, the game finds no voice file for a fixed response from <see cref="TopicResponse.FromVoicePath"/>.
    /// </exception>
    /// <remarks>
    /// Callable from a plugin's start, before the game has loaded its data. SkyrimForge never frees a branch's records, so create each branch once.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="startingTopic"/> is <c>null</c>.</exception>
    IDialogueBranch Create(string key, DialogueTopic startingTopic, IEnumerable<DialogueLine>? greeting = null, IEnumerable<DialogueLine>? goodbye = null,
        bool greetingSaysAllBeforeRepeating = false, bool goodbyeSaysAllBeforeRepeating = false, bool resumes = false, FormId<Quest>? questId = null, int priority = 0);

    /// <summary>Creates a hidden branch with starting topics, such as the player's possible replies to a greeting, or with none.</summary>
    /// <param name="key">
    /// The name under which the topics the player has chosen, the lines of those topics, and the lines said once are stored.
    /// Use a name unique among this plugin's branches and the same in every version of the plugin.
    /// </param>
    /// <param name="startingTopics">
    /// The topics the branch starts with, in the order the menu shows them.
    /// Once the player chooses one, the menu shows that topic's choices that pass in their place. <see cref="DialogueTopic"/> describes when it shows the starting topics again.
    /// With none, the branch shows no topic other than the <see cref="DialogueLine.Choices"/> of a greeting's line,
    /// and a conversation opens only if the player has a topic for the speaker. Otherwise the speaker says the game's greeting.
    /// </param>
    /// <param name="greeting">
    /// The lines said in place of the speaker's greeting as a conversation opens while the branch is shown for the speaker,
    /// chosen as the remarks of <see cref="DialogueLine"/> describe. If none passes, the speaker says the greeting it would say without the branch.
    /// A game branch flagged Blocking that has a topic for the speaker opens the conversation with that topic instead,
    /// unless the branch hides the speaker's other topics as <see cref="DialogueTopic.HidesOtherTopics"/> describes.
    /// A game branch flagged Exclusive that an earlier conversation with the speaker entered can also open it.
    /// </param>
    /// <param name="goodbye">
    /// The lines said in place of the speaker's goodbye as the player leaves a conversation while the branch is shown for the speaker,
    /// unless a topic or line whose IsGoodbye is true ended it. If none passes, the speaker says the goodbye it would say without the branch.
    /// </param>
    /// <param name="greetingSaysAllBeforeRepeating">
    /// Whether a said line of a random group of the greeting's lines is excluded until every other line of the group has been said, by any speaker,
    /// as <see cref="DialogueTopic.SaysAllBeforeRepeating"/> describes. A line counts as said when the speaker begins it.
    /// </param>
    /// <param name="goodbyeSaysAllBeforeRepeating">The same for the goodbye's lines.</param>
    /// <param name="resumes">
    /// Whether a new conversation with the speaker of the last topic chosen shows the choices that followed it in place of the starting topics, with no greeting.
    /// Choosing a goodbye, starting a new game, and loading a save clear that topic.
    /// </param>
    /// <param name="questId">
    /// The ID of the quest that lists the topics, from an .esm, .esp, or .esl file.
    /// The game lists them only for a speaker who passes the quest's Dialogue Conditions, as the Creation Kit labels them.
    /// DialogueGeneric's, for example, require a voice type in DefaultNPCVoiceTypes.
    /// Null means a quest SkyrimForge creates, which has no Dialogue Conditions.
    /// If no quest has the ID once the game has loaded its data, the topics have no records, and the log states the reason.
    /// To show the branch for an alias of a runtime quest, pass the alias to <see cref="IDialogueBranch.Show(QuestReferenceAlias, Func{bool})"/>.
    /// </param>
    /// <param name="priority">
    /// When multiple branches shown for a speaker give a greeting, the speaker says the greeting of the branch with the highest priority,
    /// and among equal priorities, of the branch created last by any plugin. Goodbyes are chosen the same way.
    /// The empty greeting a branch gives a conversation that resumes is ranked by the same rule.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="startingTopics"/>, <paramref name="greeting"/>, and <paramref name="goodbye"/> are all null or empty,
    /// this plugin created a branch with <paramref name="key"/> already, the branch shows more than 50 goodbye topics or 50 other topics at once,
    /// or a line of <paramref name="goodbye"/> has <see cref="DialogueLine.IsGoodbye"/> true or choices.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">
    /// A fixed response's voice file in the plugin's subdirectory of <see cref="TopicResponse.VoiceDirectory"/> does not exist,
    /// or, once the game's data has loaded, the game finds no voice file for a fixed response from <see cref="TopicResponse.FromVoicePath"/>.
    /// </exception>
    /// <remarks>
    /// Callable from a plugin's start, before the game has loaded its data. SkyrimForge never frees a branch's records, so create each branch once.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="startingTopics"/> is <c>null</c>.</exception>
    IDialogueBranch Create(string key, IEnumerable<DialogueTopic> startingTopics, IEnumerable<DialogueLine>? greeting = null, IEnumerable<DialogueLine>? goodbye = null,
        bool greetingSaysAllBeforeRepeating = false, bool goodbyeSaysAllBeforeRepeating = false, bool resumes = false, FormId<Quest>? questId = null, int priority = 0);

    /// <summary>Returns the other actor of the exchange <paramref name="speaker"/> is in, or null if it is in none.</summary>
    /// <remarks>An exchange lasts from the call to <see cref="IDialogueBranch.SayExchangeAsync"/> until it ends, whichever plugin's branch says it.</remarks>
    Actor? GetExchangeListener(Actor speaker);
}
