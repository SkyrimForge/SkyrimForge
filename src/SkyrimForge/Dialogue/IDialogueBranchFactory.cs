using SkyrimForge.Game;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>Creates dialogue branches at runtime, without an .esp file, from <see cref="DialogueTopic"/> trees.</summary>
/// <remarks>
/// Topics of multiple branches shown for one speaker appear in an unspecified order. To list topics in a fixed order, pass them to one branch as its starting topics.
/// A branch lists goodbye topics after every other topic.
/// An exception thrown by a function given to a branch reaches the caller of IDialogueBranch.Show when that call runs the function.
/// Elsewhere it is logged and ends the handler that ran it, such as the branch's update on each frame or its tracking of the crosshair.
/// Call members on the game's thread.
/// </remarks>
public interface IDialogueBranchFactory
{
    /// <summary>Creates a hidden branch with one starting topic.</summary>
    /// <param name="key">
    /// The name under which the topics the player has chosen are stored. Use a name unique among this plugin's branches and the same in every version of the plugin.
    /// </param>
    /// <param name="startingTopic">The topic the branch starts with.</param>
    /// <param name="greeting">
    /// Returns the responses that replace the speaker's greeting as a conversation opens while the branch shows its starting topic.
    /// An empty result makes the speaker say nothing. It is called on each frame with no conversation open.
    /// If the function is null or returns null, the branch gives no greeting, so the speaker says the greeting it would say without the branch.
    /// </param>
    /// <param name="goodbye">
    /// Returns the responses that replace the speaker's line as the player leaves a conversation without choosing a topic whose <see cref="DialogueTopic.IsGoodbye"/> is true.
    /// An empty result makes the speaker say nothing. It is called on each frame the branch shows a topic for the speaker.
    /// If the function is null or returns null, the branch gives no goodbye, so the speaker says the goodbye it would say without the branch.
    /// </param>
    /// <param name="resumes">
    /// Whether a new conversation with the speaker of the last topic chosen shows that topic's choices in place of the starting topic, with no greeting.
    /// Choosing a goodbye, starting a new game, and loading a save clear that topic.
    /// </param>
    /// <param name="questId">
    /// The ID of the quest that lists the topics, from an .esm, .esp, or .esl file.
    /// The game lists them only for a speaker for whom the quest's Dialogue Conditions, as the Creation Kit labels them, are true.
    /// DialogueGeneric's, for example, are false for a speaker whose voice type is not in DefaultNPCVoiceTypes.
    /// Null means a quest SkyrimForge creates, which has no Dialogue Conditions.
    /// If no quest has the ID once the game has loaded its data, the topics have no records, and the log states the reason.
    /// To show the branch for an alias of a runtime quest, pass the alias to <see cref="IDialogueBranch.Show(QuestReferenceAlias, Func{bool})"/>.
    /// </param>
    /// <param name="greetingCallback">
    /// Runs on the game's thread once <paramref name="greeting"/>'s responses replace the speaker's greeting in a conversation.
    /// A conversation that resumes, which has no greeting, does not run it.
    /// </param>
    /// <param name="priority">
    /// When multiple branches shown for a speaker give a greeting, the speaker says the greeting of the branch with the highest priority,
    /// and among equal priorities, of the branch created last by any plugin. Goodbyes are chosen the same way.
    /// The empty greeting a branch gives a conversation that resumes is ranked by the same rule.
    /// </param>
    /// <param name="greetingIsGoodbye">
    /// Whether the conversation ends once the speaker has said <paramref name="greeting"/>'s responses,
    /// as it does after a topic whose <see cref="DialogueTopic.IsGoodbye"/> is true, and the speaker says no goodbye.
    /// The empty greeting of a conversation that resumes does not end it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// This plugin created a branch with <paramref name="key"/> already, the branch shows more than 50 goodbye topics or 50 other topics at once,
    /// or <paramref name="greetingCallback"/> is given or <paramref name="greetingIsGoodbye"/> is true with no <paramref name="greeting"/>.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">
    /// A fixed response's voice file in the plugin's subdirectory of <see cref="TopicResponse.VoiceDirectory"/> does not exist.
    /// </exception>
    /// <remarks>
    /// Callable from a plugin's start, before the game has loaded its data. SkyrimForge never frees a branch's records, so create each branch once.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="startingTopic"/> is <c>null</c>.</exception>
    IDialogueBranch Create(string key, DialogueTopic startingTopic, Func<Actor, IEnumerable<TopicResponse>?>? greeting = null, Func<Actor, IEnumerable<TopicResponse>?>? goodbye = null, bool resumes = false, FormId<Quest>? questId = null,
        Func<DialogueGreetingContext, Task>? greetingCallback = null, int priority = 0, bool greetingIsGoodbye = false);

    /// <summary>Creates a hidden branch with starting topics, such as the player's possible replies to a greeting, or with none, which only greets or says goodbye.</summary>
    /// <param name="key">
    /// The name under which the topics the player has chosen are stored. Use a name unique among this plugin's branches and the same in every version of the plugin.
    /// </param>
    /// <param name="startingTopics">
    /// The topics the branch starts with, in the order the menu shows them.
    /// Once the player chooses one, the menu shows that topic's choices that pass in their place. <see cref="DialogueTopic"/> describes when it shows the starting topics again.
    /// With none, the branch shows no topic, and its greeting and goodbye apply while the branch is shown for the speaker.
    /// A conversation then opens only if the player has a topic for the speaker. Otherwise the speaker says the game's greeting.
    /// </param>
    /// <param name="greeting">
    /// Returns the responses that replace the speaker's greeting as a conversation opens while the branch shows its starting topics, or, with none, while the branch is shown.
    /// An empty result makes the speaker say nothing. It is called on each frame with no conversation open.
    /// If the function is null or returns null, the branch gives no greeting, so the speaker says the greeting it would say without the branch.
    /// </param>
    /// <param name="goodbye">
    /// Returns the responses that replace the speaker's line as the player leaves a conversation without choosing a topic whose <see cref="DialogueTopic.IsGoodbye"/> is true.
    /// An empty result makes the speaker say nothing. It is called on each frame the branch shows a topic for the speaker, or, with no starting topics, is shown for the speaker.
    /// If the function is null or returns null, the branch gives no goodbye, so the speaker says the goodbye it would say without the branch.
    /// </param>
    /// <param name="resumes">
    /// Whether a new conversation with the speaker of the last topic chosen shows that topic's choices in place of the starting topics, with no greeting.
    /// Choosing a goodbye, starting a new game, and loading a save clear that topic.
    /// </param>
    /// <param name="questId">
    /// The ID of the quest that lists the topics, from an .esm, .esp, or .esl file.
    /// The game lists them only for a speaker for whom the quest's Dialogue Conditions, as the Creation Kit labels them, are true.
    /// DialogueGeneric's, for example, are false for a speaker whose voice type is not in DefaultNPCVoiceTypes.
    /// Null means a quest SkyrimForge creates, which has no Dialogue Conditions.
    /// If no quest has the ID once the game has loaded its data, the topics have no records, and the log states the reason.
    /// To show the branch for an alias of a runtime quest, pass the alias to <see cref="IDialogueBranch.Show(QuestReferenceAlias, Func{bool})"/>.
    /// </param>
    /// <param name="greetingCallback">
    /// Runs on the game's thread once <paramref name="greeting"/>'s responses replace the speaker's greeting in a conversation.
    /// A conversation that resumes, which has no greeting, does not run it.
    /// </param>
    /// <param name="priority">
    /// When multiple branches shown for a speaker give a greeting, the speaker says the greeting of the branch with the highest priority,
    /// and among equal priorities, of the branch created last by any plugin. Goodbyes are chosen the same way.
    /// The empty greeting a branch gives a conversation that resumes is ranked by the same rule.
    /// </param>
    /// <param name="greetingIsGoodbye">
    /// Whether the conversation ends once the speaker has said <paramref name="greeting"/>'s responses,
    /// as it does after a topic whose <see cref="DialogueTopic.IsGoodbye"/> is true, and the speaker says no goodbye.
    /// The empty greeting of a conversation that resumes does not end it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="startingTopics"/> is empty and <paramref name="greeting"/> and <paramref name="goodbye"/> are null,
    /// this plugin created a branch with <paramref name="key"/> already, the branch shows more than 50 goodbye topics or 50 other topics at once,
    /// or <paramref name="greetingCallback"/> is given or <paramref name="greetingIsGoodbye"/> is true with no <paramref name="greeting"/>.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">
    /// A fixed response's voice file in the plugin's subdirectory of <see cref="TopicResponse.VoiceDirectory"/> does not exist.
    /// </exception>
    /// <remarks>
    /// Callable from a plugin's start, before the game has loaded its data. SkyrimForge never frees a branch's records, so create each branch once.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="startingTopics"/> is <c>null</c>.</exception>
    IDialogueBranch Create(string key, IEnumerable<DialogueTopic> startingTopics, Func<Actor, IEnumerable<TopicResponse>?>? greeting = null, Func<Actor, IEnumerable<TopicResponse>?>? goodbye = null, bool resumes = false, FormId<Quest>? questId = null,
        Func<DialogueGreetingContext, Task>? greetingCallback = null, int priority = 0, bool greetingIsGoodbye = false);
}
