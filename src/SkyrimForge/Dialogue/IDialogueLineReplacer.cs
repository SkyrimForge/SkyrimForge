using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Replaces or silences, by the subtype of a line's topic, the lines the game chooses on its own for an actor: the greeting said as a conversation with the player opens,
/// and the lines said outside a conversation, such as in combat, on detecting an enemy, to the player passing by, as idle chatter, or on noticing a corpse.
/// </summary>
/// <remarks>
/// A replacement is said only when the game, by its own timing, chance, and line conditions, chooses a line of the subtype for the actor.
/// Greetings are <see cref="DIALOGUE_DATA.Subtype.kHello"/>, idle chatter is <see cref="DIALOGUE_DATA.Subtype.kIdle"/>,
/// and the lines said on noticing a corpse are <see cref="DIALOGUE_DATA.Subtype.kNoticeCorpse"/>.
/// The greeting and goodbye of a dialogue branch shown for the actor are said in place of a replaced greeting or goodbye.
/// An actor for whom a playing <see cref="Quests.QuestScene"/> sets <see cref="Quests.SceneActorSettings.SilencesRemarks"/> says no kIdle or kNoticeCorpse line, replaced or not.
/// The replacements end for every actor when a save starts loading or a new game begins.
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
    /// Runs on the game's thread after the actor begins a line said with <paramref name="responses"/>, or silenced if there are none. An exception it throws is logged.
    /// A line the game builds and never says does not run it. A line the game built before a later call for the actor and subtype, or before <see cref="Restore"/>,
    /// is said with <paramref name="responses"/> and runs this callback.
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
    /// Ends this plugin's replacement of the lines of <paramref name="subtype"/> for <paramref name="actor"/>. A replacement another plugin has made since remains.
    /// </summary>
    void Restore<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype) where TActor : IActor;
}
