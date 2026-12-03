using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class DialogueBranchFactory(PlayerTopicFactory topicFactory, VoiceSilencer voiceSilencer, TopicHider topicHider, IGameEvents events, IGameSession session, GameTarget gameTarget, IPerPluginSavedState savedState, ILog log, PluginVoices voices) : IDialogueBranchFactory
{
    private const string keyPrefix = "SkyrimForge.DialogueBranch.";

    private readonly HashSet<string> keys = new(StringComparer.Ordinal);

    public IDialogueBranch Create(string key, DialogueTopic startingTopic, Func<Actor, IEnumerable<TopicResponse>?>? greeting = null, Func<Actor, IEnumerable<TopicResponse>?>? goodbye = null, bool resumes = false, FormId<Quest>? questId = null,
        Func<DialogueGreetingContext, Task>? greetingCallback = null, int priority = 0, bool greetingIsGoodbye = false)
    {
        ArgumentNullException.ThrowIfNull(startingTopic);
        return Create(key, [startingTopic], greeting, goodbye, resumes, questId, greetingCallback, priority, greetingIsGoodbye);
    }

    public IDialogueBranch Create(string key, IEnumerable<DialogueTopic> startingTopics, Func<Actor, IEnumerable<TopicResponse>?>? greeting = null, Func<Actor, IEnumerable<TopicResponse>?>? goodbye = null, bool resumes = false, FormId<Quest>? questId = null,
        Func<DialogueGreetingContext, Task>? greetingCallback = null, int priority = 0, bool greetingIsGoodbye = false)
    {
        // The Creation Kit's default topic priority is 50. Goodbye topics are given priorities below it and other topics priorities above it.
        const int maxShownTopics = 50;
        const byte topPriority = 100;
        const byte topGoodbyePriority = 49;
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(startingTopics);
        DialogueTopic[] topics = [.. startingTopics];
        if (topics.Length == 0 && greeting == null && goodbye == null)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" is given no starting topic, greeting, or goodbye.", nameof(startingTopics));
        }
        if (greetingCallback != null && greeting == null)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" is given a greeting callback with no greeting.", nameof(greetingCallback));
        }
        if (greetingIsGoodbye && greeting == null)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" is given greetingIsGoodbye with no greeting.", nameof(greetingIsGoodbye));
        }
        (int otherCount, int goodbyeCount) = DialogueBranchRules.CountMaxShownTopics(topics);
        if (otherCount > maxShownTopics || goodbyeCount > maxShownTopics)
        {
            throw new ArgumentException($"The dialogue branch \"{key}\" shows {otherCount} topics and {goodbyeCount} goodbye topics at once. The limit for each is {maxShownTopics}.",
                nameof(startingTopics));
        }
        // Checked now, so a missing voice file throws as the plugin starts.
        IReadOnlyList<DialogueTopic> reachableTopics = DialogueBranchRules.GetReachableTopics(topics);
        foreach (TopicResponse response in reachableTopics.SelectMany(topic => topic.FixedResponses))
        {
            voices.CheckPluginVoiceFile(response);
        }
        if (!keys.Add(key))
        {
            throw new ArgumentException($"This plugin already created a dialogue branch with the key \"{key}\".", nameof(key));
        }
        foreach (DialogueTopic topic in reachableTopics)
        {
            topic.MakeChoicesReadOnly();
        }
        PlayerTopic[] otherTopics = [.. Enumerable.Range(0, otherCount).Select(i => topicFactory.Create((byte)(topPriority - i), questId))];
        PlayerTopic[] goodbyeTopics = [.. Enumerable.Range(0, goodbyeCount).Select(i => topicFactory.Create((byte)(topGoodbyePriority - i), questId))];
        var saidStringSet = savedState.GetStringSet($"{keyPrefix}{key}.said");
        return new DialogueBranch(saidStringSet, topics, greeting, goodbye, greetingCallback, priority, greetingIsGoodbye, resumes, otherTopics, goodbyeTopics, voices, voiceSilencer, topicHider, events, session, gameTarget, log);
    }
}
