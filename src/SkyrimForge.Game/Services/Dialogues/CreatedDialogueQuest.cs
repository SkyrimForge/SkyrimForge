using SkyrimForge.Events;
using System;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

/// <summary>A quest created at runtime to list created topics. No save records it, and it starts again as each game begins.</summary>
/// <remarks>Call members on the game's thread.</remarks>
internal sealed class CreatedDialogueQuest
{
    private readonly string name;
    private readonly Action<Quest> setUp;
    private readonly GameTarget gameTarget;
    private readonly ITimekeeper timekeeper;
    private readonly IGameSession session;
    private readonly ILog log;

    private Quest? quest;

    /// <summary><paramref name="setUp"/> sets up the created quest before it first starts.</summary>
    internal CreatedDialogueQuest(string name, Action<Quest> setUp, GameTarget gameTarget, IGameEvents events, ITimekeeper timekeeper, IGameSession session, ILog log)
    {
        this.name = name;
        this.setUp = setUp;
        this.gameTarget = gameTarget;
        this.timekeeper = timekeeper;
        this.session = session;
        this.log = log;
        events.OnGameBegin.Subscribe(_ => RestartAsync().LogFault(log));
    }

    /// <summary>The quest, created on first use, since the game creates forms only once its data has loaded.</summary>
    internal Quest Quest
    {
        get
        {
            if (quest is not { } createdQuest)
            {
                createdQuest = RuntimeForms.Create(FormType.Quest).AsQuest()!.Value;
                createdQuest.AsTESFullName().SetFullName(name);
                // A created quest has kRunOnce, and a quest that runs once does not start again after it stops.
                QUEST_DATA data = createdQuest.Data;
                data.Flags &= ~QuestFlag.kRunOnce;
                // Excluded from saves. A runtime quest clears the flag between saves only because the journal hides a temporary quest's objectives, and this one has none.
                RuntimeForms.SetTemporary(createdQuest, true);
                gameTarget.DataHandler.AddFormToDataHandler(createdQuest);
                setUp(createdQuest);
                quest = createdQuest;
                if (session.IsGameInProgress)
                {
                    Start(createdQuest);
                }
            }
            return createdQuest;
        }
    }

    // No save records the quest, so a quest started in an earlier game is still enabled as the next begins. After a load, the game lists none of its topics until it starts again.
    private async Task RestartAsync()
    {
        if (quest is not { } createdQuest)
        {
            return;
        }
        if (createdQuest.IsEnabled())
        {
            createdQuest.Stop();
            // A stop made at a load can leave the quest enabled until a frame after the load.
            await timekeeper.WaitUntilAsync(() => !createdQuest.IsEnabled(), TimeSpan.FromSeconds(2));
        }
        Start(createdQuest);
    }

    // A quest still enabled after its stop counts as not started.
    private void Start(Quest createdQuest)
    {
        if (createdQuest.IsEnabled() || !createdQuest.Start())
        {
            log.Write($"The quest {name} did not start, so the game lists none of its topics.");
        }
    }
}
