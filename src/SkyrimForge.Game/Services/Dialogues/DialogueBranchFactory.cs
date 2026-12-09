using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

internal sealed class DialogueBranchFactory(PlayerTopicFactory topicFactory, VoiceSilencer voiceSilencer, TopicHider topicHider, ActorExchanges exchanges, ObjectReferenceSpeech speech,
    ITimekeeper timekeeper, IGameEvents events, IGameSession session, GameTarget gameTarget, IPerPluginSavedState savedState, ILog log, PluginVoices? voices) : IDialogueBranchFactory
{
    private const string keyPrefix = "SkyrimForge.DialogueBranch.";

    private readonly HashSet<string> keys = new(StringComparer.Ordinal);

    // Each null but voices is read only by a handler of a game event or by a call that takes an actor. Without the game no event is raised and no actor exists.
    internal static DialogueBranchFactory CreateWithoutGame()
    {
        IGameEvents events = EmptyGameEvents.Create();
        var topicFactory = new PlayerTopicFactory(gameTarget: null!, events, timekeeper: null!, unvoicedSpeech: null!, voiceSilencer: null!, topicHider: null!, defaultQuest: null!, log: null!);
        return new DialogueBranchFactory(
            topicFactory,
            voiceSilencer: null!,
            topicHider: null!,
            exchanges: null!,
            speech: null!,
            timekeeper: null!,
            events,
            session: null!,
            gameTarget: null!,
            IPerPluginSavedState.CreateWithoutGame(),
            log: null!,
            voices: null); // Null since PluginVoices reads the game's Data folder.
    }

    public IDialogueBranch Create(string key, DialogueTopic startingTopic, IEnumerable<DialogueLine>? greeting = null, IEnumerable<DialogueLine>? goodbye = null,
        bool greetingSaysAllBeforeRepeating = false, bool goodbyeSaysAllBeforeRepeating = false, bool resumes = false, FormId<Quest>? questId = null, int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(startingTopic);
        return Create(key, [startingTopic], greeting, goodbye, greetingSaysAllBeforeRepeating, goodbyeSaysAllBeforeRepeating, resumes, questId, priority);
    }

    public IDialogueBranch Create(string key, IEnumerable<DialogueTopic> startingTopics, IEnumerable<DialogueLine>? greeting = null, IEnumerable<DialogueLine>? goodbye = null,
        bool greetingSaysAllBeforeRepeating = false, bool goodbyeSaysAllBeforeRepeating = false, bool resumes = false, FormId<Quest>? questId = null, int priority = 0)
    {
        // The Creation Kit's default topic priority is 50. Goodbye topics are given priorities below it and other topics priorities above it.
        const int maxShownTopics = 50;
        const byte topPriority = 100;
        const byte topGoodbyePriority = 49;
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(startingTopics);
        DialogueTopic[] topics = [.. startingTopics];
        DialogueLine[] greetingLines = [.. greeting ?? []];
        DialogueLine[] goodbyeLines = [.. goodbye ?? []];
        if (topics.Length == 0 && greetingLines.Length == 0 && goodbyeLines.Length == 0)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" is given no starting topic, greeting, or goodbye.", nameof(startingTopics));
        }
        if (goodbyeLines.Any(line => line.IsGoodbye || line.Choices.Count > 0))
        {
            throw new ArgumentException($"A goodbye line of the dialogue branch \"{key}\" has IsGoodbye or choices, which a goodbye cannot have.", nameof(goodbye));
        }
        IReadOnlyList<DialogueTopic> reachableTopics = DialogueBranchRules.GetReachableTopics(topics.Concat(greetingLines.SelectMany(line => line.Choices)));
        (int otherCount, int goodbyeCount) = DialogueBranchRules.CountMaxShownTopics(reachableTopics, topics, greetingLines);
        if (otherCount > maxShownTopics || goodbyeCount > maxShownTopics)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" shows {otherCount} topics and {goodbyeCount} goodbye topics at once. The limit for each is {maxShownTopics}.",
                nameof(startingTopics));
        }
        DialogueLine[] lines = [.. greetingLines, .. goodbyeLines, .. reachableTopics.SelectMany(topic => topic.Lines)];
        // Checked now, so a missing voice file throws as the plugin starts.
        foreach (TopicResponse response in lines.SelectMany(line => line.FixedResponses))
        {
            voices?.CheckPluginVoiceFile(response);
        }
        if (!keys.Add(key))
        {
            throw new ArgumentException($"This plugin already created a dialogue branch with the key \"{key}\".", nameof(key));
        }
        foreach (DialogueTopic topic in reachableTopics)
        {
            topic.MakeChoicesReadOnly();
        }
        foreach (DialogueLine line in lines)
        {
            line.MakeChoicesReadOnly();
        }
        PlayerTopic[] otherTopics = [.. Enumerable.Range(0, otherCount).Select(i => topicFactory.Create((byte)(topPriority - i), questId))];
        PlayerTopic[] goodbyeTopics = [.. Enumerable.Range(0, goodbyeCount).Select(i => topicFactory.Create((byte)(topGoodbyePriority - i), questId))];
        var saidStringSet = savedState.GetStringSet($"{keyPrefix}{key}.said");
        return new DialogueBranch(saidStringSet, topics, greetingLines, goodbyeLines, greetingSaysAllBeforeRepeating, goodbyeSaysAllBeforeRepeating, priority, resumes, otherTopics, goodbyeTopics, voices!, voiceSilencer, topicHider, exchanges, speech, timekeeper, events, session, gameTarget, log);
    }

    public Actor? GetExchangeListener(Actor speaker) => exchanges.GetListener(speaker);
}
