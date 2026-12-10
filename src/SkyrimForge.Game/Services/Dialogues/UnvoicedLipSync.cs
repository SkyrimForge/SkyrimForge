using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class UnvoicedLipSync(MouthAnimator mouthAnimator, ITimekeeper timekeeper, IGameSession session, GameTarget gameTarget, IGameEvents events, ILog log)
{
    // Read and written on the game's thread.
    private readonly Dictionary<FormId<Actor>, Line> linesBySpeaker = [];

    internal void Install()
    {
        // A topic event arrives on a worker thread.
        events.OnTopicInfo.Subscribe(async args =>
        {
            if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicEnd && args.TopicInfoFormID is { } topicInfoId)
            {
                FormId<TopicInfo> endedId = (FormId<TopicInfo>)topicInfoId;
                await timekeeper.WaitForGameThreadAsync();
                StopWhere(line => line.InfoId == endedId);
            }
        });
        events.OnFrame.Subscribe(_ =>
        {
            if (linesBySpeaker.Count > 0 && !gameTarget.MenuTopicManager.MenuOpen)
            {
                StopWhere(line => line.InConversation);
            }
        });
        events.OnNewGameOrSaveLoading.Subscribe(_ => StopWhere(_ => true));
    }

    // The speaker is read before the wait, during which the game can free it.
    internal void Begin(Actor speaker, FormId<TopicInfo> infoId, bool inConversation) => BeginAsync(speaker.FormId, speaker.Handle, infoId, inConversation).LogFault(log);

    private async Task BeginAsync(FormId<Actor> speakerId, ReferenceHandle<Actor> speakerHandle, FormId<TopicInfo> infoId, bool inConversation)
    {
        await timekeeper.WaitForGameThreadAsync();
        Stop(speakerId);
        TaskCompletionSource endSource = new();
        linesBySpeaker.Add(speakerId, new Line(infoId, inConversation, endSource));
        mouthAnimator.AnimateAsync(speakerHandle, endSource.Task, session.NewGameOrSaveLoading).LogFault(log);
    }

    private void StopWhere(Func<Line, bool> test)
    {
        foreach (FormId<Actor> speakerId in linesBySpeaker.Where(entry => test(entry.Value)).Select(entry => entry.Key).ToArray())
        {
            Stop(speakerId);
        }
    }

    private void Stop(FormId<Actor> speakerId)
    {
        if (linesBySpeaker.Remove(speakerId, out Line? line))
        {
            line.Ended.TrySetResult();
        }
    }

    private sealed record Line(FormId<TopicInfo> InfoId, bool InConversation, TaskCompletionSource Ended);
}
