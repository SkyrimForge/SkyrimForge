using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using SkyrimForge.Quests;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class DialogueBranch : IDialogueBranch
{
    // Shared by every plugin, to order branches of equal priority by creation.
    private static long createdCount;

    private readonly ISavedStateStringSet saidTexts;
    private readonly IReadOnlyList<DialogueTopic> startingTopics;
    private readonly LineList greeting;
    private readonly LineList goodbye;
    private readonly (int Priority, long Created) rank;
    private readonly bool resumes;
    private readonly PlayerTopic[] otherTopics;
    private readonly PlayerTopic[] goodbyeTopics;
    private readonly PluginVoices voices;
    private readonly VoiceSilencer voiceSilencer;
    private readonly TopicHider topicHider;
    private readonly ActorExchanges exchanges;
    private readonly ObjectReferenceSpeech speech;
    private readonly ITimekeeper timekeeper;
    private readonly IGameSession session;
    private readonly GameTarget gameTarget;
    private readonly GameEvent<ConversationEndEventArgs> onConversationEnd;
    private readonly ILog log;

    // Written from any thread, and read by Update on the game's thread.
    private readonly ConcurrentQueue<(FormId<Actor> SpeakerId, FormId<TopicInfo> InfoId, LineList List, int Index)> begunLines = new();

    // Written from a worker thread, and read by Update after begunLines.
    private readonly ConcurrentQueue<FormId<TopicInfo>> endedInfoIds = new();

    // An info alone identifies the line that ended, as for SubtitleSwitch and UnvoicedLipSync.
    private readonly List<(FormId<TopicInfo> InfoId, LineList List, TaskCompletionSource EndSource)> startedLines = [];

    // -1 for none. Stored so that a line chosen at random is retained until it is said.
    private readonly Dictionary<DialogueTopic, int> topicLineIndexes = [];

    // For each list that says all before repeating, the indexes of said lines that ChooseLine has not yet removed.
    private readonly Dictionary<IReadOnlyList<DialogueLine>, HashSet<int>> saidThisRound = [];

    private readonly List<(PlayerTopic PlayerTopic, DialogueTopic Topic)> shownTopics = [];

    private bool showsChoices;

    // The text is part of the key, since the player can choose from a menu that the latest change of a created topic's text has not reached.
    private readonly Dictionary<(PlayerTopic PlayerTopic, string Text), DialogueTopic> choices = [];

    private readonly List<DialogueTopic> chosenTopics = [];

    private FormId<Actor>? speakerId;

    private FormId<Actor>? hiddenSpeakerId;

    private Func<Actor?>? getSpeaker;
    private Func<Actor, bool>? speakerFilter;

    private FormId<Actor>? crosshairActorId;

    // Recorded as the conversation opens, since the speaker can change before it closes.
    private FormId<Actor>? conversationSpeakerId;
    private bool shownInConversation;
    private bool goodbyeChosen;

    private (FormId<Actor> SpeakerId, IReadOnlyList<DialogueTopic> Choices)? resumePoint;

    internal DialogueBranch(ISavedStateStringSet saidTexts, IReadOnlyList<DialogueTopic> startingTopics, IReadOnlyList<DialogueLine> greetingLines, IReadOnlyList<DialogueLine> goodbyeLines,
        bool greetingSaysAllBeforeRepeating, bool goodbyeSaysAllBeforeRepeating, int priority, bool resumes, PlayerTopic[] otherTopics, PlayerTopic[] goodbyeTopics, PluginVoices voices, VoiceSilencer voiceSilencer, TopicHider topicHider, ActorExchanges exchanges, ObjectReferenceSpeech speech, ITimekeeper timekeeper, IGameEvents events,
        IGameSession session, GameTarget gameTarget, ILog log)
    {
        this.saidTexts = saidTexts;
        this.startingTopics = startingTopics;
        greeting = new LineList(greetingLines, "greeting", greetingSaysAllBeforeRepeating);
        goodbye = new LineList(goodbyeLines, "goodbye", goodbyeSaysAllBeforeRepeating);
        greeting.BegunActions = CreateBegunActions(greeting);
        goodbye.BegunActions = CreateBegunActions(goodbye);
        rank = (priority, ++createdCount);
        this.resumes = resumes;
        this.otherTopics = otherTopics;
        this.goodbyeTopics = goodbyeTopics;
        this.voices = voices;
        this.voiceSilencer = voiceSilencer;
        this.topicHider = topicHider;
        this.exchanges = exchanges;
        this.speech = speech;
        this.timekeeper = timekeeper;
        this.session = session;
        this.gameTarget = gameTarget;
        this.log = log;
        onConversationEnd = new GameEvent<ConversationEndEventArgs>(ex => log.Write($"A subscriber to a dialogue branch's OnConversationEnd threw: {ex}"));
        foreach (PlayerTopic topic in otherTopics.Concat(goodbyeTopics))
        {
            topic.OnSelected.Subscribe(ChooseAsync);
        }
        events.OnFrame.Subscribe(_ => Update());
        if (greetingLines.Concat(goodbyeLines).Any(line => line.EndCallback != null))
        {
            events.OnTopicInfo.Subscribe(args =>
            {
                if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicEnd && (FormId<TopicInfo>?)args.TopicInfoFormID is { } infoId)
                {
                    endedInfoIds.Enqueue(infoId);
                }
            });
        }
        events.OnCrosshairReference.Subscribe(OnCrosshairReference);
        // Frames run during a load, and a speaker found then can be a reference the load replaces.
        events.OnNewGameOrSaveLoading.Subscribe(_ => Reset());
        events.OnSaveLoaded.Subscribe(_ => Reset());
    }

    public IReadOnlyList<DialogueTopic> ChosenTopics => chosenTopics;

    public IGameEvent<ConversationEndEventArgs> OnConversationEnd => onConversationEnd;

    public void Show<TSpeaker>(TSpeaker speaker) where TSpeaker : IActor
    {
        getSpeaker = null;
        speakerFilter = null;
        SetSpeaker(speaker.GetFormId<Actor>());
    }

    public void Show(Func<Actor?> getSpeaker)
    {
        ArgumentNullException.ThrowIfNull(getSpeaker);
        this.getSpeaker = getSpeaker;
        speakerFilter = null;
    }

    public void Show(QuestReferenceAlias speaker, Func<bool>? condition = null)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        Show(() => condition?.Invoke() != false ? speaker.ReferenceId?.FormOrNull?.AsActor() : null);
    }

    public void Show(Func<Actor, bool> speakerFilter)
    {
        ArgumentNullException.ThrowIfNull(speakerFilter);
        this.speakerFilter = speakerFilter;
        getSpeaker = null;
        if (!IsConversing)
        {
            SetSpeaker(crosshairActorId?.FormOrNull is { } crosshairActor && speakerFilter(crosshairActor) ? crosshairActor.FormId : null);
        }
    }

    public void ForgetSaidTopics()
    {
        foreach (string saidKey in saidTexts.ToArray())
        {
            saidTexts.Remove(saidKey);
        }
        saidThisRound.Clear();
        foreach ((PlayerTopic playerTopic, _) in shownTopics)
        {
            playerTopic.IsSaid = false;
        }
    }

    public void Hide()
    {
        getSpeaker = null;
        speakerFilter = null;
        SetSpeaker(null);
    }

    public Task SayExchangeAsync(Actor speaker, Actor listener)
    {
        exchanges.Begin(speaker, listener);
        return Core();

        async Task Core()
        {
            CancellationToken newGameOrSaveLoading = session.NewGameOrSaveLoading;
            (FormId<Actor> speakerId, FormId<Actor> listenerId) = (speaker.FormId, listener.FormId);
            (ReferenceHandle<Actor> speakerHandle, ReferenceHandle<Actor> listenerHandle) = (speaker.Handle, listener.Handle);
            try
            {
                IReadOnlyList<DialogueTopic>? choices = null;
                while (CanSpeak(speakerHandle) && CanSpeak(listenerHandle))
                {
                    Actor current = speakerHandle.Reference;
                    DialogueTopic? topic = choices != null ? GetShowableTopics(choices, current).FirstOrDefault() : null;
                    if (choices != null && topic == null)
                    {
                        break;
                    }
                    IReadOnlyList<DialogueLine> lines = topic?.Lines ?? greeting.Lines;
                    HashSet<int>? saidInRound = GetSaidThisRound(lines, topic?.SaysAllBeforeRepeating ?? greeting.SaysAllBeforeRepeating);
                    int index = DialogueBranchRules.ChooseLine(lines, current, i => topic != null ? IsTopicLineSaid(topic, i, current) : IsLineSaid(greeting.Name, i), -1,
                        Random.Shared.Next, saidInRound);
                    if (index < 0)
                    {
                        break;
                    }
                    DialogueLine line = lines[index];
                    bool isSaid = await SayExchangeLineAsync(topic, line, index, saidInRound, current, listenerHandle.Reference, newGameOrSaveLoading);
                    await timekeeper.WaitForGameThreadAsync();
                    newGameOrSaveLoading.ThrowIfCancellationRequested();
                    if (!isSaid || (topic != null ? DialogueBranchRules.EndsConversation(topic, line) : line.IsGoodbye))
                    {
                        break;
                    }
                    choices = topic != null ? DialogueBranchRules.GetChoices(topic, line) : [.. line.Choices];
                    (speakerHandle, listenerHandle) = (listenerHandle, speakerHandle);
                }
            }
            finally
            {
                await timekeeper.WaitForGameThreadAsync();
                if (!newGameOrSaveLoading.IsCancellationRequested)
                {
                    exchanges.End(speakerId, listenerId);
                }
            }
        }
    }

    private bool IsConversing => speakerId != null && gameTarget.MenuTopicManager.IsConversationOpenWith(speakerId.Value);

    private Action<FormId<Actor>, FormId<TopicInfo>>[] CreateBegunActions(LineList list) =>
        [.. Enumerable.Range(0, list.Lines.Count).Select(index => (Action<FormId<Actor>, FormId<TopicInfo>>)((speakerId, infoId) => begunLines.Enqueue((speakerId, infoId, list, index))))];

    private void SetSpeaker(FormId<Actor>? id)
    {
        if (speakerId == id)
        {
            return;
        }
        if (speakerId != null)
        {
            voiceSilencer.RemoveGreeting(speakerId.Value, this);
            voiceSilencer.RemoveGoodbye(speakerId.Value, this);
        }
        speakerId = id;
        (IReadOnlyList<DialogueTopic> topics, bool resumed) = speakerId?.FormOrNull is { } speakerActor ? Open(speakerActor) : ([], false);
        ShowTopics(topics, resumed);
    }

    private void OnCrosshairReference(CrosshairReferenceEventArgs args)
    {
        Actor? actor = args.CrosshairReference?.AsActor();
        crosshairActorId = actor?.FormId;
        if (actor is { } crosshairActor && speakerFilter != null && !IsConversing && speakerFilter(crosshairActor))
        {
            SetSpeaker(crosshairActor.FormId);
        }
    }

    private void Update()
    {
        while (begunLines.TryDequeue(out (FormId<Actor> SpeakerId, FormId<TopicInfo> InfoId, LineList List, int Index) begun))
        {
            DialogueLine line = begun.List.Lines[begun.Index];
            if (line.IsSaidOnce)
            {
                saidTexts.Add(GetLineSaidKey(begun.List.Name, begun.Index));
            }
            GetSaidThisRound(begun.List.Lines, begun.List.SaysAllBeforeRepeating)?.Add(begun.Index);
            // Set on the frame after the greeting begins, ForceGoodbye closes the menu once the greeting's last response ends.
            // Set as the greeting begins, it closes the menu at once, with no subtitle. The game clears it as each conversation opens.
            if (line.IsGoodbye)
            {
                MenuTopicManager menu = gameTarget.MenuTopicManager;
                menu.ForceGoodbye = true;
            }
            TaskCompletionSource? endSource = line.EndCallback != null ? new() : null;
            if (endSource != null)
            {
                startedLines.Add((begun.InfoId, begun.List, endSource));
            }
            if ((line.BeginCallback != null || endSource != null) && begun.SpeakerId.FormOrNull is { } speaker)
            {
                RunCallbacksAsync(line, speaker, endSource?.Task).LogFault(log);
            }
            begun.List.Index = -1;
        }
        while (endedInfoIds.TryDequeue(out FormId<TopicInfo> endedInfoId))
        {
            EndStartedLines(line => line.InfoId == endedInfoId);
        }
        // A greeting's line also ends when the dialogue menu closes, as UnvoicedLipSync ends a line begun in a conversation.
        if (startedLines.Count > 0 && !gameTarget.MenuTopicManager.MenuOpen)
        {
            EndStartedLines(line => line.List == greeting);
        }
        bool ended = conversationSpeakerId != null && !gameTarget.MenuTopicManager.IsConversationOpenWith(conversationSpeakerId.Value);
        if (ended)
        {
            EndConversation(goodbyeChosen ? ConversationEndReason.Goodbye : ConversationEndReason.Closed);
        }
        bool conversing = IsConversing;
        if (!conversing && getSpeaker != null)
        {
            SetSpeaker(getSpeaker()?.FormId);
        }
        if (speakerId is not { } currentSpeakerId)
        {
            return;
        }
        Actor? actor = currentSpeakerId.FormOrNull;
        if (conversing)
        {
            if (conversationSpeakerId == null && actor != null)
            {
                conversationSpeakerId = currentSpeakerId;
                shownInConversation = shownTopics.Count > 0;
                goodbyeChosen = false;
                chosenTopics.Clear();
                foreach ((PlayerTopic playerTopic, DialogueTopic topic) in shownTopics)
                {
                    SetReply(playerTopic, topic, actor.Value);
                }
            }
            // Recomputed on each frame of the conversation, so the goodbye can depend on a topic chosen in it.
            SetGoodbye(currentSpeakerId, actor);
            return;
        }
        if (speakerFilter != null && crosshairActorId != currentSpeakerId && !ended)
        {
            return;
        }
        if (speakerFilter != null && actor != null && !speakerFilter(actor.Value))
        {
            SetSpeaker(null);
            return;
        }
        (IReadOnlyList<DialogueTopic> topics, bool areChoices) = actor != null ? Open(actor.Value) : ([], false);
        SetGreeting(currentSpeakerId, actor, areChoices);
        // A greeting line's choices replace the starting topics while it is the greeting the speaker says.
        if (!areChoices && actor != null && greeting.Index >= 0 && voiceSilencer.IsFirstGreeting(currentSpeakerId, this)
            && GetShowableTopics(greeting.Lines[greeting.Index].Choices, actor.Value) is { Count: > 0 } greetingChoices)
        {
            (topics, areChoices) = (greetingChoices, true);
        }
        if (!IsShown(topics, actor) || areChoices != showsChoices)
        {
            ShowTopics(topics, areChoices);
        }
        SetGoodbye(currentSpeakerId, actor);
    }

    private void EndStartedLines(Predicate<(FormId<TopicInfo> InfoId, LineList List, TaskCompletionSource EndSource)> ends)
    {
        var endedLines = startedLines.FindAll(ends);
        startedLines.RemoveAll(ends);
        foreach (var endedLine in endedLines)
        {
            endedLine.EndSource.TrySetResult();
        }
    }

    // Async, so that an exception a callback throws before it returns a task is logged as well.
    private async Task RunCallbacksAsync(DialogueLine line, Actor speaker, Task? endTask)
    {
        var context = new DialogueLineContext(speaker, session.NewGameOrSaveLoading);
        if (line.BeginCallback != null)
        {
            await line.BeginCallback(context);
        }
        if (endTask != null)
        {
            await endTask;
            await line.EndCallback!(context);
        }
    }

    // A conversation that resumes has no greeting, so the branch gives an empty one.
    private void SetGreeting(FormId<Actor> speakerId, Actor? actor, bool resumed)
    {
        if (greeting.Lines.Count == 0)
        {
            return;
        }
        if (resumed)
        {
            greeting.Index = -1;
            voiceSilencer.SetGreeting(speakerId, this, rank, [], null);
        }
        else if (ChooseLine(greeting, actor) is { } line)
        {
            voiceSilencer.SetGreeting(speakerId, this, rank, ToReplyResponses(line, actor!.Value), greeting.BegunActions[greeting.Index]);
        }
        else
        {
            voiceSilencer.RemoveGreeting(speakerId, this);
        }
    }

    private void SetGoodbye(FormId<Actor> speakerId, Actor? actor)
    {
        if (goodbye.Lines.Count == 0)
        {
            return;
        }
        if (ChooseLine(goodbye, actor) is { } line)
        {
            voiceSilencer.SetGoodbye(speakerId, this, rank, ToReplyResponses(line, actor!.Value), goodbye.BegunActions[goodbye.Index]);
        }
        else
        {
            voiceSilencer.RemoveGoodbye(speakerId, this);
        }
    }

    private DialogueLine? ChooseLine(LineList list, Actor? actor)
    {
        list.Index = actor == null ? -1 : DialogueBranchRules.ChooseLine(list.Lines, actor.Value, i => IsLineSaid(list.Name, i), list.Index, Random.Shared.Next,
            GetSaidThisRound(list.Lines, list.SaysAllBeforeRepeating));
        return list.Index >= 0 ? list.Lines[list.Index] : null;
    }

    private (IReadOnlyList<DialogueTopic> Topics, bool Resumed) Open(Actor actor) =>
        DialogueBranchRules.Open(startingTopics, resumePoint is { } point && point.SpeakerId == actor.FormId ? point.Choices : null, actor, topic => IsSaid(topic, actor),
            (topic, i) => IsTopicLineSaid(topic, i, actor));

    private IReadOnlyList<DialogueTopic> GetShowableTopics(IEnumerable<DialogueTopic> topics, Actor actor) =>
        DialogueBranchRules.GetShowableTopics(topics, actor, topic => IsSaid(topic, actor), (topic, i) => IsTopicLineSaid(topic, i, actor));

    private bool IsShown(IReadOnlyList<DialogueTopic> topics, Actor? actor) =>
        topics.Count == shownTopics.Count && topics.Zip(shownTopics).All(pair => pair.First == pair.Second.Topic && actor != null && pair.First.GetText(actor.Value) == pair.Second.PlayerTopic.Text);

    private void ShowTopics(IReadOnlyList<DialogueTopic> topics, bool areChoices)
    {
        shownTopics.Clear();
        showsChoices = areChoices;
        if (speakerId?.FormOrNull is { } speakerActor)
        {
            int otherCount = 0;
            int goodbyeCount = 0;
            foreach (DialogueTopic topic in topics)
            {
                PlayerTopic[] playerTopics = topic.IsGoodbye ? goodbyeTopics : otherTopics;
                int i = topic.IsGoodbye ? goodbyeCount++ : otherCount++;
                string text = topic.GetText(speakerActor);
                playerTopics[i].Text = text;
                SetReply(playerTopics[i], topic, speakerActor);
                playerTopics[i].Show(speakerActor);
                shownTopics.Add((playerTopics[i], topic));
                choices[(playerTopics[i], text)] = topic;
            }
        }
        foreach (PlayerTopic unusedTopic in otherTopics.Concat(goodbyeTopics).Where(topic => !shownTopics.Any(entry => entry.PlayerTopic == topic)))
        {
            unusedTopic.Hide();
        }
        if (conversationSpeakerId != null && shownTopics.Count > 0)
        {
            shownInConversation = true;
        }
        UpdateHiding();
    }

    private void UpdateHiding()
    {
        FormId<Actor>? speakerToHide = showsChoices || shownTopics.Any(entry => entry.Topic.HidesOtherTopics) ? speakerId : null;
        if (speakerToHide == hiddenSpeakerId)
        {
            return;
        }
        if (speakerToHide?.FormOrNull is { } speaker)
        {
            topicHider.Hide(this, speaker, [.. otherTopics.Concat(goodbyeTopics)]);
            hiddenSpeakerId = speakerToHide;
        }
        else
        {
            topicHider.Release(this);
            hiddenSpeakerId = null;
        }
    }

    // A topic created with lines is dimmed while the line chosen from it has been said, as the game dims a topic info by its own said flag.
    private void SetReply(PlayerTopic playerTopic, DialogueTopic topic, Actor speaker)
    {
        playerTopic.SetReply(CreateReply(topic, speaker));
        playerTopic.IsSaid = saidTexts.Contains(topic.IsCreatedWithLines ? GetTopicLineSaidKey(playerTopic.Text, topicLineIndexes[topic]) : GetSaidKey(speaker, playerTopic.Text));
    }

    private Reply CreateReply(DialogueTopic topic, Actor speaker)
    {
        int lineIndex = DialogueBranchRules.ChooseLine(topic.Lines, speaker, i => IsTopicLineSaid(topic, i, speaker), topicLineIndexes.GetValueOrDefault(topic, -1), Random.Shared.Next,
            GetSaidThisRound(topic.Lines, topic.SaysAllBeforeRepeating));
        topicLineIndexes[topic] = lineIndex;
        DialogueLine? line = lineIndex >= 0 ? topic.Lines[lineIndex] : null;
        return new(line != null ? ToReplyResponses(line, speaker) : [], DialogueBranchRules.EndsConversation(topic, line));
    }

    private ReplyResponse[] ToReplyResponses(DialogueLine line, Actor speaker) => voices.ToReplyResponses(line.GetResponses(speaker), speaker);

    private async Task ChooseAsync(PlayerTopicSelectedEventArgs args)
    {
        if (!choices.TryGetValue((args.Topic, args.Text), out DialogueTopic? chosenTopic))
        {
            return;
        }
        Actor actor = speakerId?.FormOrNull ?? throw new InvalidOperationException($"The speaker of the dialogue topic \"{args.Text}\" no longer exists.");
        DialogueLine? chosenLine = null;
        // The line is chosen again the next time the branch shows the topic.
        // A chosen line of a topic created with lines is recorded in the saved state,
        // which excludes a line whose IsSaidOnce is true from later choices and dims the topic while that line is chosen.
        if (topicLineIndexes.Remove(chosenTopic, out int lineIndex) && lineIndex >= 0)
        {
            chosenLine = chosenTopic.Lines[lineIndex];
            if (chosenTopic.IsCreatedWithLines)
            {
                saidTexts.Add(GetTopicLineSaidKey(args.Text, lineIndex));
            }
            GetSaidThisRound(chosenTopic.Lines, chosenTopic.SaysAllBeforeRepeating)?.Add(lineIndex);
        }
        goodbyeChosen = DialogueBranchRules.EndsConversation(chosenTopic, chosenLine);
        chosenTopics.Add(chosenTopic);
        resumePoint = resumes && !goodbyeChosen ? (actor.FormId, DialogueBranchRules.GetChoices(chosenTopic, chosenLine)) : null;
        var context = new DialogueTopicContext(chosenTopic, actor, session.NewGameOrSaveLoading);
        // A topic is recorded by the text it showed, since a computed text can change between showing it and choosing it.
        (IReadOnlyList<DialogueTopic> next, bool areChoices, Task beginTask) = DialogueBranchRules.Choose(chosenTopic, chosenLine, startingTopics, context, topic => IsSaid(topic, actor),
            (topic, i) => IsTopicLineSaid(topic, i, actor), _ => saidTexts.Add(GetSaidKey(actor, args.Text)));
        ShowTopics(next, areChoices);
        await beginTask;
        if (chosenTopic.EndCallback != null || chosenLine?.EndCallback != null)
        {
            await args.ReplyEndTask;
            await DialogueBranchRules.RunCallbacks(chosenTopic.EndCallback, chosenLine?.EndCallback, context);
        }
    }

    // Marks the line said and runs its begin callbacks, and its topic's, as the speaker begins it, and runs the end callbacks once its responses and the begin callbacks end.
    // Returns false if the game would not say one of its responses, and runs no callbacks if the line did not begin.
    private async Task<bool> SayExchangeLineAsync(DialogueTopic? topic, DialogueLine line, int index, HashSet<int>? saidInRound, Actor speaker, Actor listener, CancellationToken newGameOrSaveLoading)
    {
        // Read before the awaits below, during which the game can free the speaker.
        ReferenceHandle<Actor> speakerHandle = speaker.Handle;
        Task? beginTask = null;
        void Begin()
        {
            if (topic != null && topic.IsCreatedWithLines)
            {
                saidTexts.Add(GetTopicLineSaidKey(topic.GetText(speaker), index));
            }
            else if (topic == null && line.IsSaidOnce)
            {
                saidTexts.Add(GetLineSaidKey(greeting.Name, index));
            }
            saidInRound?.Add(index);
            beginTask = RunExchangeCallbacksAsync(topic, topic?.BeginCallback, line.BeginCallback, speaker, newGameOrSaveLoading);
        }
        ReplyResponse[] replies = ToReplyResponses(line, speaker);
        SayOutcome outcome = SayOutcome.Said;
        if (replies.Length == 0)
        {
            Begin();
        }
        else
        {
            SayResult result = await speech.TrySayAsync(speaker, listener, replies, Begin);
            outcome = result.Outcome;
        }
        if (beginTask != null)
        {
            await beginTask;
            await RunExchangeCallbacksAsync(topic, topic?.EndCallback, line.EndCallback, speakerHandle.Reference, newGameOrSaveLoading);
        }
        return outcome == SayOutcome.Said;
    }

    // Runs the topic's callback, for a topic's line, and then the line's.
    // Async, so that an exception a callback throws before it returns a task faults the task.
    private static async Task RunExchangeCallbacksAsync(DialogueTopic? topic, Func<DialogueTopicContext, Task>? topicCallback, Func<DialogueLineContext, Task>? lineCallback,
        Actor speaker, CancellationToken newGameOrSaveLoading)
    {
        if (topic != null)
        {
            await DialogueBranchRules.RunCallbacks(topicCallback, lineCallback, new DialogueTopicContext(topic, speaker, newGameOrSaveLoading));
        }
        else if (lineCallback != null)
        {
            await lineCallback(new DialogueLineContext(speaker, newGameOrSaveLoading));
        }
    }

    private bool CanSpeak(ReferenceHandle<Actor> actorHandle) =>
        actorHandle.ReferenceOrNull is { } actor && actor.Is3DLoaded() && !actor.IsDead() && !actor.IsInCombat() && !gameTarget.MenuTopicManager.IsConversationOpenWith(actor.FormId);

    private HashSet<int>? GetSaidThisRound(IReadOnlyList<DialogueLine> lines, bool saysAllBeforeRepeating) =>
        !saysAllBeforeRepeating ? null : saidThisRound.TryGetValue(lines, out HashSet<int>? said) ? said : saidThisRound[lines] = [];

    private void EndConversation(ConversationEndReason reason)
    {
        FormId<Actor>? endedSpeakerId = conversationSpeakerId;
        conversationSpeakerId = null;
        choices.Clear();
        foreach ((PlayerTopic playerTopic, DialogueTopic topic) in shownTopics)
        {
            choices[(playerTopic, playerTopic.Text)] = topic;
        }
        if (shownInConversation)
        {
            shownInConversation = false;
            onConversationEnd.Raise(new ConversationEndEventArgs(endedSpeakerId?.FormOrNull, reason));
        }
    }

    // The voice silencer clears the greeting as a save starts loading. One set during the load stores a form ID the loaded game can assign to another actor.
    private void Reset()
    {
        if (conversationSpeakerId != null)
        {
            EndConversation(ConversationEndReason.NewGameOrSaveLoading);
        }
        if (speakerId != null)
        {
            voiceSilencer.RemoveGreeting(speakerId.Value, this);
            voiceSilencer.RemoveGoodbye(speakerId.Value, this);
        }
        speakerId = null;
        crosshairActorId = null;
        resumePoint = null;
        begunLines.Clear();
        startedLines.Clear();
        endedInfoIds.Clear();
        saidThisRound.Clear();
        greeting.Index = -1;
        goodbye.Index = -1;
        topicLineIndexes.Clear();
        chosenTopics.Clear();
        shownTopics.Clear();
        showsChoices = false;
        choices.Clear();
        UpdateHiding();
    }

    private bool IsSaid(DialogueTopic topic, Actor speaker) => saidTexts.Contains(GetSaidKey(speaker, topic.GetText(speaker)));

    private bool IsLineSaid(string list, int index) => saidTexts.Contains(GetLineSaidKey(list, index));

    private bool IsTopicLineSaid(DialogueTopic topic, int index, Actor speaker) => saidTexts.Contains(GetTopicLineSaidKey(topic.GetText(speaker), index));

    // A topic's key begins with the speaker's eight hexadecimal digits, and a line's with a word whose first letter is not a hexadecimal digit, so no topic's key equals a line's.
    private static string GetSaidKey(Actor speaker, string text) => $"{speaker.FormId.Value:X8} {text}";

    private static string GetLineSaidKey(string list, int index) => $"{list} line {index}";

    private static string GetTopicLineSaidKey(string topicText, int index) => $"topic line {index} {topicText}";

    private sealed class LineList(IReadOnlyList<DialogueLine> lines, string name, bool saysAllBeforeRepeating)
    {
        internal IReadOnlyList<DialogueLine> Lines => lines;

        internal string Name => name;

        internal bool SaysAllBeforeRepeating => saysAllBeforeRepeating;

        // -1 for none. Stored so that a line chosen at random is retained until it is said.
        internal int Index { get; set; } = -1;

        // Allocated once for each line, since the greeting and goodbye are set on each frame.
        internal Action<FormId<Actor>, FormId<TopicInfo>>[] BegunActions { get; set; } = [];
    }
}
