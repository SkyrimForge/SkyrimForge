using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using SkyrimForge.Quests;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class DialogueBranch : IDialogueBranch
{
    // Shared by every plugin, to order branches of equal priority by creation.
    private static long createdCount;

    private readonly ISavedStateStringSet saidTexts;
    private readonly IReadOnlyList<DialogueTopic> startingTopics;
    private readonly Func<Actor, IEnumerable<TopicResponse>?>? computeGreeting;
    private readonly Func<Actor, IEnumerable<TopicResponse>?>? computeGoodbye;
    private readonly Func<DialogueGreetingContext, Task>? greetingCallback;
    private readonly (int Priority, long Created) rank;
    private readonly bool greetingIsGoodbye;
    private readonly bool resumes;
    private readonly PlayerTopic[] otherTopics;
    private readonly PlayerTopic[] goodbyeTopics;
    private readonly PluginVoices voices;
    private readonly VoiceSilencer voiceSilencer;
    private readonly TopicHider topicHider;
    private readonly IGameSession session;
    private readonly GameTarget gameTarget;
    private readonly GameEvent<ConversationEndEventArgs> onConversationEnd;
    private readonly ILog log;

    // The speakers whose greeting the voice silencer has written, from any thread, until Update handles the greeting on the game's thread.
    private readonly ConcurrentQueue<FormId<Actor>> greetedSpeakerIds = new();

    // Allocated once, since the greeting is set on each frame with no conversation open.
    private readonly Action<FormId<Actor>> addGreetedSpeaker;

    private readonly List<(PlayerTopic PlayerTopic, DialogueTopic Topic)> shownTopics = [];

    // Whether shownTopics are a chosen topic's choices, during which the speaker's other topics are hidden.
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

    private (FormId<Actor> SpeakerId, DialogueTopic Topic)? resumePoint;

    internal DialogueBranch(ISavedStateStringSet saidTexts, IReadOnlyList<DialogueTopic> startingTopics, Func<Actor, IEnumerable<TopicResponse>?>? computeGreeting, Func<Actor, IEnumerable<TopicResponse>?>? computeGoodbye,
        Func<DialogueGreetingContext, Task>? greetingCallback, int priority, bool greetingIsGoodbye, bool resumes, PlayerTopic[] otherTopics, PlayerTopic[] goodbyeTopics, PluginVoices voices, VoiceSilencer voiceSilencer, TopicHider topicHider, IGameEvents events,
        IGameSession session, GameTarget gameTarget, ILog log)
    {
        this.saidTexts = saidTexts;
        this.startingTopics = startingTopics;
        this.computeGreeting = computeGreeting;
        this.computeGoodbye = computeGoodbye;
        this.greetingCallback = greetingCallback;
        rank = (priority, ++createdCount);
        this.greetingIsGoodbye = greetingIsGoodbye;
        this.resumes = resumes;
        this.otherTopics = otherTopics;
        this.goodbyeTopics = goodbyeTopics;
        this.voices = voices;
        this.voiceSilencer = voiceSilencer;
        this.topicHider = topicHider;
        this.session = session;
        this.gameTarget = gameTarget;
        this.log = log;
        addGreetedSpeaker = greetedSpeakerIds.Enqueue;
        onConversationEnd = new GameEvent<ConversationEndEventArgs>(ex => log.Write($"A subscriber to a dialogue branch's OnConversationEnd threw: {ex}"));
        foreach (PlayerTopic topic in otherTopics.Concat(goodbyeTopics))
        {
            topic.OnSelected.Subscribe(ChooseAsync);
        }
        events.OnFrame.Subscribe(_ => Update());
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

    private bool IsConversing => speakerId != null && gameTarget.MenuTopicManager.IsConversationOpenWith(speakerId.Value);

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
        while (greetedSpeakerIds.TryDequeue(out FormId<Actor> greetedSpeakerId))
        {
            // Set on the frame after the greeting begins, ForceGoodbye closes the menu once the greeting's last response ends.
            // Set as the greeting begins, it closes the menu at once, with no subtitle. The game clears it as each conversation opens.
            if (greetingIsGoodbye)
            {
                MenuTopicManager menu = gameTarget.MenuTopicManager;
                menu.ForceGoodbye = true;
            }
            if (greetingCallback != null && greetedSpeakerId.FormOrNull is { } greetedSpeaker)
            {
                RunGreetingCallbackAsync(greetedSpeaker).LogFault(log);
            }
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
                    playerTopic.SetReply(CreateReply(topic, actor.Value));
                }
            }
            // Recomputed on each frame of the conversation, so the goodbye can depend on a topic chosen in it.
            SetGoodbye(currentSpeakerId, shownInConversation || startingTopics.Count == 0 ? actor : null);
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
        (IReadOnlyList<DialogueTopic> topics, bool resumed) = actor != null ? Open(actor.Value) : ([], false);
        if (!IsShown(topics, actor) || resumed != showsChoices)
        {
            ShowTopics(topics, resumed);
        }
        // A branch with no starting topics greets and says goodbye whenever it is shown.
        bool shown = shownTopics.Count > 0 || startingTopics.Count == 0;
        if (computeGreeting != null)
        {
            // A conversation that resumes has no greeting, so the branch gives an empty one.
            IEnumerable<TopicResponse>? greeting = !shown || actor == null ? null : resumed ? [] : computeGreeting(actor.Value);
            if (greeting != null)
            {
                Action<FormId<Actor>>? begun = resumed ? null : addGreetedSpeaker;
                voiceSilencer.SetGreeting(currentSpeakerId, this, rank, [.. greeting.SelectMany(response => voices.ToReplyResponses(response, actor))], begun);
            }
            else
            {
                voiceSilencer.RemoveGreeting(currentSpeakerId, this);
            }
        }
        SetGoodbye(currentSpeakerId, shown ? actor : null);
    }

    // Awaited in an async method, so that an exception the callback throws before it returns a task is logged as well.
    private async Task RunGreetingCallbackAsync(Actor speaker) => await greetingCallback!(new DialogueGreetingContext(speaker, session.NewGameOrSaveLoading));

    private void SetGoodbye(FormId<Actor> speakerId, Actor? actor)
    {
        if (computeGoodbye == null)
        {
            return;
        }
        if (actor != null && computeGoodbye(actor.Value) is { } goodbye)
        {
            voiceSilencer.SetGoodbye(speakerId, this, rank, [.. goodbye.SelectMany(response => voices.ToReplyResponses(response, actor))]);
        }
        else
        {
            voiceSilencer.RemoveGoodbye(speakerId, this);
        }
    }

    private (IReadOnlyList<DialogueTopic> Topics, bool Resumed) Open(Actor actor) =>
        DialogueBranchRules.Open(startingTopics, resumePoint is { } point && point.SpeakerId == actor.FormId ? point.Topic : null, actor, topic => IsSaid(topic, actor));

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
                playerTopics[i].SetReply(CreateReply(topic, speakerActor));
                playerTopics[i].IsSaid = saidTexts.Contains(GetSaidKey(speakerActor, text));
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

    private Reply CreateReply(DialogueTopic topic, Actor speaker) => new([.. topic.GetResponses(speaker).SelectMany(response => voices.ToReplyResponses(response, speaker))], topic.IsGoodbye);

    private async Task ChooseAsync(PlayerTopicSelectedEventArgs args)
    {
        if (!choices.TryGetValue((args.Topic, args.Text), out DialogueTopic? chosenTopic))
        {
            return;
        }
        Actor actor = speakerId?.FormOrNull ?? throw new InvalidOperationException($"The speaker of the dialogue topic \"{args.Text}\" no longer exists.");
        goodbyeChosen = chosenTopic.IsGoodbye;
        chosenTopics.Add(chosenTopic);
        resumePoint = resumes && !chosenTopic.IsGoodbye ? (actor.FormId, chosenTopic) : null;
        var context = new DialogueTopicContext(chosenTopic, actor, session.NewGameOrSaveLoading);
        // A topic is recorded by the text it showed, since a computed text can change between showing it and choosing it.
        (IReadOnlyList<DialogueTopic> next, bool areChoices, Task beginTask) = DialogueBranchRules.Choose(chosenTopic, startingTopics, context, topic => IsSaid(topic, actor), _ => saidTexts.Add(GetSaidKey(actor, args.Text)));
        ShowTopics(next, areChoices);
        await beginTask;
        if (chosenTopic.EndCallback != null)
        {
            await args.ReplyEndTask;
            await chosenTopic.EndCallback(context);
        }
    }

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
        greetedSpeakerIds.Clear();
        chosenTopics.Clear();
        shownTopics.Clear();
        showsChoices = false;
        choices.Clear();
        UpdateHiding();
    }

    private bool IsSaid(DialogueTopic topic, Actor speaker) => saidTexts.Contains(GetSaidKey(speaker, topic.GetText(speaker)));

    private static string GetSaidKey(Actor speaker, string text) => $"{speaker.FormId.Value:X8} {text}";
}
