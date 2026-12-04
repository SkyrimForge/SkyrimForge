using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Replaces or silences, by topic subtype, the lines the game chooses on its own for an actor, or for every actor of a base, race, faction, or voice type,
/// such as greetings, combat lines, and idle chatter.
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
/// Call members on the game's thread.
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
}
