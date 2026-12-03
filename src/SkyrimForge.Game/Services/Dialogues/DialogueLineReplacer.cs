using SkyrimForge.Dialogue;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

internal sealed class DialogueLineReplacer(VoiceSilencer voiceSilencer, PluginVoices voices) : IDialogueLineReplacer
{
    public void Replace<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses) where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        Actor speaker = actor.GetFormId<Actor>().Form;
        voiceSilencer.SetReplacedLine(speaker.FormId, subtype, this, [.. responses.SelectMany(response => voices.ToReplyResponses(response, speaker))]);
    }

    public void Restore<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype) where TActor : IActor => voiceSilencer.RemoveReplacedLine(actor.GetFormId<Actor>(), subtype, this);
}
