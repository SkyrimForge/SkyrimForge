using SkyrimForge.Dialogue;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class DialogueLineReplacer(VoiceSilencer voiceSilencer, PluginVoices voices, ITimekeeper timekeeper, IGameSession session, ILog log) : IDialogueLineReplacer
{
    public void Replace<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null)
        where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        Actor speaker = actor.GetFormId<Actor>().Form;
        voiceSilencer.SetReplacedLine(speaker.FormId, subtype, this, voices.ToReplyResponses(responses, speaker), CreateBegun(subtype, beginCallback));
    }

    public void Replace(ActorBase actorBase, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null) =>
        ReplaceForForm(FUNCTION_DATA.FunctionID.kGetIsID, actorBase, subtype, responses, beginCallback);

    public void Replace(Race race, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null) =>
        ReplaceForForm(FUNCTION_DATA.FunctionID.kGetIsRace, race, subtype, responses, beginCallback);

    public void Replace(Faction faction, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null) =>
        ReplaceForForm(FUNCTION_DATA.FunctionID.kGetInFaction, faction, subtype, responses, beginCallback);

    public void Replace(VoiceType voiceType, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null) =>
        ReplaceForForm(FUNCTION_DATA.FunctionID.kGetIsVoiceType, voiceType, subtype, responses, beginCallback);

    public void Restore<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype) where TActor : IActor => voiceSilencer.RemoveReplacedLine(actor.GetFormId<Actor>(), subtype, this);

    public void Restore(ActorBase actorBase, DIALOGUE_DATA.Subtype subtype) => voiceSilencer.RemoveFormReplacedLine(actorBase.FormId, subtype, this);

    public void Restore(Race race, DIALOGUE_DATA.Subtype subtype) => voiceSilencer.RemoveFormReplacedLine(race.FormId, subtype, this);

    public void Restore(Faction faction, DIALOGUE_DATA.Subtype subtype) => voiceSilencer.RemoveFormReplacedLine(faction.FormId, subtype, this);

    public void Restore(VoiceType voiceType, DIALOGUE_DATA.Subtype subtype) => voiceSilencer.RemoveFormReplacedLine(voiceType.FormId, subtype, this);

    private void ReplaceForForm(FUNCTION_DATA.FunctionID function, Form form, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses,
        Func<ReplacedLineContext, Task>? beginCallback)
    {
        ArgumentNullException.ThrowIfNull(responses);
        voiceSilencer.SetFormReplacedLine(function, form, subtype, this, voices.ToReplyResponses(responses, null), CreateBegun(subtype, beginCallback));
    }

    private Action<FormId<Actor>, FormId<TopicInfo>>? CreateBegun(DIALOGUE_DATA.Subtype subtype, Func<ReplacedLineContext, Task>? beginCallback) =>
        beginCallback == null ? null : (speakerId, _) => RunBeginCallbackAsync(speakerId, subtype, beginCallback).LogFault(log);

    // The voice silencer calls begun from the thread the line begins on.
    private async Task RunBeginCallbackAsync(FormId<Actor> speakerId, DIALOGUE_DATA.Subtype subtype, Func<ReplacedLineContext, Task> beginCallback)
    {
        await timekeeper.WaitForGameThreadAsync();
        if (speakerId.FormOrNull is { } speaker)
        {
            await beginCallback(new ReplacedLineContext(speaker, subtype, session.NewGameOrSaveLoading));
        }
    }
}
