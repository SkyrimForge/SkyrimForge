using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

internal static class DialogueBranchRules
{
    internal static (IReadOnlyList<DialogueTopic> Topics, bool AreChoices) Open(IReadOnlyList<DialogueTopic> startingTopics, IReadOnlyList<DialogueTopic>? choices, Actor speaker,
        Func<DialogueTopic, bool> isSaid, Func<DialogueTopic, int, bool> isLineSaid) =>
        choices != null && GetShowableTopics(choices, speaker, isSaid, isLineSaid) is { Count: > 0 } shownChoices ? (shownChoices, true) : (GetShowableTopics(startingTopics, speaker, isSaid, isLineSaid), false);

    internal static (IReadOnlyList<DialogueTopic> Next, bool AreChoices, Task BeginTask) Choose(DialogueTopic chosenTopic, DialogueLine? chosenLine, IReadOnlyList<DialogueTopic> startingTopics,
        DialogueTopicContext context, Func<DialogueTopic, bool> isSaid, Func<DialogueTopic, int, bool> isLineSaid, Action<DialogueTopic> markSaid)
    {
        markSaid(chosenTopic);
        Task beginTask = RunCallbacks(chosenTopic.BeginCallback, chosenLine?.BeginCallback, context);
        if (EndsConversation(chosenTopic, chosenLine))
        {
            return ([], false, beginTask);
        }
        (IReadOnlyList<DialogueTopic> next, bool areChoices) = Open(startingTopics, GetChoices(chosenTopic, chosenLine), context.Speaker, isSaid, isLineSaid);
        return (next, areChoices, beginTask);
    }

    internal static bool EndsConversation(DialogueTopic topic, DialogueLine? line) => topic.IsGoodbye || line?.IsGoodbye == true;

    internal static IReadOnlyList<DialogueTopic> GetChoices(DialogueTopic topic, DialogueLine? line) => [.. line?.Choices ?? [], .. topic.Choices];

    internal static Task RunCallbacks(Func<DialogueTopicContext, Task>? topicCallback, Func<DialogueLineContext, Task>? lineCallback, DialogueTopicContext context)
    {
        Task topicTask = topicCallback?.Invoke(context) ?? Task.CompletedTask;
        return lineCallback == null ? topicTask : Task.WhenAll(topicTask, lineCallback(new DialogueLineContext(context.Speaker, context.NewGameOrSaveLoading)));
    }

    // Returns the index of the line the speaker says, or -1. keptIndex, an earlier random choice, is returned while it is in the random group.
    // The random group and saidThisRound follow the function at 0x3E82F0 in SkyrimSE.exe 1.6.1170, which chooses among a topic's infos.
    // For a Do All Before Repeating topic, it clears flag bit 15 of the random infos once all that pass have it.
    internal static int ChooseLine(IReadOnlyList<DialogueLine> lines, Actor speaker, Func<int, bool> isSaid, int keptIndex, Func<int, int> random, ISet<int>? saidThisRound = null)
    {
        List<int>? randomIndexes = null;
        for (int i = 0; i < lines.Count; i++)
        {
            DialogueLine line = lines[i];
            if ((line.IsSaidOnce && isSaid(i)) || !(line.Condition?.Invoke(speaker) ?? true))
            {
                continue;
            }
            if (!line.IsRandom)
            {
                if (randomIndexes == null)
                {
                    return i;
                }
                break;
            }
            (randomIndexes ??= []).Add(i);
            if (line.IsRandomEnd)
            {
                break;
            }
        }
        if (randomIndexes == null)
        {
            return -1;
        }
        if (saidThisRound != null && !randomIndexes.TrueForAll(saidThisRound.Contains))
        {
            randomIndexes.RemoveAll(saidThisRound.Contains);
        }
        else
        {
            saidThisRound?.ExceptWith(randomIndexes);
        }
        return randomIndexes.Contains(keptIndex) ? keptIndex : randomIndexes[random(randomIndexes.Count)];
    }

    internal static IReadOnlyList<DialogueTopic> GetReachableTopics(IEnumerable<DialogueTopic> startingTopics)
    {
        var reachedTopics = new HashSet<DialogueTopic>();
        var pendingTopics = new Queue<DialogueTopic>(startingTopics);
        var orderedTopics = new List<DialogueTopic>();
        while (pendingTopics.TryDequeue(out DialogueTopic? topic))
        {
            if (reachedTopics.Add(topic))
            {
                orderedTopics.Add(topic);
                foreach (DialogueTopic choice in topic.Lines.SelectMany(line => line.Choices).Concat(topic.Choices))
                {
                    pendingTopics.Enqueue(choice);
                }
            }
        }
        return orderedTopics;
    }

    // Each listing the branch can show: its starting topics, a greeting's choices, and the choices that follow each topic, by each of its lines.
    internal static (int OtherCount, int GoodbyeCount) CountMaxShownTopics(IEnumerable<DialogueTopic> reachableTopics, IReadOnlyList<DialogueTopic> startingTopics,
        IReadOnlyList<DialogueLine> greetingLines) =>
        reachableTopics
        .SelectMany(topic => topic.Lines.Select(line => GetChoices(topic, line)))
        .Concat(greetingLines.Select(line => line.Choices.ToArray()))
        .Append(startingTopics)
        .Aggregate((OtherCount: 0, GoodbyeCount: 0), (maximum, listing) => (Math.Max(maximum.OtherCount, listing.Count(topic => !topic.IsGoodbye)), Math.Max(maximum.GoodbyeCount, listing.Count(topic => topic.IsGoodbye))));

    internal static IReadOnlyList<DialogueTopic> GetShowableTopics(IEnumerable<DialogueTopic> topics, Actor speaker, Func<DialogueTopic, bool> isSaid, Func<DialogueTopic, int, bool> isLineSaid) =>
        [.. topics.Where(topic => !(topic.IsSaidOnce && isSaid(topic)) && (topic.Condition?.Invoke(speaker) ?? true)
            && ChooseLine(topic.Lines, speaker, i => isLineSaid(topic, i), -1, _ => 0) >= 0)];
}
