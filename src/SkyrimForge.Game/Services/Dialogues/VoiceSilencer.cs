using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using SkyrimForge.Hooks;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

// The game shows a response's text as a subtitle until its voice ends, and a created topic info otherwise plays the responses of the record it reuses.
internal sealed unsafe class VoiceSilencer(GameTarget gameTarget, IFrameworkFunctionHooks functionHooks, IGameEvents events, SubtitleSwitch subtitleSwitch, UnvoicedLipSync unvoicedLipSync, ILog log)
{
    private static VoiceSilencer? instance;
    private static nint originalUpdateInDialogue;
    private static delegate* unmanaged<nint, nint, nint, nint, nint, nint> originalDialogueItemConstructor;

    private readonly GameTarget gameTarget = gameTarget;
    private readonly ILog log = log;

    // A created form is never freed, so its address outlives a load. The game enters the replacements, which read this, from any thread.
    private readonly ConcurrentDictionary<nint, WrittenResponse[]> topicInfoAddressesToResponses = new();

    // The actors whose kIdle and kNoticeCorpse lines a playing scene silences. Only the game's thread writes a set, and the replacements read only the keys.
    // Cleared on a load or a new game, since a form ID the game assigns at runtime can identify another reference after a load.
    private readonly ConcurrentDictionary<FormId<Actor>, HashSet<object>> silencedRemarkers = new();

    // Highest rank first. Only the game's thread writes them, and it never modifies a stored array.
    private readonly ConcurrentDictionary<FormId<Actor>, OwnedResponses[]> goodbyes = new();
    private readonly ConcurrentDictionary<FormId<Actor>, OwnedResponses[]> greetings = new();

    private readonly ConcurrentDictionary<(FormId<Actor> Speaker, DIALOGUE_DATA.Subtype Subtype), OwnedResponses> replacedLines = new();

    // In the order made. Only the game's thread writes it, and it never modifies a stored array.
    // A load does not clear it, since a condition names its form by address, and the game frees no form loaded from a file.
    private volatile FormReplacedLine[] formReplacedLines = [];

    // Never freed, since another thread can be evaluating a condition as its replacement is restored. Only the game's thread reads or writes the dictionary.
    private readonly Dictionary<FormId<Form>, TESCondition> formConditions = [];

    // Lines written into dialogue items built outside a conversation, until the game raises kTopicBegin for their info.
    private readonly ConcurrentDictionary<(FormId<Actor> Speaker, FormId<TopicInfo> Info), (WrittenResponse[] Responses, Action<FormId<Actor>, FormId<TopicInfo>>? Begun)> pendingLines = new();

    // The responses of the added line the game chose for a speaker and a topic info of AddedDialogueLines,
    // written into each dialogue item built for them until the next choice for them replaces them.
    private readonly ConcurrentDictionary<(FormId<Actor> Speaker, FormId<TopicInfo> Info), (WrittenResponse[] Responses, Action<FormId<Actor>, FormId<TopicInfo>>? Begun)> chosenLines = new();

    internal void Install()
    {
        events.OnNewGameOrSaveLoading.Subscribe(_ => ClearSessionState());
        // A topic event arrives on a worker thread, which BeginLine's callees allow. UnvoicedLipSync.Begin moves to the game's thread, and SubtitleSwitch.BeginLine takes a lock.
        // Both end the line on the matching kTopicEnd event.
        events.OnTopicInfo.Subscribe(args =>
        {
            if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicBegin && (FormId<TopicInfo>?)args.TopicInfoFormID is { } infoId && args.SpeakerReference?.AsActor() is { } speaker
                && pendingLines.TryRemove((speaker.FormId, infoId), out var pendingLine))
            {
                BeginLine(speaker.FormId, infoId, pendingLine.Responses, false);
                pendingLine.Begun?.Invoke(speaker.FormId, infoId);
            }
        });
        unvoicedLipSync.Install();
        try
        {
            SilentVoices.Write();
            instance = this;
            delegate* unmanaged[Thiscall]<Actor, DialogueResponse, byte, byte> replacement = &OnUpdateInDialogue;
            originalUpdateInDialogue = functionHooks.ReplaceVirtualFunction("Character", "UpdateInDialogue", (nint)replacement);
            delegate* unmanaged<nint, nint, nint, nint, nint, nint> constructorReplacement = &OnDialogueItemConstructed;
            originalDialogueItemConstructor = (delegate* unmanaged<nint, nint, nint, nint, nint, nint>)functionHooks.DetourFunction(GameFunction.DialogueItem__Ctor,
                (nint)constructorReplacement);
            // topicInfoAddressesToResponses is keyed by the address of a created topic info, which TopicInfoClearHook stops the game from deleting.
            TopicInfoClearHook.Install(functionHooks);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            log.Write($"{nameof(VoiceSilencer)}.{nameof(Install)} failed: {ex.Message}");
        }
    }

    // A reply with no responses is silenced only on the default record, whose own voice is audible.
    internal void UpdateResponses(TopicInfo info, IReadOnlyList<ReplyResponse> responses, bool isDefaultRecord)
    {
        subtitleSwitch.FindSettings();
        WrittenResponse[] writtenResponses = responses.Count > 0 ? ToWrittenResponses(responses) : isDefaultRecord ? [new WrittenResponse("", SilentVoices.BriefSilencePath, null, false, ResponseEmotion.Default, null, null)] : [];
        if (writtenResponses.Length > 0)
        {
            topicInfoAddressesToResponses[info.Address] = writtenResponses;
        }
        else
        {
            topicInfoAddressesToResponses.TryRemove(info.Address, out _);
        }
    }

    /// <summary>Builds the dialogue item the game builds for <paramref name="info"/> said by <paramref name="speaker"/>, without this class's responses.</summary>
    /// <remarks>Delete the item afterward.</remarks>
    internal static DialogueItem BuildOriginalDialogueItem(TopicInfo info, Actor speaker)
    {
        // The size CommonLib asserts for DialogueItem.
        const int dialogueItemSize = 0x48;
        if (originalDialogueItemConstructor == null || instance == null)
        {
            // With no detour installed, GetDialogueData calls the game's constructor unchanged.
            return info.GetDialogueData(speaker);
        }
        // The game's constructor is called directly, bypassing the detour, on memory from the game's heap, which DialogueItem.Delete frees.
        nint item = GameHeap.AllocateZeroed(instance.gameTarget, dialogueItemSize);
        Topic? topic = info.ParentTopic;
        originalDialogueItemConstructor(item, topic?.OwnerQuest?.Address ?? 0, topic?.Address ?? 0, info.Address, speaker.Address);
        return DialogueItem.FromAddress(item);
    }

    internal void SilenceRemarks(FormId<Actor> actorId, object owner) => silencedRemarkers.GetOrAdd(actorId, _ => []).Add(owner);

    internal void RestoreRemarks(FormId<Actor> actorId, object owner) => RemoveOwner(silencedRemarkers, actorId, owner);

    internal void SetGreeting(FormId<Actor> actorId, object owner, (int Priority, long Created) rank, IReadOnlyList<ReplyResponse> responses, Action<FormId<Actor>, FormId<TopicInfo>>? begun) =>
        SetRankedResponses(greetings, actorId, new OwnedResponses(owner, ToWrittenResponses(responses), begun, rank));

    internal void RemoveGreeting(FormId<Actor> actorId, object owner) => RemoveRankedResponses(greetings, actorId, owner);

    // Only the first greeting is written.
    internal bool IsFirstGreeting(FormId<Actor> actorId, object owner) => FindFirst(greetings, actorId)?.Owner == owner;

    internal void SetGoodbye(FormId<Actor> actorId, object owner, (int Priority, long Created) rank, IReadOnlyList<ReplyResponse> responses, Action<FormId<Actor>, FormId<TopicInfo>>? begun) =>
        SetRankedResponses(goodbyes, actorId, new OwnedResponses(owner, ToWrittenResponses(responses), begun, rank));

    internal void RemoveGoodbye(FormId<Actor> actorId, object owner) => RemoveRankedResponses(goodbyes, actorId, owner);

    internal void SetReplacedLine(FormId<Actor> actorId, DIALOGUE_DATA.Subtype subtype, object owner, IReadOnlyList<ReplyResponse> responses, Action<FormId<Actor>, FormId<TopicInfo>>? begun)
    {
        subtitleSwitch.FindSettings();
        replacedLines[(actorId, subtype)] = new OwnedResponses(owner, ToWrittenResponses(responses), begun);
    }

    internal void RemoveReplacedLine(FormId<Actor> actorId, DIALOGUE_DATA.Subtype subtype, object owner)
    {
        if (replacedLines.TryGetValue((actorId, subtype), out OwnedResponses? replacedLine) && replacedLine.Owner == owner)
        {
            replacedLines.TryRemove(KeyValuePair.Create((actorId, subtype), replacedLine));
        }
    }

    // function is the condition function that matches an actor to the form, such as kGetIsRace for a race.
    internal void SetFormReplacedLine(FUNCTION_DATA.FunctionID function, Form form, DIALOGUE_DATA.Subtype subtype, object owner, IReadOnlyList<ReplyResponse> responses,
        Action<FormId<Actor>, FormId<TopicInfo>>? begun)
    {
        subtitleSwitch.FindSettings();
        if (!formConditions.TryGetValue(form.FormId, out TESCondition condition))
        {
            condition = TESCondition.New();
            condition.Head = RuntimeConditions.Create(function, form.Address);
            formConditions[form.FormId] = condition;
        }
        FormReplacedLine line = new(form.FormId, subtype, condition, new OwnedResponses(owner, ToWrittenResponses(responses), begun));
        FormReplacedLine[] current = formReplacedLines;
        formReplacedLines = current.Any(line.Replaces) ? [.. current.Select(entry => line.Replaces(entry) ? line : entry)] : [.. current, line];
    }

    internal void RemoveFormReplacedLine(FormId<Form> formId, DIALOGUE_DATA.Subtype subtype, object owner) =>
        formReplacedLines = [.. formReplacedLines.Where(entry => entry.FormId != formId || entry.Subtype != subtype || entry.Line.Owner != owner)];

    internal void SetChosenLine(FormId<Actor> speakerId, FormId<TopicInfo> infoId, IReadOnlyList<ReplyResponse> responses, Action<FormId<Actor>, FormId<TopicInfo>>? begun) =>
        chosenLines[(speakerId, infoId)] = (ToWrittenResponses(responses), begun);

    // Whether a dialogue branch's goodbye, a replaced line, or a playing scene's silence applies to the speaker's lines of the subtype,
    // each of which takes precedence over an added line. A branch's greeting is said only in a conversation, where OnUpdateInDialogue writes it over an added line.
    internal bool PrecedesAddedLines(Actor speaker, DIALOGUE_DATA.Subtype subtype) =>
        (subtype is DIALOGUE_DATA.Subtype.kIdle or DIALOGUE_DATA.Subtype.kNoticeCorpse && silencedRemarkers.ContainsKey(speaker.FormId))
        || FindReplacement(speaker, subtype) != null;

    private static void RemoveOwner(ConcurrentDictionary<FormId<Actor>, HashSet<object>> ownersByActor, FormId<Actor> actorId, object owner)
    {
        if (ownersByActor.TryGetValue(actorId, out HashSet<object>? owners) && owners.Remove(owner) && owners.Count == 0)
        {
            ownersByActor.TryRemove(actorId, out _);
        }
    }

    private void SetRankedResponses(ConcurrentDictionary<FormId<Actor>, OwnedResponses[]> responsesByActor, FormId<Actor> actorId, OwnedResponses responses)
    {
        subtitleSwitch.FindSettings();
        responsesByActor.AddOrUpdate(actorId, _ => [responses],
            (_, current) => [.. current.Where(entry => entry.Owner != responses.Owner).Append(responses).OrderByDescending(entry => entry.Rank)]);
    }

    private static void RemoveRankedResponses(ConcurrentDictionary<FormId<Actor>, OwnedResponses[]> responsesByActor, FormId<Actor> actorId, object owner)
    {
        if (responsesByActor.TryGetValue(actorId, out OwnedResponses[]? current) && current.Any(entry => entry.Owner == owner))
        {
            OwnedResponses[] others = [.. current.Where(entry => entry.Owner != owner)];
            if (others.Length > 0)
            {
                responsesByActor[actorId] = others;
            }
            else
            {
                responsesByActor.TryRemove(actorId, out _);
            }
        }
    }

    // An entry is removed with its last responses, so a stored array is never empty.
    private static OwnedResponses? FindFirst(ConcurrentDictionary<FormId<Actor>, OwnedResponses[]> responsesByActor, FormId<Actor> actorId) =>
        responsesByActor.TryGetValue(actorId, out OwnedResponses[]? ranked) ? ranked[0] : null;


    private void ClearSessionState()
    {
        goodbyes.Clear();
        silencedRemarkers.Clear();
        greetings.Clear();
        replacedLines.Clear();
        pendingLines.Clear();
        chosenLines.Clear();
    }

    private static WrittenResponse[] ToWrittenResponses(IReadOnlyList<ReplyResponse> responses) => [.. responses.SelectMany(ToWrittenResponses)];

    // A silence's idles go in its first response only, because an idle of the first plays through the second.
    private static IEnumerable<WrittenResponse> ToWrittenResponses(ReplyResponse response)
    {
        Idle? speakerIdle = response.SpeakerIdleId?.FormOrNull;
        Idle? listenerIdle = response.ListenerIdleId?.FormOrNull;
        if (response.Silence is { } silence)
        {
            int count = TopicResponse.GetSilentResponseCount(silence);
            string voicePath = SilentVoices.GetPathForDuration(silence / count);
            return Enumerable.Range(0, count)
                .Select(i => new WrittenResponse(response.Text, voicePath, null, false, response.Emotion, i == 0 ? speakerIdle : null, i == 0 ? listenerIdle : null));
        }
        // The game plays a response's sound in place of its voice file.
        SoundDescriptor? sound = response.SoundId?.FormOrNull;
        return [new WrittenResponse(response.Text, response.VoicePath ?? SilentVoices.GetPathForText(response.Text), sound, response.VoicePath == null && sound == null, response.Emotion, speakerIdle, listenerIdle)];
    }

    // The game calls UpdateInDialogue once for each response an actor begins to say.
    // It builds the reply to a chosen topic, and a greeting that opens a conversation, as the menu's last selected dialogue, a copy of the record's responses.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvThiscall)])]
    private static byte OnUpdateInDialogue(Actor speaker, DialogueResponse response, byte unused)
    {
        try
        {
            // The game can pass no response.
            if (response.Exists
                && instance != null
                && (!instance.topicInfoAddressesToResponses.IsEmpty || !instance.greetings.IsEmpty || instance.HasReplacedLines || !instance.pendingLines.IsEmpty || !instance.chosenLines.IsEmpty)
                && instance.gameTarget.MenuTopicManager is { MenuOpen: true } menu
                && menu.Speaker?.Address == speaker.Address
                && menu.LastSelectedDialogue is { ParentTopicInfo: { } info } dialogue
                && dialogue.Responses.Get() is { Count: > 0 } responses
                && responses[0].Address == response.Address)
            {
                // An item built for this speaker and info outside a conversation, and never said, can leave an entry, which this line's kTopicBegin event would take as its own.
                instance.pendingLines.TryRemove((speaker.FormId, info.FormId), out _);
                bool isGreeting = info.ParentTopic?.Data.GetSubtype() == DIALOGUE_DATA.Subtype.kHello;
                // A dialogue branch's greeting takes precedence over an added or a replaced greeting,
                // so it is checked before the silent responses registered for an added greeting's info.
                if (isGreeting && FindFirst(instance.greetings, speaker.FormId) is { } branchGreeting)
                {
                    instance.Write(speaker, info, responses, dialogue.Responses.Add, branchGreeting.Responses, branchGreeting.Begun, true);
                    Silence(responses.Skip(branchGreeting.Responses.Length));
                }
                else if (instance.chosenLines.TryGetValue((speaker.FormId, info.FormId), out var chosenLine))
                {
                    instance.Write(speaker, info, responses, dialogue.Responses.Add, chosenLine.Responses, chosenLine.Begun, true);
                    Silence(responses.Skip(chosenLine.Responses.Length));
                }
                else if (instance.topicInfoAddressesToResponses.TryGetValue(info.Address, out WrittenResponse[]? writtenResponses))
                {
                    instance.Write(speaker, info, responses, dialogue.Responses.Add, writtenResponses, null, true);
                }
                else if (isGreeting && instance.FindReplacedLine(speaker, DIALOGUE_DATA.Subtype.kHello) is { } replacedGreeting)
                {
                    instance.Write(speaker, info, responses, dialogue.Responses.Add, replacedGreeting.Responses, replacedGreeting.Begun, true);
                    Silence(responses.Skip(replacedGreeting.Responses.Length));
                }
            }
        }
        catch (Exception ex)
        {
            instance?.log.Write($"Rewriting a reply or a greeting threw, so it plays as the game built it: {ex}");
        }
        return ((delegate* unmanaged[Thiscall]<Actor, DialogueResponse, byte, byte>)originalUpdateInDialogue)(speaker, response, unused);
    }

    // CommonLib declares the speaker as an Actor in one version and as a reference in another, so the speaker is cast to an actor.
    [UnmanagedCallersOnly]
    private static nint OnDialogueItemConstructed(nint item, nint quest, nint topic, nint info, nint speaker)
    {
        nint constructedItem = originalDialogueItemConstructor(item, quest, topic, info, speaker);
        try
        {
            // An earlier item for this speaker and info that the game did not say can leave an entry, which the kTopicBegin event of this item's line would take as its own.
            // If this item is rewritten, its own entry is added below.
            if (instance != null && !instance.pendingLines.IsEmpty && ObjectReference.OrNull(speaker)?.AsActor() is { } builtSpeaker && TopicInfo.OrNull(info) is { } builtInfo)
            {
                instance.pendingLines.TryRemove((builtSpeaker.FormId, builtInfo.FormId), out _);
            }
            if (instance != null
                && !instance.chosenLines.IsEmpty
                && ObjectReference.OrNull(speaker)?.AsActor() is { } chosenSpeaker
                && TopicInfo.OrNull(info) is { } chosenInfo
                && instance.chosenLines.TryGetValue((chosenSpeaker.FormId, chosenInfo.FormId), out var chosenLine)
                && DialogueItem.OrNull(item) is { } chosenItem
                && chosenItem.Responses.Get() is { Count: > 0 } chosenResponses)
            {
                instance.Write(chosenSpeaker, chosenInfo, chosenResponses, chosenItem.Responses.Add, chosenLine.Responses, chosenLine.Begun, false);
                Silence(chosenResponses.Skip(chosenLine.Responses.Length));
            }
            else if (instance != null
                && instance.topicInfoAddressesToResponses.TryGetValue(info, out WrittenResponse[]? writtenResponses)
                && DialogueItem.OrNull(item) is { } dialogueItem
                && dialogueItem.Responses.Get() is { Count: > 0 } responses
                && ObjectReference.OrNull(speaker)?.AsActor() is { } actor
                && TopicInfo.OrNull(info) is { } topicInfo)
            {
                instance.Write(actor, topicInfo, responses, dialogueItem.Responses.Add, writtenResponses, null, false);
            }
            // A playing scene's silence takes precedence over a replaced line.
            else if (instance != null
                && !instance.silencedRemarkers.IsEmpty
                && Topic.OrNull(topic)?.Data.GetSubtype() is DIALOGUE_DATA.Subtype.kIdle or DIALOGUE_DATA.Subtype.kNoticeCorpse
                && ObjectReference.OrNull(speaker)?.AsActor() is { } remarkSpeaker
                && instance.silencedRemarkers.ContainsKey(remarkSpeaker.FormId)
                && DialogueItem.OrNull(item)?.Responses.Get() is { } remarkResponses)
            {
                Silence(remarkResponses);
            }
            // Writes a plugin's replacement into a line said outside a conversation. The game builds a goodbye here once the dialogue menu has closed.
            else if (instance != null
                && (!instance.goodbyes.IsEmpty || instance.HasReplacedLines)
                && Topic.OrNull(topic)?.Data.GetSubtype() is { } subtype
                && ObjectReference.OrNull(speaker)?.AsActor() is { } lineSpeaker
                && instance.FindReplacement(lineSpeaker, subtype) is { } replacement
                && DialogueItem.OrNull(item) is { } lineItem
                && lineItem.Responses.Get() is { Count: > 0 } lineResponses
                && TopicInfo.OrNull(info) is { } lineInfo)
            {
                instance.Write(lineSpeaker, lineInfo, lineResponses, lineItem.Responses.Add, replacement.Responses, replacement.Begun, false);
                Silence(lineResponses.Skip(replacement.Responses.Length));
            }
        }
        catch (Exception ex)
        {
            instance?.log.Write($"Rewriting a dialogue item threw, so it plays as the game built it: {ex}");
        }
        return constructedItem;
    }

    // A dialogue branch's goodbye takes precedence over a replaced goodbye.
    private OwnedResponses? FindReplacement(Actor speaker, DIALOGUE_DATA.Subtype subtype) =>
        subtype == DIALOGUE_DATA.Subtype.kGoodBye && FindFirst(goodbyes, speaker.FormId) is { } goodbye ? goodbye : FindReplacedLine(speaker, subtype);

    private bool HasReplacedLines => !replacedLines.IsEmpty || formReplacedLines.Length > 0;

    // A replacement for the actor takes precedence over one for a form.
    // A form's condition is evaluated on the thread the game enters the replacements from,
    // as the game evaluates the conditions of a topic's infos on the thread that builds a dialogue item for the topic.
    private OwnedResponses? FindReplacedLine(Actor speaker, DIALOGUE_DATA.Subtype subtype) =>
        replacedLines.TryGetValue((speaker.FormId, subtype), out OwnedResponses? replacedLine) ? replacedLine
        : formReplacedLines.FirstOrDefault(entry => entry.Subtype == subtype && entry.Condition.IsTrue(speaker, null))?.Line;

    private void Write(Actor speaker, TopicInfo info, IReadOnlyList<DialogueResponse> responses, Action<DialogueResponse> append, WrittenResponse[] writtenResponses,
        Action<FormId<Actor>, FormId<TopicInfo>>? begun, bool inConversation)
    {
        foreach (var (i, writtenResponse) in writtenResponses.Index())
        {
            DialogueResponse dialogueResponse = i < responses.Count ? responses[i] : Append(append, responses[0]);
            dialogueResponse.Text = writtenResponse.Text;
            dialogueResponse.Voice = writtenResponse.Voice;
            dialogueResponse.VoiceSound = writtenResponse.Sound;
            dialogueResponse.AnimFaceArchType = writtenResponse.Emotion.Type;
            dialogueResponse.Percent = (ushort)writtenResponse.Emotion.Value;
            dialogueResponse.UseEmotion = writtenResponse.Emotion.Animated;
            dialogueResponse.SpeakerIdle = writtenResponse.SpeakerIdle;
            dialogueResponse.ListenIdle = writtenResponse.ListenerIdle;
        }
        if (inConversation)
        {
            BeginLine(speaker.FormId, info.FormId, writtenResponses, true);
            begun?.Invoke(speaker.FormId, info.FormId);
        }
        // A dialogue item built outside a conversation may never be spoken, so its line begins on the game's kTopicBegin event for that info.
        else if (begun != null || writtenResponses.Any(writtenResponse => writtenResponse.Unvoiced))
        {
            pendingLines[(speaker.FormId, info.FormId)] = (writtenResponses, begun);
        }
    }

    private void BeginLine(FormId<Actor> speakerId, FormId<TopicInfo> infoId, WrittenResponse[] writtenResponses, bool inConversation)
    {
        if (writtenResponses.Length > 0 && writtenResponses.All(writtenResponse => writtenResponse.Unvoiced))
        {
            unvoicedLipSync.Begin(speakerId, infoId, inConversation);
        }
        if (writtenResponses.Any(writtenResponse => writtenResponse.Unvoiced))
        {
            if (inConversation)
            {
                subtitleSwitch.EnableDialogueSubtitles();
            }
            else
            {
                subtitleSwitch.BeginLine(infoId);
            }
        }
    }

    private static void Silence(IEnumerable<DialogueResponse> responses)
    {
        foreach (DialogueResponse response in responses)
        {
            DialogueResponse silencedResponse = response;
            silencedResponse.Text = "";
            silencedResponse.Voice = SilentVoices.BriefSilencePath;
            silencedResponse.VoiceSound = null;
        }
    }

    // Allocated on the game's heap, since the game frees the responses of a reply and of a dialogue item.
    private DialogueResponse Append(Action<DialogueResponse> append, DialogueResponse source)
    {
        // The size CommonLib asserts for DialogueResponse.
        const int dialogueResponseSize = 0x40;
        DialogueResponse copy = DialogueResponse.FromAddress(GameHeap.AllocateZeroed(gameTarget, dialogueResponseSize));
        copy.Text = source.Text;
        copy.AnimFaceArchType = source.AnimFaceArchType;
        copy.Percent = source.Percent;
        copy.Voice = source.Voice;
        copy.SpeakerIdle = source.SpeakerIdle;
        copy.ListenIdle = source.ListenIdle;
        copy.VoiceSound = source.VoiceSound;
        copy.UseEmotion = source.UseEmotion;
        copy.SoundLip = source.SoundLip;
        append(copy);
        return copy;
    }

    // The idles and the sound are resolved when recorded, since the game enters the replacements from any thread and they look up no form.
    private readonly record struct WrittenResponse(string Text, string Voice, SoundDescriptor? Sound, bool Unvoiced, ResponseEmotion Emotion, Idle? SpeakerIdle, Idle? ListenerIdle);

    // Rank orders dialogue branches' greetings and goodbyes by priority, then by creation. A replaced line leaves it unused.
    // Begun is called from any thread as the speaker begins a line written with these responses.
    private sealed record OwnedResponses(object Owner, WrittenResponse[] Responses, Action<FormId<Actor>, FormId<TopicInfo>>? Begun, (int Priority, long Created) Rank = default);

    // Line replaces the lines of Subtype for every actor Condition is true for, which names the form FormId.
    private sealed record FormReplacedLine(FormId<Form> FormId, DIALOGUE_DATA.Subtype Subtype, TESCondition Condition, OwnedResponses Line)
    {
        internal bool Replaces(FormReplacedLine other) => other.FormId == FormId && other.Subtype == Subtype;
    }
}
