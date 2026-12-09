using SkyrimForge.Events;
using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Replaces or silences, by the subtype of a line's topic, the lines the game chooses on its own for an actor, or for every actor of a base, race, faction, or voice type:
/// the greeting said as a conversation with the player opens, and the lines said outside a conversation, such as in combat, on detecting an enemy, to the player passing by,
/// as idle chatter, or on noticing a corpse. Also adds lines of a subtype that the game can choose for any actor.
/// </summary>
/// <remarks>
/// A replacement is said only when the game, by its own timing, chance, and line conditions, chooses a line of the subtype for the actor.
/// Greetings are <see cref="DIALOGUE_DATA.Subtype.kHello"/>, idle chatter is <see cref="DIALOGUE_DATA.Subtype.kIdle"/>,
/// and the lines said on noticing a corpse are <see cref="DIALOGUE_DATA.Subtype.kNoticeCorpse"/>.
/// The greeting and goodbye of a dialogue branch shown for the actor are said in place of a replaced greeting or goodbye.
/// A replacement for the actor is said in place of one for a form. Of the replacements for forms that apply to the actor, the one made first is said.
/// A later call for the same form and subtype does not change that order.
/// An actor for whom a playing <see cref="Quests.QuestScene"/> sets <see cref="Quests.SceneActorSettings.SilencesRemarks"/> says no kIdle or kNoticeCorpse line, replaced or not.
/// A replacement for an actor ends when a save starts loading or a new game begins. A replacement for a form applies across loads and new games until it is restored.
/// Call members other than <see cref="GetTarget"/> on the game's thread.
/// </remarks>
public interface IDialogueLineReplacer
{
    /// <summary>
    /// Replaces the responses of the lines of <paramref name="subtype"/> the game chooses for <paramref name="actor"/>, until this plugin restores them.
    /// A later call for the actor and subtype, by any plugin, takes the place of this one.
    /// </summary>
    /// <param name="actor">The actor whose lines are replaced.</param>
    /// <param name="subtype">The subtype of the lines' topic, such as <see cref="DIALOGUE_DATA.Subtype.kAttack"/>.</param>
    /// <param name="responses">The responses said in place of each line's. None makes the actor say nothing.</param>
    /// <param name="beginCallback">
    /// Runs on the game's thread after an actor begins a line said with <paramref name="responses"/>, or silenced if there are none. An exception it throws is logged.
    /// A line built before a later call or a restore is still said with <paramref name="responses"/> and runs it. A line the game builds and never says does not run it.
    /// </param>
    /// <exception cref="System.ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    /// <exception cref="System.IO.FileNotFoundException">A response's voice file does not exist.</exception>
    /// <exception cref="System.InvalidOperationException">
    /// A response from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>
    /// names a topic info or a response number that does not exist.
    /// </exception>
    void Replace<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null)
        where TActor : IActor;

    /// <summary>
    /// Replaces the responses of the lines of <paramref name="subtype"/> the game chooses for every actor of <paramref name="actorBase"/>, until this plugin restores them.
    /// An actor is of the base when the game's GetIsID condition on the base is true for it. A later call for the base and subtype, by any plugin, takes the place of this one.
    /// </summary>
    /// <param name="actorBase">The base whose actors' lines are replaced.</param>
    /// <param name="subtype"><inheritdoc cref="Replace{TActor}" path="/param[@name='subtype']/node()"/></param>
    /// <param name="responses"><inheritdoc cref="Replace{TActor}" path="/param[@name='responses']/node()"/></param>
    /// <param name="beginCallback"><inheritdoc cref="Replace{TActor}" path="/param[@name='beginCallback']/node()"/></param>
    /// <exception cref="System.ArgumentNullException"><paramref name="responses"/> is <c>null</c>.</exception>
    /// <exception cref="System.InvalidOperationException">
    /// A response is from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>,
    /// whose voice file depends on the speaker.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">A response's voice file does not exist.</exception>
    void Replace(ActorBase actorBase, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null);

    /// <summary>
    /// Replaces the responses of the lines of <paramref name="subtype"/> the game chooses for every actor of <paramref name="race"/>, until this plugin restores them.
    /// An actor is of the race when the game's GetIsRace condition on the race is true for it. A later call for the race and subtype, by any plugin, takes the place of this one.
    /// </summary>
    /// <param name="race">The race whose actors' lines are replaced.</param>
    /// <param name="subtype"><inheritdoc cref="Replace{TActor}" path="/param[@name='subtype']/node()"/></param>
    /// <param name="responses"><inheritdoc cref="Replace{TActor}" path="/param[@name='responses']/node()"/></param>
    /// <param name="beginCallback"><inheritdoc cref="Replace{TActor}" path="/param[@name='beginCallback']/node()"/></param>
    /// <inheritdoc cref="Replace(ActorBase, DIALOGUE_DATA.Subtype, IEnumerable{TopicResponse}, Func{ReplacedLineContext, Task})" path="/exception"/>
    void Replace(Race race, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null);

    /// <summary>
    /// Replaces the responses of the lines of <paramref name="subtype"/> the game chooses for every member of <paramref name="faction"/>, until this plugin restores them.
    /// An actor is a member when the game's GetInFaction condition on the faction is true for it.
    /// A later call for the faction and subtype, by any plugin, takes the place of this one.
    /// </summary>
    /// <param name="faction">The faction whose members' lines are replaced.</param>
    /// <param name="subtype"><inheritdoc cref="Replace{TActor}" path="/param[@name='subtype']/node()"/></param>
    /// <param name="responses"><inheritdoc cref="Replace{TActor}" path="/param[@name='responses']/node()"/></param>
    /// <param name="beginCallback"><inheritdoc cref="Replace{TActor}" path="/param[@name='beginCallback']/node()"/></param>
    /// <inheritdoc cref="Replace(ActorBase, DIALOGUE_DATA.Subtype, IEnumerable{TopicResponse}, Func{ReplacedLineContext, Task})" path="/exception"/>
    void Replace(Faction faction, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null);

    /// <summary>
    /// Replaces the responses of the lines of <paramref name="subtype"/> the game chooses for every actor of <paramref name="voiceType"/>, until this plugin restores them.
    /// An actor is of the voice type when the game's GetIsVoiceType condition on the voice type is true for it.
    /// A later call for the voice type and subtype, by any plugin, takes the place of this one.
    /// </summary>
    /// <param name="voiceType">The voice type whose actors' lines are replaced.</param>
    /// <param name="subtype"><inheritdoc cref="Replace{TActor}" path="/param[@name='subtype']/node()"/></param>
    /// <param name="responses"><inheritdoc cref="Replace{TActor}" path="/param[@name='responses']/node()"/></param>
    /// <param name="beginCallback"><inheritdoc cref="Replace{TActor}" path="/param[@name='beginCallback']/node()"/></param>
    /// <inheritdoc cref="Replace(ActorBase, DIALOGUE_DATA.Subtype, IEnumerable{TopicResponse}, Func{ReplacedLineContext, Task})" path="/exception"/>
    void Replace(VoiceType voiceType, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null);

    /// <summary>
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="actor"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype) where TActor : IActor;

    /// <summary>
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="actorBase"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore(ActorBase actorBase, DIALOGUE_DATA.Subtype subtype);

    /// <summary>
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="race"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore(Race race, DIALOGUE_DATA.Subtype subtype);

    /// <summary>
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="faction"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore(Faction faction, DIALOGUE_DATA.Subtype subtype);

    /// <summary>
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="voiceType"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore(VoiceType voiceType, DIALOGUE_DATA.Subtype subtype);

    /// <summary>
    /// Adds <paramref name="lines"/> to those the game chooses from as it chooses a line of <paramref name="subtype"/> for any actor, until the returned subscription ends.
    /// </summary>
    /// <param name="key">
    /// The name under which the lines said once are stored. Use a name unique among those this plugin passes to Add, even for lines since removed,
    /// and the same in every version of the plugin.
    /// </param>
    /// <param name="subtype">
    /// The subtype of the lines' topic, from <see cref="DIALOGUE_DATA.Subtype.kShow"/> to <see cref="DIALOGUE_DATA.Subtype.kLeaveWaterBreath"/>:
    /// a subtype of favor, combat, detection, service, or miscellaneous dialogue.
    /// </param>
    /// <param name="lines">The lines. The speaker says the line chosen from them, as the remarks of <see cref="DialogueLine"/> describe.</param>
    /// <param name="saysAllBeforeRepeating">
    /// Whether a said line of a random group is excluded from the choice until every other line of the group has been said, by any speaker,
    /// as <see cref="DialogueTopic.SaysAllBeforeRepeating"/> describes for a topic's lines. A line counts as said when the speaker begins it.
    /// </param>
    /// <returns>The subscription, whose end removes the lines.</returns>
    /// <remarks>
    /// The game still decides when an actor says a line of the subtype, by its own timing and chance.
    /// It then checks these lines before the lines of every quest whose priority is below the highest, 255, which the Priority of <see cref="QUEST_DATA"/> reads as -1.
    /// A passing line is said in place of the game's own, and a line with no responses makes the actor say nothing.
    /// Lines added earlier, by any plugin, are checked before lines added later. If no added line passes, the game chooses among its own lines.
    /// No added line is chosen for an actor while a replacement of the subtype applies to it, while a dialogue branch gives it a goodbye, for kGoodBye,
    /// or while a playing scene silences its remarks, for kIdle and kNoticeCorpse. A dialogue branch's greeting is said in place of an added kHello line in a conversation.
    /// The game evaluates the lines' conditions, and computes the responses of a line created with a function, on its worker threads, concurrently for multiple actors.
    /// A condition or such a function must not change the game or call a member documented as called on the game's thread.
    /// An exception either throws is logged, and the lines added with the key are removed,
    /// as they are if such a function returns a response from either FromInfo method or one whose voice file does not exist.
    /// A line counts as said when its speaker begins it, so two actors for whom the game chooses lines concurrently can both be given a line said once,
    /// or the same line of a random group.
    /// The lines apply across loads and new games. Callable from a plugin's start, before the game has loaded its data.
    /// For lines added before <see cref="IGameEvents.OnDataLoaded"/> is raised, the voice files of fixed responses from <see cref="TopicResponse.FromVoicePath"/>
    /// are searched for as it is raised, and a missing file is logged as a failure of the plugin, as <see cref="TopicResponse.FromVoicePath"/> describes.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="lines"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="subtype"/> is outside the subtypes lines can be added for.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="lines"/> is empty, a line's <see cref="DialogueLine.IsGoodbye"/> is true, it has choices,
    /// or one of its fixed responses is from <see cref="TopicResponse.FromInfo(FormId{TopicInfo})"/> or <see cref="TopicResponse.FromInfo(FormId{TopicInfo}, int)"/>,
    /// or this plugin has already added lines with <paramref name="key"/>.
    /// </exception>
    /// <exception cref="System.IO.FileNotFoundException">
    /// A fixed response's voice file in the plugin's subdirectory of <see cref="TopicResponse.VoiceDirectory"/> does not exist,
    /// or, once <see cref="IGameEvents.OnDataLoaded"/> has been raised, the game finds no voice file for a fixed response from <see cref="TopicResponse.FromVoicePath"/>.
    /// </exception>
    ISubscription Add(string key, DIALOGUE_DATA.Subtype subtype, IEnumerable<DialogueLine> lines, bool saysAllBeforeRepeating = false);

    /// <summary>
    /// Returns the target of the line the game is choosing for <paramref name="speaker"/>, such as its combat target, the actor it greets, or, for kAllyKilled, the ally killed,
    /// while the game evaluates a condition of a line added with <see cref="Add"/>, or computes the line's responses, for the speaker.
    /// Returns null at other times, and for a line with no target, such as a kIdle line.
    /// </summary>
    /// <remarks>Call it from the condition or the function that computes the responses, on the worker thread the game runs it on.</remarks>
    ObjectReference? GetTarget(Actor speaker);
}
