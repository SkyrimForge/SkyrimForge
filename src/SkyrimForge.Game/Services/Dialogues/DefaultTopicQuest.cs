using SkyrimForge.Events;

namespace SkyrimForge.Game;

/// <summary>The quest that lists the player topics of a dialogue branch created with no quest ID.</summary>
/// <remarks>
/// It has no Dialogue Conditions, so the game lists its topics for any speaker. DialogueGeneric admits only the voice types in DefaultNPCVoiceTypes.
/// Call members on the game's thread.
/// </remarks>
internal sealed class DefaultTopicQuest
{
    private readonly GameTarget gameTarget;
    private readonly IGameSession session;
    private readonly ILog log;

    private Quest? quest;

    public DefaultTopicQuest(GameTarget gameTarget, IGameEvents events, IGameSession session, ILog log)
    {
        this.gameTarget = gameTarget;
        this.session = session;
        this.log = log;
        // No save records the quest, so a quest started in an earlier game is checked again as each game begins.
        events.OnGameBegin.Subscribe(_ => StartIfDisabled());
    }

    /// <summary>Created on first use, since the game creates forms only once its data has loaded.</summary>
    internal Quest Quest
    {
        get
        {
            if (quest is not { } createdQuest)
            {
                createdQuest = RuntimeForms.Create(FormType.Quest).AsQuest()!.Value;
                createdQuest.AsTESFullName().SetFullName($"{Product.Name} Dialogue");
                // Excluded from saves. A runtime quest clears the flag between saves only because the journal hides a temporary quest's objectives, and this one has none.
                RuntimeForms.SetTemporary(createdQuest, true);
                gameTarget.DataHandler.AddFormToDataHandler(createdQuest);
                quest = createdQuest;
                if (session.IsGameInProgress)
                {
                    StartIfDisabled();
                }
            }
            return createdQuest;
        }
    }

    private void StartIfDisabled()
    {
        if (quest is { } createdQuest && !createdQuest.IsEnabled() && !createdQuest.Start())
        {
            log.Write("The quest that lists the topics of dialogue branches created with no quest ID did not start, so the game lists none of them.");
        }
    }
}
