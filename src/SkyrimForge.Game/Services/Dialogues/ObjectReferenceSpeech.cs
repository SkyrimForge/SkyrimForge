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
    // The unpaused time the game is given to begin a line after Say returns.
    private static readonly TimeSpan beginLimit = TimeSpan.FromSeconds(2);

    // SkyrimForge never frees a created form, so an ended line's info is reused.
    // Concurrent, since a Papyrus call that faults resumes the finally block on a worker thread.
    private readonly ConcurrentStack<TopicInfo> freeInfos = [];

    // Counts kTopicBegin events, which arrive on a worker thread.
    private readonly ConcurrentDictionary<FormId<TopicInfo>, StrongBox<int>> actorLineBegins = new();

    private readonly DefaultTopicQuest defaultQuest;
    private readonly VoiceSilencer voiceSilencer;
    private readonly SubtitleSwitch subtitleSwitch;
    private readonly PluginVoices voices;
    private readonly GameTarget gameTarget;
    private readonly ITimekeeper timekeeper;
    private readonly IGameSession session;

    private TESCondition? isTalking;

    public ObjectReferenceSpeech(DefaultTopicQuest defaultQuest, VoiceSilencer voiceSilencer, SubtitleSwitch subtitleSwitch, PluginVoices voices, GameTarget gameTarget,
        ITimekeeper timekeeper, IGameSession session, IGameEvents events)
    {
        this.defaultQuest = defaultQuest;
        this.voiceSilencer = voiceSilencer;
        this.subtitleSwitch = subtitleSwitch;
        this.voices = voices;
        this.gameTarget = gameTarget;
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
        ThrowIfNotSaidAsync(SayResponsesAsync(reference, voiceActor, null, responses), reference.FormId);

    public Task SayAsync<TActor>(Actor speaker, TActor voiceActor, ObjectReference? lookAt, params IEnumerable<TopicResponse> responses) where TActor : IActor =>
        ThrowIfNotSaidAsync(SayResponsesAsync(speaker, voiceActor, lookAt, responses), speaker.FormId);

    public Task<SayResult> TrySayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor =>
        SayResponsesAsync(reference, voiceActor, null, responses);

    public Task<SayResult> TrySayAsync<TActor>(Actor speaker, TActor voiceActor, ObjectReference? lookAt, params IEnumerable<TopicResponse> responses) where TActor : IActor =>
        SayResponsesAsync(speaker, voiceActor, lookAt, responses);

    private static async Task ThrowIfNotSaidAsync(Task<SayResult> saying, FormId<Form> referenceId)
    {
        SayResult result = await saying;
        if (result.Outcome == SayOutcome.Said)
        {
            return;
        }
        throw new InvalidOperationException($"The game would not say response {result.ResponsesSaid + 1} from {referenceId}, for the reason SayOutcome.{result.Outcome}.");
    }

    private Task<SayResult> SayResponsesAsync<TActor>(ObjectReference reference, TActor voiceActor, ObjectReference? lookAt, IEnumerable<TopicResponse> responses) where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        Actor voice = voiceActor.GetFormId<Actor>().Form;
        ReplyResponse[] replies = voices.ToReplyResponses(responses, voice);
        return SayRepliesAsync(reference, voice, lookAt, replies, null);
    }

    // begun runs on the game's thread as the first reply begins.
    internal Task<SayResult> TrySayAsync(Actor speaker, ObjectReference lookAt, ReplyResponse[] replies, Action begun) => SayRepliesAsync(speaker, speaker, lookAt, replies, begun);

    private async Task<SayResult> SayRepliesAsync(ObjectReference reference, Actor voiceActor, ObjectReference? lookAt, ReplyResponse[] replies, Action? begun)
    {
        CancellationToken newGameOrSaveLoadingToken = session.NewGameOrSaveLoading;
        // The game can free the reference and the voice actor during the awaits, so each is looked up by its handle after them.
        (ReferenceHandle<ObjectReference> referenceHandle, ReferenceHandle<Actor> voiceHandle) = (reference.Handle, voiceActor.Handle);
        FormId<ObjectReference> referenceId = reference.FormId;
        TopicInfo info = freeInfos.TryPop(out TopicInfo freeInfo) ? freeInfo : CreateInfo();
        Topic topic = info.ParentTopic!.Value;
        StrongBox<int>? actorBegins = reference.AsActor() != null ? actorLineBegins[info.FormId] = new StrongBox<int>() : null;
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
                await reference.AsActor()!.Value.Papyrus.SetLookAt(target);
                await timekeeper.WaitForGameThreadAsync();
            }
            // The say data remains on the reference after a line ends, and its sound handle is valid only while the line plays.
            bool IsSaying() => referenceHandle.ReferenceOrNull?.ExtraList.GetByType(ExtraDataType.kSayTopicInfo)?.AsExtraSayToTopicInfo() is { } sayInfo
                && sayInfo.Topic == topic && sayInfo.Sound.IsValid();
            // The game plays only the first response of a line a reference says, so each response is said as a line of its own.
            // An actor's line of one response raises one kTopicBegin, which distinguishes it from a line the game gives the actor.
            // In game, the actor's IsTalking condition turned true within a frame of kTopicBegin and false within a frame of kTopicEnd.
            // It also turned false as the voice ended of a line whose kTopicEnd a later Say had suppressed.
            bool HasBegun(int i) => actorBegins != null ? Volatile.Read(ref actorBegins.Value) > i && IsTalking(referenceHandle) : IsSaying();
            bool HasEnded() => actorBegins != null ? !IsTalking(referenceHandle) : !IsSaying();
            foreach ((int i, ReplyResponse reply) in replies.Index())
            {
                if (actorBegins != null)
                {
                    // The game ignores Say for an actor already talking. The wait also ends when the actor's state prevents the line.
                    await timekeeper.WaitUntilAsync(() => !IsTalking(referenceHandle) || TestSpeaker(referenceHandle) != null, Timeout.InfiniteTimeSpan, cancellationToken: newGameOrSaveLoadingToken);
                    if (TestSpeaker(referenceHandle) is { } outcome)
                    {
                        return new SayResult(outcome, i);
                    }
                }
                voiceSilencer.UpdateResponses(info, [reply], false);
                await referenceHandle.Reference.Papyrus.Say(topic, actorBegins == null ? voiceHandle.Reference : null);
                await timekeeper.WaitForGameThreadAsync();
                if (!await timekeeper.WaitUntilAsync(() => HasBegun(i), beginLimit, cancellationToken: newGameOrSaveLoadingToken))
                {
                    // The actor's state can change between the test above and the game's own.
                    if (actorBegins != null && TestSpeaker(referenceHandle) is { } changedOutcome)
                    {
                        return new SayResult(changedOutcome, i);
                    }
                    throw new InvalidOperationException($"The game did not say the line of {referenceId} within {beginLimit.TotalSeconds} seconds.");
                }
                if (i == 0)
                {
                    begun?.Invoke();
                }
                await timekeeper.WaitUntilAsync(HasEnded, Timeout.InfiniteTimeSpan, cancellationToken: newGameOrSaveLoadingToken);
            }
            return new SayResult(SayOutcome.Said, replies.Length);
        }
        finally
        {
            // Also ends the General Subtitles of an actor's line whose kTopicEnd was suppressed. EndLine ignores a line that never began.
            subtitleSwitch.EndLine(info.FormId);
            actorLineBegins.TryRemove(info.FormId, out _);
            freeInfos.Push(info);
            if (lookAt != null && !newGameOrSaveLoadingToken.IsCancellationRequested && referenceHandle.ReferenceOrNull?.AsActor() is { } speaker)
            {
                await speaker.Papyrus.ClearLookAt();
            }
        }
    }

    private bool IsTalking(ReferenceHandle<ObjectReference> speakerHandle)
    {
        if (speakerHandle.ReferenceOrNull is not { } speaker)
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

    // Tests the states of the actor that Papyrus's Say, SE ID 55689, tests before it calls AIProcess functions 38202 and 38611.
    private SayOutcome? TestSpeaker(ReferenceHandle<ObjectReference> speakerHandle)
    {
        Actor speaker = speakerHandle.Reference.AsActor()!.Value;
        bool isEssentialOrProtected = (speaker.ActorRuntimeData.BoolFlags & (Actor.BOOL_FLAGS.kEssential | Actor.BOOL_FLAGS.kProtected)) != 0;
        uint playerSleepSeconds = gameTarget.Player.InfoRuntimeData.SleepSeconds;
        return TestSpeakerState(speaker.GetProcessLevel(), speaker.IsDead(), playerSleepSeconds, isEssentialOrProtected, speaker.AsActorState().GetLifeState());
    }

    // The order is the game's, which decides the outcome when more than one applies.
    internal static SayOutcome? TestSpeakerState(PROCESS_TYPE processLevel, bool isDead, uint playerSleepSeconds, bool isEssentialOrProtected, ACTOR_LIFE_STATE lifeState)
    {
        if (processLevel == PROCESS_TYPE.kNone)
        {
            return SayOutcome.NoAIProcess;
        }
        if (isDead)
        {
            return SayOutcome.Dead;
        }
        if (playerSleepSeconds != 0)
        {
            return SayOutcome.PlayerSleepingOrWaiting;
        }
        if (processLevel != PROCESS_TYPE.kHigh)
        {
            return SayOutcome.ProcessLevelNotHigh;
        }
        if (isEssentialOrProtected && lifeState == ACTOR_LIFE_STATE.kEssentialDown)
        {
            return SayOutcome.EssentialDown;
        }
        return null;
    }

    // Say does nothing unless the topic's quest is running, so the topic belongs to DefaultTopicQuest, which runs in every game.
    private TopicInfo CreateInfo() => CreatedTopicInfos.Create(defaultQuest.Quest, DIALOGUE_TYPES.DIALOGUE_TYPE.kSceneDialogue, DIALOGUE_DATA.Subtype.kScene);
}
