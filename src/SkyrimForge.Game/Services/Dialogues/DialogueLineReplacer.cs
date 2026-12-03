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
        Action<FormId<Actor>>? begun = beginCallback == null ? null : speakerId => RunBeginCallbackAsync(speakerId, subtype, beginCallback).LogFault(log);
        voiceSilencer.SetReplacedLine(speaker.FormId, subtype, this, [.. responses.SelectMany(response => voices.ToReplyResponses(response, speaker))], begun);
    }

    public void Restore<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype) where TActor : IActor => voiceSilencer.RemoveReplacedLine(actor.GetFormId<Actor>(), subtype, this);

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
