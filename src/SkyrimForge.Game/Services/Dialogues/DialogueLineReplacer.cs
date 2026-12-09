using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class DialogueLineReplacer(VoiceSilencer voiceSilencer, AddedDialogueLines addedDialogueLines, PluginVoices? voices, IPerPluginSavedState savedState, ITimekeeper timekeeper, IGameSession session, ILog log) : IDialogueLineReplacer
{
    private const string keyPrefix = "SkyrimForge.DialogueLineReplacer.";

    // The keys of the lines this plugin has added, including lines since removed.
    private readonly HashSet<string> keys = new(StringComparer.Ordinal);

    // Each null but voices is read only by a handler of a game event, by AddedDialogueLines.Install, which only the host calls, by the detour Install adds,
    // or by a call that takes an actor or a form. Without the game no event is raised and no actor or form exists.
    internal static DialogueLineReplacer CreateWithoutGame()
    {
        var addedDialogueLines = new AddedDialogueLines(voiceSilencer: null!, functionHooks: null!, gameTarget: null!, EmptyGameEvents.Create(), timekeeper: null!, session: null!, log: null!);
        return new DialogueLineReplacer(
            voiceSilencer: null!,
            addedDialogueLines,
            voices: null, // Null since PluginVoices reads the game's Data folder.
            IPerPluginSavedState.CreateWithoutGame(),
            timekeeper: null!,
            session: null!,
            log: null!);
    }

    public void Replace<TActor>(TActor actor, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses, Func<ReplacedLineContext, Task>? beginCallback = null)
        where TActor : IActor
    {
        ArgumentNullException.ThrowIfNull(responses);
        Actor speaker = actor.GetFormId<Actor>().Form;
        voiceSilencer.SetReplacedLine(speaker.FormId, subtype, this, voices!.ToReplyResponses(responses, speaker), CreateBegun(subtype, beginCallback));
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

    public ISubscription Add(string key, DIALOGUE_DATA.Subtype subtype, IEnumerable<DialogueLine> lines, bool saysAllBeforeRepeating = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(lines);
        if (subtype is < AddedDialogueLines.FirstSubtype or > AddedDialogueLines.LastSubtype)
        {
            throw new ArgumentOutOfRangeException(nameof(subtype), subtype, $"Lines can be added only for the subtypes from {AddedDialogueLines.FirstSubtype} to {AddedDialogueLines.LastSubtype}.");
        }
        DialogueLine[] addedLines = [.. lines];
        if (addedLines.Length == 0)
        {
            throw new ArgumentException($"No lines are given with the key \"{key}\".", nameof(lines));
        }
        if (addedLines.Any(line => line.IsGoodbye || line.Choices.Count > 0 || line.FixedResponses.Any(response => response.InfoId != null)))
        {
            throw new ArgumentException($"A line given with the key \"{key}\" has IsGoodbye, choices, or a response from TopicResponse.FromInfo, which an added line cannot have.", nameof(lines));
        }
        // Fixed voice files in the plugin's subdirectory are checked now, so a missing one throws as the lines are added.
        foreach (TopicResponse response in addedLines.SelectMany(line => line.FixedResponses))
        {
            voices?.CheckPluginVoiceFile(response);
        }
        if (keys.Contains(key))
        {
            throw new ArgumentException($"This plugin has already added lines with the key \"{key}\".", nameof(key));
        }
        AddedLineList list = new(key, subtype, addedLines, saysAllBeforeRepeating, savedState.GetStringSet($"{keyPrefix}{key}.said"), voices!, addedDialogueLines.WaitForEnd, addedDialogueLines.Remove, timekeeper, session, log);
        // Throws for a missing voice file from FromVoicePath once the game's data has loaded, so the lines and the key are changed only after it.
        addedDialogueLines.Add(list);
        keys.Add(key);
        foreach (DialogueLine line in addedLines)
        {
            line.MakeChoicesReadOnly();
        }
        return list;
    }

    public ObjectReference? GetTarget(Actor speaker) => addedDialogueLines.GetTarget(speaker);

    private void ReplaceForForm(FUNCTION_DATA.FunctionID function, Form form, DIALOGUE_DATA.Subtype subtype, IEnumerable<TopicResponse> responses,
        Func<ReplacedLineContext, Task>? beginCallback)
    {
        ArgumentNullException.ThrowIfNull(responses);
        voiceSilencer.SetFormReplacedLine(function, form, subtype, this, voices!.ToReplyResponses(responses, null), CreateBegun(subtype, beginCallback));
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
