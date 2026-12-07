using SkyrimForge.Events;

namespace SkyrimForge.Game;

/// <summary>The quest that lists the player topics of a dialogue branch created with no quest ID.</summary>
/// <remarks>
/// It has no Dialogue Conditions, so the game lists its topics for any speaker. DialogueGeneric admits only the voice types in DefaultNPCVoiceTypes.
/// Call members on the game's thread.
/// </remarks>
internal sealed class DefaultTopicQuest
{
    private readonly CreatedDialogueQuest quest;

    public DefaultTopicQuest(GameTarget gameTarget, IGameEvents events, ITimekeeper timekeeper, IGameSession session, ILog log)
    {
        quest = new CreatedDialogueQuest($"{Product.Name} Dialogue", _ => { }, gameTarget, events, timekeeper, session, log);
    }

    /// <summary>The quest, created on first use, since the game creates forms only once its data has loaded.</summary>
    internal Quest Quest => quest.Quest;
}
