using SkyrimForge.Dialogue;
using SkyrimForge.Papyrus;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class ObjectReferenceSpeech(DefaultTopicQuest defaultQuest, VoiceSilencer voiceSilencer, SubtitleSwitch subtitleSwitch, PluginVoices voices, ITimekeeper timekeeper,
    IGameSession session) : IObjectReferenceSpeech
{
    // A Skyrim.esm info whose single response each line's info reuses, as a scene line's does.
    private static readonly FormId<TopicInfo> sharedResponsesInfoId = new(0x0007F6BC);

    // The unpaused time the game is given to begin a line after Say returns.
    private static readonly TimeSpan beginLimit = TimeSpan.FromSeconds(2);

    // SkyrimForge never frees a created form, so an ended line's info is reused.
    // Concurrent, since a Papyrus call that faults resumes the finally block on a worker thread.
    private readonly ConcurrentStack<TopicInfo> freeInfos = [];

    public Task SayAsync<TActor>(ObjectReference reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        // The game ignores Say for an actor already speaking, and then raises no end event for the line it was saying.
        if (reference.AsActor() != null)
        {
            throw new ArgumentException(IObjectReferenceSpeech.ActorError, nameof(reference));
        }
        Actor speaker = voiceActor.GetFormId<Actor>().Form;
        ReplyResponse[] replies = [.. responses.SelectMany(response => voices.ToReplyResponses(response, speaker))];
        return SayAsync(reference.FormId, speaker, replies);
    }

    // The compile error cannot be suppressed, so only a call bound at run time, such as through reflection, reaches this.
    Task IObjectReferenceSpeech.SayAsync<TActor>(Actor reference, TActor voiceActor, params IEnumerable<TopicResponse> responses) => SayAsync((ObjectReference)reference, voiceActor, responses);

    private async Task SayAsync(FormId<ObjectReference> referenceId, Actor speaker, ReplyResponse[] replies)
    {
        CancellationToken newGameOrSaveLoadingToken = session.NewGameOrSaveLoading;
        TopicInfo info = freeInfos.TryPop(out TopicInfo freeInfo) ? freeInfo : CreateInfo();
        Topic topic = info.ParentTopic!.Value;
        // The game raises no topic event as a reference's line ends, so the General Subtitles an unvoiced response needs are switched on and off here.
        bool unvoiced = replies.Any(reply => reply.VoicePath == null);
        if (unvoiced)
        {
            subtitleSwitch.FindSettings();
            subtitleSwitch.BeginLine(info.FormId);
        }
        try
        {
            // The say data remains on the reference after a line ends, and its sound handle is valid only while the line plays.
            bool IsSaying() => referenceId.FormOrNull?.ExtraList.GetByType(ExtraDataType.kSayTopicInfo)?.AsExtraSayToTopicInfo() is { } sayInfo
                && sayInfo.Topic == topic && sayInfo.Sound.IsValid();
            // The game plays only the first response of a line a reference says, so each response is said as a line of its own.
            foreach (ReplyResponse reply in replies)
            {
                voiceSilencer.UpdateResponses(info, [reply], false);
                await referenceId.Form.Papyrus.Say(topic, speaker);
                await timekeeper.WaitForGameThreadAsync();
                if (!await timekeeper.WaitUntilAsync(IsSaying, beginLimit, cancellationToken: newGameOrSaveLoadingToken))
                {
                    throw new InvalidOperationException($"The game did not begin the line of {referenceId} within {beginLimit.TotalSeconds} seconds.");
                }
                await timekeeper.WaitUntilAsync(() => !IsSaying(), Timeout.InfiniteTimeSpan, cancellationToken: newGameOrSaveLoadingToken);
            }
        }
        finally
        {
            if (unvoiced)
            {
                subtitleSwitch.EndLine(info.FormId);
            }
            freeInfos.Push(info);
        }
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
