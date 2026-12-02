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

    // Only the game's thread writes a set, and the replacements read only the keys.
    // Cleared on a load or a new game, since a form ID the game assigns at runtime can identify another reference after a load.
    private readonly ConcurrentDictionary<FormId<Actor>, HashSet<object>> silencedGreeters = new();

    // Remarks are idle chatter and corpse notices.
    private readonly ConcurrentDictionary<FormId<Actor>, HashSet<object>> silencedRemarkers = new();

    private readonly ConcurrentDictionary<FormId<Actor>, OwnedResponses> goodbyes = new();

    private readonly ConcurrentDictionary<FormId<Actor>, OwnedResponses> greetings = new();

    // The responses written into a dialogue item built outside a conversation, by speaker and topic info, until the game raises kTopicBegin for that info.
    private readonly ConcurrentDictionary<(FormId<Actor> Speaker, FormId<TopicInfo> Info), WrittenResponse[]> pendingLines = new();

    internal void Install()
    {
        events.OnNewGameOrSaveLoading.Subscribe(_ => ClearSessionState());
        // A topic event arrives on a worker thread, which BeginLine's callees allow. UnvoicedLipSync.Begin moves to the game's thread, and SubtitleSwitch.BeginLine takes a lock.
        // Both end the line on the matching kTopicEnd event.
        events.OnTopicInfo.Subscribe(args =>
        {
            if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicBegin && (FormId<TopicInfo>?)args.TopicInfoFormID is { } infoId && args.SpeakerReference?.AsActor() is { } speaker
                && pendingLines.TryRemove((speaker.FormId, infoId), out WrittenResponse[]? writtenResponses))
            {
                BeginLine(speaker.FormId, infoId, writtenResponses, false);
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
        WrittenResponse[] writtenResponses = responses.Count > 0 ? ToWrittenResponses(responses) : isDefaultRecord ? [new WrittenResponse("", SilentVoices.BriefSilencePath, false, ResponseEmotion.Default, null, null)] : [];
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

    internal void SilenceGreetings(FormId<Actor> actorId, object owner) => silencedGreeters.GetOrAdd(actorId, _ => []).Add(owner);

    internal void RestoreGreetings(FormId<Actor> actorId, object owner) => RemoveOwner(silencedGreeters, actorId, owner);

    internal void SilenceRemarks(FormId<Actor> actorId, object owner) => silencedRemarkers.GetOrAdd(actorId, _ => []).Add(owner);

    internal void RestoreRemarks(FormId<Actor> actorId, object owner) => RemoveOwner(silencedRemarkers, actorId, owner);

    // written is called with the speaker's ID once the responses are written into a conversation's greeting, on the thread the game writes it from.
    internal void SetGreeting(FormId<Actor> actorId, object owner, IReadOnlyList<ReplyResponse> responses, Action<FormId<Actor>>? written) =>
        SetResponses(greetings, actorId, owner, responses, written);

    internal void RemoveGreeting(FormId<Actor> actorId, object owner) => RemoveResponses(greetings, actorId, owner);

    internal void SetGoodbye(FormId<Actor> actorId, object owner, IReadOnlyList<ReplyResponse> responses) => SetResponses(goodbyes, actorId, owner, responses);

    internal void RemoveGoodbye(FormId<Actor> actorId, object owner) => RemoveResponses(goodbyes, actorId, owner);

    private static void RemoveOwner(ConcurrentDictionary<FormId<Actor>, HashSet<object>> ownersByActor, FormId<Actor> actorId, object owner)
    {
        if (ownersByActor.TryGetValue(actorId, out HashSet<object>? owners) && owners.Remove(owner) && owners.Count == 0)
        {
            ownersByActor.TryRemove(actorId, out _);
        }
    }

    private void SetResponses(ConcurrentDictionary<FormId<Actor>, OwnedResponses> responsesByActor, FormId<Actor> actorId, object owner, IReadOnlyList<ReplyResponse> responses,
        Action<FormId<Actor>>? written = null)
    {
        subtitleSwitch.FindSettings();
        responsesByActor[actorId] = new(owner, ToWrittenResponses(responses), written);
    }

    private static void RemoveResponses(ConcurrentDictionary<FormId<Actor>, OwnedResponses> responsesByActor, FormId<Actor> actorId, object owner)
    {
        if (responsesByActor.TryGetValue(actorId, out OwnedResponses? ownedResponses) && ownedResponses.Owner == owner)
        {
            responsesByActor.TryRemove(new KeyValuePair<FormId<Actor>, OwnedResponses>(actorId, ownedResponses));
        }
    }

    private void ClearSessionState()
    {
        goodbyes.Clear();
        silencedGreeters.Clear();
        silencedRemarkers.Clear();
        greetings.Clear();
        pendingLines.Clear();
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
                .Select(i => new WrittenResponse(response.Text, voicePath, false, response.Emotion, i == 0 ? speakerIdle : null, i == 0 ? listenerIdle : null));
        }
        return [new WrittenResponse(response.Text, response.VoicePath ?? SilentVoices.GetPathForText(response.Text), response.VoicePath == null, response.Emotion, speakerIdle, listenerIdle)];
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
                && (!instance.topicInfoAddressesToResponses.IsEmpty || !instance.silencedGreeters.IsEmpty || !instance.greetings.IsEmpty)
                && instance.gameTarget.MenuTopicManager is { MenuOpen: true } menu
                && menu.Speaker?.Address == speaker.Address
                && menu.LastSelectedDialogue is { ParentTopicInfo: { } info } dialogue
                && dialogue.Responses.Get() is { Count: > 0 } responses
                && responses[0].Address == response.Address)
            {
                if (instance.topicInfoAddressesToResponses.TryGetValue(info.Address, out WrittenResponse[]? writtenResponses))
                {
                    instance.Write(speaker, info, responses, dialogue.Responses.Add, writtenResponses, true);
                }
                else if (info.ParentTopic?.Data.GetSubtype() == DIALOGUE_DATA.Subtype.kHello)
                {
                    FormId<Actor> speakerId = speaker.FormId;
                    if (instance.greetings.TryGetValue(speakerId, out OwnedResponses? greeting))
                    {
                        instance.Write(speaker, info, responses, dialogue.Responses.Add, greeting.Responses, true);
                        Silence(responses.Skip(greeting.Responses.Length));
                        greeting.Written?.Invoke(speakerId);
                    }
                    else if (instance.silencedGreeters.ContainsKey(speakerId))
                    {
                        Silence(responses);
                    }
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
            if (instance != null
                && instance.topicInfoAddressesToResponses.TryGetValue(info, out WrittenResponse[]? writtenResponses)
                && DialogueItem.OrNull(item) is { } dialogueItem
                && dialogueItem.Responses.Get() is { Count: > 0 } responses
                && ObjectReference.OrNull(speaker)?.AsActor() is { } actor
                && TopicInfo.OrNull(info) is { } topicInfo)
            {
                instance.Write(actor, topicInfo, responses, dialogueItem.Responses.Add, writtenResponses, false);
            }
            // The game builds a greeting said outside a conversation here. A greeting that opens a conversation is not built here.
            else if (instance != null
                && !instance.silencedGreeters.IsEmpty
                && Topic.OrNull(topic)?.Data.GetSubtype() == DIALOGUE_DATA.Subtype.kHello
                && ObjectReference.OrNull(speaker)?.AsActor() is { } greetingSpeaker
                && instance.silencedGreeters.ContainsKey(greetingSpeaker.FormId)
                && DialogueItem.OrNull(item)?.Responses.Get() is { } greetingResponses)
            {
                Silence(greetingResponses);
            }
            else if (instance != null
                && !instance.silencedRemarkers.IsEmpty
                && Topic.OrNull(topic)?.Data.GetSubtype() is DIALOGUE_DATA.Subtype.kIdle or DIALOGUE_DATA.Subtype.kNoticeCorpse
                && ObjectReference.OrNull(speaker)?.AsActor() is { } remarkSpeaker
                && instance.silencedRemarkers.ContainsKey(remarkSpeaker.FormId)
                && DialogueItem.OrNull(item)?.Responses.Get() is { } remarkResponses)
            {
                Silence(remarkResponses);
            }
            // The game builds a goodbye here, after the dialogue menu has closed.
            else if (instance != null
                && !instance.goodbyes.IsEmpty
                && Topic.OrNull(topic)?.Data.GetSubtype() == DIALOGUE_DATA.Subtype.kGoodBye
                && ObjectReference.OrNull(speaker)?.AsActor() is { } goodbyeSpeaker
                && instance.goodbyes.TryGetValue(goodbyeSpeaker.FormId, out OwnedResponses? goodbye)
                && DialogueItem.OrNull(item) is { } goodbyeItem
                && goodbyeItem.Responses.Get() is { Count: > 0 } goodbyeResponses
                && TopicInfo.OrNull(info) is { } goodbyeInfo)
            {
                instance.Write(goodbyeSpeaker, goodbyeInfo, goodbyeResponses, goodbyeItem.Responses.Add, goodbye.Responses, false);
                Silence(goodbyeResponses.Skip(goodbye.Responses.Length));
            }
        }
        catch (Exception ex)
        {
            instance?.log.Write($"Rewriting a dialogue item threw, so it plays as the game built it: {ex}");
        }
        return constructedItem;
    }

    private void Write(Actor speaker, TopicInfo info, IReadOnlyList<DialogueResponse> responses, Action<DialogueResponse> append, WrittenResponse[] writtenResponses, bool inConversation)
    {
        foreach (var (i, writtenResponse) in writtenResponses.Index())
        {
            DialogueResponse dialogueResponse = i < responses.Count ? responses[i] : Append(append, responses[0]);
            dialogueResponse.Text = writtenResponse.Text;
            dialogueResponse.Voice = writtenResponse.Voice;
            dialogueResponse.AnimFaceArchType = writtenResponse.Emotion.Type;
            dialogueResponse.Percent = (ushort)writtenResponse.Emotion.Value;
            dialogueResponse.UseEmotion = writtenResponse.Emotion.Animated;
            dialogueResponse.SpeakerIdle = writtenResponse.SpeakerIdle;
            dialogueResponse.ListenIdle = writtenResponse.ListenerIdle;
        }
        if (inConversation)
        {
            // An entry left by an item built for this line outside a conversation and never spoken would begin the line a second time on its kTopicBegin event.
            pendingLines.TryRemove((speaker.FormId, info.FormId), out _);
            BeginLine(speaker.FormId, info.FormId, writtenResponses, true);
        }
        // A dialogue item built outside a conversation may never be spoken, so its line begins on the game's kTopicBegin event for that info.
        else if (writtenResponses.Any(writtenResponse => writtenResponse.Unvoiced))
        {
            pendingLines[(speaker.FormId, info.FormId)] = writtenResponses;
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

    // The idles are resolved when recorded, since the game enters the replacements from any thread and they look up no form.
    private readonly record struct WrittenResponse(string Text, string Voice, bool Unvoiced, ResponseEmotion Emotion, Idle? SpeakerIdle, Idle? ListenerIdle);

    private sealed record OwnedResponses(object Owner, WrittenResponse[] Responses, Action<FormId<Actor>>? Written);
}
