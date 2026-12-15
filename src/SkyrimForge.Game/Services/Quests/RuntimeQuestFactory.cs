using SkyrimForge.Events;
using SkyrimForge.Hooks;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class RuntimeQuestFactory : IRuntimeQuestFactory
{
    private readonly GameTarget gameTarget;
    private readonly IGameEvents events;
    private readonly IGameSession session;
    private readonly ITimekeeper timekeeper;
    private readonly IPerPluginSavedState savedState;
    private readonly VoiceSilencer voiceSilencer;
    private readonly PluginVoices? voices;
    private readonly ILog log;
    private readonly LinkedRefChanges linkedRefs;
    private readonly List<RuntimeQuest> quests = [];
    private bool dataLoaded;
    private bool gameLoaded;
    private bool gameStarted;

    private ISubscription? packageRunSubscription;

    public RuntimeQuestFactory(GameTarget gameTarget, IGameEvents events, IGameSession session, ITimekeeper timekeeper, IFrameworkFunctionHooks functionHooks, IPerPluginSavedState savedState, VoiceSilencer voiceSilencer, PluginVoices? voices,
        RuntimeQuestConsoleCommands? consoleCommands, ILog log)
    {
        this.gameTarget = gameTarget;
        this.events = events;
        this.session = session;
        this.timekeeper = timekeeper;
        this.savedState = savedState;
        this.voiceSilencer = voiceSilencer;
        this.voices = voices;
        this.log = log;
        consoleCommands?.Add(quests);
        // Constructed first, so its load handler restores the links the save recorded before ApplyAll resumes a scene that points one again.
        linkedRefs = new LinkedRefChanges(events, savedState);
        events.OnNewGameOrSaveLoading.Subscribe(_ =>
        {
            gameStarted = true;
            foreach (RuntimeQuest quest in quests)
            {
                quest.Aliases.Packages.ClearAppliedPackages();
            }
        });
        // A game the console's coc command begins at the main menu raises OnGameBegin and no OnNewGameOrSaveLoading.
        events.OnGameBegin.Subscribe(_ => gameStarted = true);
        events.OnDataLoaded.Subscribe(_ =>
        {
            dataLoaded = true;
            QuestDescriptions.Hook(functionHooks, log);
            foreach (RuntimeQuest quest in quests)
            {
                quest.Build();
            }
        });
        events.OnSaveLoaded.Subscribe(_ => ApplyAll());
        events.OnSaveWriting.Subscribe(_ =>
        {
            foreach (RuntimeQuest quest in quests)
            {
                quest.WriteSaveTimeState();
            }
            ExcludeFromSave();
        });
        events.OnNewGame.Subscribe(_ => ApplyAll());
        events.OnCellAttachDetach.Subscribe(args =>
        {
            if (args.Attached && args.Reference is { } reference)
            {
                foreach (RuntimeQuest quest in quests)
                {
                    quest.Aliases.ApplyToAttachedReference(reference);
                }
            }
        });
    }

    internal IEnumerable<RuntimeQuestScenes> Scenes => quests.Select(quest => quest.Scenes);

    internal static RuntimeQuestFactory CreateWithoutGame(IGameEvents events, IGameSession session, IPerPluginSavedState savedState, RuntimeQuestConsoleCommands? consoleCommands, ILog log)
    {
        return new RuntimeQuestFactory(
            GameTarget.CreateWithoutGame(),
            events,
            session,
            timekeeper: null!, // Read only after the game has loaded its data, begun writing a save, or returned one of its references, none of which happens without the game.
            functionHooks: null!, // Read only as the game loads its data.
            savedState,
            voiceSilencer: null!, // Read only by a scene that has started, and a scene starts only after the game has loaded its data.
            voices: null, // Null since PluginVoices reads the game's Data folder.
            consoleCommands,
            log);
    }

    public IReadOnlyList<IRuntimeQuest> Quests => quests;

    public IRuntimeQuest Create(string key, string name, IEnumerable<QuestStage>? stages = null, QUEST_DATA.Type type = QUEST_DATA.Type.kSideQuest, IEnumerable<QuestScene>? scenes = null, IEnumerable<QuestAlias>? aliases = null,
        bool activeOnStart = false)
    {
        const string keyPrefix = "SkyrimForge.RuntimeQuest.";
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(name);
        if (quests.Any(quest => quest.Key == key))
        {
            throw new ArgumentException($"This plugin already created a quest with the key \"{key}\".", nameof(key));
        }
        var declaration = new QuestDeclaration(stages ?? [], scenes, aliases);
        QuestAlias[] declaredAliases = [.. declaration.Aliases.Where(alias => alias != QuestReferenceAlias.Player), .. declaration.LocationAliases];
        if (declaredAliases.FirstOrDefault(alias => alias.QuestAliasesOrNull != null) is { } takenAlias)
        {
            throw new ArgumentException($"The alias \"{takenAlias.Name}\" already belongs to the quest \"{takenAlias.Quest.Name}\". An alias belongs to one quest only.", nameof(aliases));
        }
        if (declaration.Stages.Values.FirstOrDefault(stage => stage.OwnerOrNull != null) is { } takenStage)
        {
            throw new ArgumentException($"Stage {takenStage.Index} already belongs to the quest \"{takenStage.Quest.Name}\". A stage belongs to one quest only.", nameof(stages));
        }
        if (declaration.ObjectiveIndexes.Keys.FirstOrDefault(objective => objective.OwnerOrNull != null) is { } takenObjective)
        {
            string description = takenObjective.Index is { } objectiveIndex ? $"Objective {objectiveIndex}" : "An objective created with no index";
            throw new ArgumentException($"{description} already belongs to the quest \"{takenObjective.Quest.Name}\". An objective belongs to one quest only.", nameof(stages));
        }
        if (declaration.Scenes.FirstOrDefault(scene => scene.OwnerOrNull != null) is { } takenScene)
        {
            throw new ArgumentException($"The scene \"{takenScene.Name}\" already belongs to the quest \"{takenScene.Quest.Name}\". A scene belongs to one quest only.", nameof(scenes));
        }
        // The game reads the map of alias keywords on other threads without a lock, and an insertion that grows the map frees the entries a reader can be reading.
        // Reads during a load are not ruled out, so the check applies from the first game that begins or starts loading.
        if (gameStarted && declaration.Aliases.Any(alias => alias.Keywords.Count > 0))
        {
            throw new InvalidOperationException($"The quest \"{name}\" has an alias with keywords, so it has to be created before a game begins or starts loading.");
        }
        // Checked before the quest is built, because its scenes subscribe to game events, and nothing ends those subscriptions for a quest whose creation throws.
        if (voices != null)
        {
            RuntimeQuestScenes.CheckFixedVoiceFiles(voices, declaration.Scenes);
        }
        var store = new SavedQuestStore(savedState, savedState.GetRecordPair<SavedQuest>(keyPrefix + key));
        var record = new RuntimeQuestRecord(gameTarget, timekeeper, session, log, store, declaration, name, type);
        var packages = new AliasPackages(name, store.GetReference, actor => IsSpeaking(actor) || IsInScene(actor), record.SetPackages, linkedRefs, session, log);
        var runtimeQuest = new RuntimeQuest(this, key, name, declaration, activeOnStart, store, record, session, log,
            quest => new RuntimeQuestAliases(quest, this, gameTarget, events, timekeeper, session, store, record, packages, new AliasActorState(savedState, store.Key), declaration),
            quest => new RuntimeQuestScenes(gameTarget, events, timekeeper, session, voiceSilencer, voices!, log, linkedRefs, quest, declaration.Scenes));
        quests.Add(runtimeQuest);
        foreach (QuestAlias alias in declaredAliases)
        {
            alias.QuestAliasesOrNull = runtimeQuest.Aliases;
        }
        foreach (QuestScene scene in declaration.Scenes)
        {
            scene.OwnerOrNull = runtimeQuest.Scenes;
        }
        foreach (QuestStage stage in declaration.Stages.Values)
        {
            stage.OwnerOrNull = runtimeQuest;
        }
        foreach (QuestObjective objective in declaration.ObjectiveIndexes.Keys)
        {
            objective.OwnerOrNull = runtimeQuest;
        }
        if (dataLoaded)
        {
            runtimeQuest.Build();
            if (gameLoaded)
            {
                runtimeQuest.ApplyToGame();
            }
        }
        return runtimeQuest;
    }

    internal void StartAliasPackageRuns()
    {
        packageRunSubscription ??= events.OnFrame.SubscribeEvery(TimeSpan.FromSeconds(0.25), _ =>
        {
            foreach (RuntimeQuest quest in quests)
            {
                quest.Aliases.Packages.Run();
            }
        });
    }

    // The game's current scene of an actor does not decide this, since a data file's scene can stay in phase 0 while the actor runs its own packages.
    private bool IsInScene(Actor actor) => quests.Any(quest => quest.Scenes.HasActor(actor.FormId));

    // UnvoicedSpeech gives a speaker outside a conversation the wait-for-dialogue package.
    private bool IsSpeaking(Actor actor) =>
        gameTarget.MenuTopicManager.IsConversationOpenWith(actor.FormId) || actor.GetCurrentPackage()?.FormId == KnownForms.zzzDEFAULTzzzWaitForDialogue;

    private void ApplyAll()
    {
        gameLoaded = true;
        foreach (RuntimeQuest quest in quests)
        {
            quest.ApplyAfterLoad();
        }
    }

    // A created form is written into every save unless it states kTemporary.
    // The flag is cleared on the next frame, since the journal shows no objectives of a quest that states it.
    private void ExcludeFromSave()
    {
        List<Quest> records = [.. quests.Select(quest => quest.Quest).WhereNotNull(), .. quests.SelectMany(quest => quest.Scenes.QuestRecords)];
        foreach (Quest record in records)
        {
            RuntimeForms.SetTemporary(record, true);
        }
        // Run as the wait completes, inside the next frame.
        timekeeper.WaitAsync(TimeSpan.Zero).ContinueWith(_ =>
        {
            foreach (Quest record in records)
            {
                RuntimeForms.SetTemporary(record, false);
            }
        }, TaskContinuationOptions.ExecuteSynchronously).LogFault(log);
    }
}
