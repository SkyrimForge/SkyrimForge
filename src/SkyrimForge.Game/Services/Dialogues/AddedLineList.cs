using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

// The lines a plugin added for a subtype with IDialogueLineReplacer.Add. The game chooses among them on its worker threads, concurrently for multiple speakers.
internal sealed class AddedLineList : ISubscription
{
    private readonly string key;
    private readonly IReadOnlyList<DialogueLine> lines;
    private readonly bool saysAllBeforeRepeating;
    private readonly ISavedStateStringSet saidTexts;
    private readonly PluginVoices voices;
    private readonly Func<FormId<Actor>, FormId<TopicInfo>, Task> waitForEnd;
    private readonly Action<AddedLineList> remove;
    private readonly ITimekeeper timekeeper;
    private readonly IGameSession session;
    private readonly ILog log;
    private readonly Lock roundLock;

    // The indexes of the lines said that ChooseLine has not yet removed, if saysAllBeforeRepeating is true.
    private readonly HashSet<int> saidThisRound;

    private int unsubscribed;

    /// <summary>
    /// <paramref name="waitForEnd"/> returns a task that completes as the speaker's line of the topic info ends.
    /// <paramref name="remove"/> removes the list from those the game chooses among.
    /// </summary>
    internal AddedLineList(string key, DIALOGUE_DATA.Subtype subtype, IReadOnlyList<DialogueLine> lines, bool saysAllBeforeRepeating, ISavedStateStringSet saidTexts, PluginVoices voices,
        Func<FormId<Actor>, FormId<TopicInfo>, Task> waitForEnd, Action<AddedLineList> remove, ITimekeeper timekeeper, IGameSession session, ILog log)
    {
        this.key = key;
        Subtype = subtype;
        this.lines = lines;
        this.saysAllBeforeRepeating = saysAllBeforeRepeating;
        this.saidTexts = saidTexts;
        this.voices = voices;
        this.waitForEnd = waitForEnd;
        this.remove = remove;
        this.timekeeper = timekeeper;
        this.session = session;
        this.log = log;
        roundLock = new Lock();
        saidThisRound = [];
    }

    internal DIALOGUE_DATA.Subtype Subtype { get; }

    public void Unsubscribe()
    {
        if (Interlocked.Exchange(ref unsubscribed, 1) == 0)
        {
            remove(this);
        }
    }

    // Returns the responses of the line the speaker says, and the action to call as the speaker begins it, or null if no line passes.
    // An exception thrown as the line is chosen, such as by a line's condition or response function, is logged, and the list is removed.
    internal (IReadOnlyList<ReplyResponse> Responses, Action<FormId<Actor>, FormId<TopicInfo>> Begun)? Choose(Actor speaker)
    {
        try
        {
            // The conditions are evaluated outside the lock, on a copy, and only the indexes ChooseLine removes from the copy are removed, since a line can begin meanwhile.
            int[] before = [];
            HashSet<int>? said = null;
            if (saysAllBeforeRepeating)
            {
                lock (roundLock)
                {
                    before = [.. saidThisRound];
                }
                said = [.. before];
            }
            int index = DialogueBranchRules.ChooseLine(lines, speaker, i => saidTexts.Contains(GetSaidKey(i)), -1, Random.Shared.Next, said);
            if (said != null && said.Count < before.Length)
            {
                lock (roundLock)
                {
                    saidThisRound.ExceptWith(before.Where(i => !said.Contains(i)));
                }
            }
            if (index < 0)
            {
                return null;
            }
            IReadOnlyList<TopicResponse> responses = lines[index].GetResponses(speaker);
            // Resolving a response from FromInfo would build a dialogue item and search the game's file system for each new speaker, on this worker thread.
            if (responses.Any(response => response.InfoId != null))
            {
                throw new InvalidOperationException("The line chosen returned a response from TopicResponse.FromInfo, which an added line cannot have.");
            }
            return (voices.ToReplyResponses(responses, null), (speakerId, infoId) => Begin(index, speakerId, infoId));
        }
        catch (Exception ex)
        {
            log.Write($"A line added with the key \"{key}\" threw as the game chose a line of {Subtype}, so the lines added with the key are removed: {ex}");
            Unsubscribe();
            return null;
        }
    }

    // Searches the game's file system, documented as called on the game's thread, for the voice files of the fixed responses from FromVoicePath,
    // so the worker threads find each among the files already found. The file of a response that a function returns is searched for on the worker thread.
    internal void FindGameVoiceFiles()
    {
        foreach (TopicResponse response in lines.SelectMany(line => line.FixedResponses))
        {
            voices.CheckGameVoiceFile(response);
        }
    }

    // For lines added before the game's data loaded, when the game's file system could not yet be searched.
    internal void FindGameVoiceFilesOrRemove()
    {
        try
        {
            FindGameVoiceFiles();
        }
        catch (FileNotFoundException ex)
        {
            log.Write($"A voice file of a line added with the key \"{key}\" was not found, so the lines added with the key are removed: {ex.Message}");
            Unsubscribe();
        }
    }

    internal void ClearRound()
    {
        lock (roundLock)
        {
            saidThisRound.Clear();
        }
    }

    // Called on the thread of the line's kTopicBegin event, or of UpdateInDialogue for a line said in a conversation.
    private void Begin(int index, FormId<Actor> speakerId, FormId<TopicInfo> infoId)
    {
        // A line chosen before the subscription ended can begin after it.
        if (Volatile.Read(ref unsubscribed) != 0)
        {
            return;
        }
        DialogueLine line = lines[index];
        if (line.IsSaidOnce)
        {
            saidTexts.Add(GetSaidKey(index));
        }
        if (saysAllBeforeRepeating)
        {
            lock (roundLock)
            {
                saidThisRound.Add(index);
            }
        }
        Task? endTask = line.EndCallback != null ? waitForEnd(speakerId, infoId) : null;
        if (line.BeginCallback != null || endTask != null)
        {
            RunCallbacksAsync(line, speakerId, endTask).LogFault(log);
        }
    }

    // Awaited in an async method, so that an exception a callback throws before it returns a task is logged as well. endTask is null for a line with no end callback.
    private async Task RunCallbacksAsync(DialogueLine line, FormId<Actor> speakerId, Task? endTask)
    {
        await timekeeper.WaitForGameThreadAsync();
        if (speakerId.FormOrNull is not { } speaker)
        {
            return;
        }
        var context = new DialogueLineContext(speaker, session.NewGameOrSaveLoading);
        if (line.BeginCallback != null)
        {
            await line.BeginCallback(context);
        }
        if (endTask != null)
        {
            await endTask;
            // The task completes on the thread of a kTopicBegin or kTopicEnd event, or of UpdateInDialogue.
            await timekeeper.WaitForGameThreadAsync();
            await line.EndCallback!(context);
        }
    }

    private static string GetSaidKey(int index) => $"line {index}";
}
