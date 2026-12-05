using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using SkyrimForge.Papyrus;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class ObjectReferenceSpeech : IObjectReferenceSpeech
{
    // A Skyrim.esm info whose single response each line's info reuses, as a scene line's does.
    private static readonly FormId<TopicInfo> sharedResponsesInfoId = new(0x0007F6BC);

    // The unpaused time the game is given to begin a line after Say returns.
    private static readonly TimeSpan beginLimit = TimeSpan.FromSeconds(2);

    // SkyrimForge never frees a created form, so an ended line's info is reused.
    // Concurrent, since a Papyrus call that faults resumes the finally block on a worker thread.
    private readonly ConcurrentStack<TopicInfo> freeInfos = [];

    // Counts kTopicBegin events, which arrive on a worker thread. The game raises none for a reference that is not an actor.
    private readonly ConcurrentDictionary<FormId<TopicInfo>, StrongBox<int>> actorLineBegins = new();

    private readonly DefaultTopicQuest defaultQuest;
    private readonly VoiceSilencer voiceSilencer;
    private readonly SubtitleSwitch subtitleSwitch;
    private readonly PluginVoices voices;
    private readonly ITimekeeper timekeeper;
    private readonly IGameSession session;

    private TESCondition? isTalking;

    public ObjectReferenceSpeech(DefaultTopicQuest defaultQuest, VoiceSilencer voiceSilencer, SubtitleSwitch subtitleSwitch, PluginVoices voices, ITimekeeper timekeeper,
        IGameSession session, IGameEvents events)
    {
        this.defaultQuest = defaultQuest;
        this.voiceSilencer = voiceSilencer;
        this.subtitleSwitch = subtitleSwitch;
        this.voices = voices;
        this.timekeeper = timekeeper;
        this.session = session;
        events.OnTopicInfo.Subscribe(args =>
        {
            if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicBegin && (FormId<TopicInfo>?)args.TopicInfoFormID is { } infoId
                && actorLineBegins.TryGetValue(infoId, out StrongBox<int>? begins))
            {
                Interlocked.Increment(ref begins.Value);
            }
        });
    }

    public Task SayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor =>
        SayResponsesAsync(reference, voiceActor, null, responses);

    public Task SayAsync<TActor>(Actor speaker, TActor voiceActor, ObjectReference? lookAt, params IEnumerable<TopicResponse> responses) where TActor : IActor =>
        SayResponsesAsync(speaker, voiceActor, lookAt, responses);

    private Task SayResponsesAsync<TActor>(ObjectReference reference, TActor voiceActor, ObjectReference? lookAt, IEnumerable<TopicResponse> responses) where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        Actor voice = voiceActor.GetFormId<Actor>().Form;
        ReplyResponse[] replies = voices.ToReplyResponses(responses, voice);
        return SayRepliesAsync(reference.FormId, voice, lookAt, replies, null);
    }

    // begun runs on the game's thread as the first reply begins.
    internal Task SayAsync(Actor speaker, ObjectReference lookAt, ReplyResponse[] replies, Action begun) =>
        SayRepliesAsync(((ObjectReference)speaker).FormId, speaker, lookAt, replies, begun);

    private async Task SayRepliesAsync(FormId<ObjectReference> referenceId, Actor voiceActor, ObjectReference? lookAt, ReplyResponse[] replies, Action? begun)
    {
        CancellationToken newGameOrSaveLoadingToken = session.NewGameOrSaveLoading;
        TopicInfo info = freeInfos.TryPop(out TopicInfo freeInfo) ? freeInfo : CreateInfo();
        Topic topic = info.ParentTopic!.Value;
        StrongBox<int>? actorBegins = referenceId.Form.AsActor() != null ? actorLineBegins[info.FormId] = new StrongBox<int>() : null;
        // The game raises no topic event as a reference's line ends, so the General Subtitles an unvoiced response needs are switched on and off here.
        // For an actor's line, VoiceSilencer switches them on the line's topic events.
        if (actorBegins == null && replies.Any(reply => reply.VoicePath == null))
        {
            subtitleSwitch.FindSettings();
            subtitleSwitch.BeginLine(info.FormId);
        }
        try
        {
            if (lookAt is { } target)
            {
                await referenceId.Form.AsActor()!.Value.Papyrus.SetLookAt(target);
                await timekeeper.WaitForGameThreadAsync();
            }
            // The say data remains on the reference after a line ends, and its sound handle is valid only while the line plays.
            bool IsSaying() => referenceId.FormOrNull?.ExtraList.GetByType(ExtraDataType.kSayTopicInfo)?.AsExtraSayToTopicInfo() is { } sayInfo
                && sayInfo.Topic == topic && sayInfo.Sound.IsValid();
            // The game plays only the first response of a line a reference says, so each response is said as a line of its own.
            // An actor's line of one response raises one kTopicBegin, which distinguishes it from a line the game gives the actor.
            // In game, the actor's IsTalking condition turned true within a frame of kTopicBegin and false within a frame of kTopicEnd.
            // It also turned false as the voice ended of a line whose kTopicEnd a later Say had suppressed.
            bool HasBegun(int i) => actorBegins != null ? Volatile.Read(ref actorBegins.Value) > i && IsTalking(referenceId) : IsSaying();
            bool HasEnded() => actorBegins != null ? !IsTalking(referenceId) : !IsSaying();
            foreach ((int i, ReplyResponse reply) in replies.Index())
            {
                // The game ignores Say for an actor already talking.
                if (actorBegins != null)
                {
                    await timekeeper.WaitUntilAsync(() => !IsTalking(referenceId), Timeout.InfiniteTimeSpan, cancellationToken: newGameOrSaveLoadingToken);
                }
                voiceSilencer.UpdateResponses(info, [reply], false);
                await referenceId.Form.Papyrus.Say(topic, actorBegins == null ? voiceActor : null);
                await timekeeper.WaitForGameThreadAsync();
                if (!await timekeeper.WaitUntilAsync(() => HasBegun(i), beginLimit, cancellationToken: newGameOrSaveLoadingToken))
                {
                    throw new InvalidOperationException($"The game did not begin the line of {referenceId} within {beginLimit.TotalSeconds} seconds.");
                }
                if (i == 0)
                {
                    begun?.Invoke();
                }
                await timekeeper.WaitUntilAsync(HasEnded, Timeout.InfiniteTimeSpan, cancellationToken: newGameOrSaveLoadingToken);
            }
        }
        finally
        {
            // Also ends the General Subtitles of an actor's line whose kTopicEnd was suppressed. EndLine ignores a line that never began.
            subtitleSwitch.EndLine(info.FormId);
            actorLineBegins.TryRemove(info.FormId, out _);
            freeInfos.Push(info);
            if (lookAt != null && !newGameOrSaveLoadingToken.IsCancellationRequested && referenceId.FormOrNull?.AsActor() is { } speaker)
            {
                await speaker.Papyrus.ClearLookAt();
            }
        }
    }

    private bool IsTalking(FormId<ObjectReference> speakerId)
    {
        if (speakerId.FormOrNull is not { } speaker)
        {
            return false;
        }
        if (isTalking is not { } condition)
        {
            condition = TESCondition.New();
            condition.Head = RuntimeConditions.Create(FUNCTION_DATA.FunctionID.kIsTalking, 0);
            isTalking = condition;
        }
        return condition.IsTrue(speaker, null);
    }

    // Say does nothing unless the topic's quest is running, so the topic belongs to DefaultTopicQuest, which runs in every game.
    private TopicInfo CreateInfo()
    {
        Topic topic = RuntimeForms.Create(FormType.Dialogue).AsTopic()!.Value;
        RuntimeForms.SetTemporary(topic, true);
        DIALOGUE_DATA data = topic.Data;
        data.Type = DIALOGUE_TYPES.DIALOGUE_TYPE.kSceneDialogue;
        data.SetSubtype(DIALOGUE_DATA.Subtype.kScene);
        topic.OwnerQuest = defaultQuest.Quest;
        TopicInfo info = RuntimeForms.Create(FormType.Info).AsTopicInfo()!.Value;
        RuntimeForms.SetTemporary(info, true);
        info.ParentTopic = topic;
        info.DataInfo = sharedResponsesInfoId.Form;
        topic.TopicInfos.Replace([info]);
        return info;
    }
}
