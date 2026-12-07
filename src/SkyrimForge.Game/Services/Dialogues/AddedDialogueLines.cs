using SkyrimForge.Events;
using SkyrimForge.Hooks;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

// Lists a created topic of each subtype that IDialogueLineReplacer.Add accepts, with one info, in a created quest whose priority ranks first.
// The detour passes one of the created infos only when an added line of its subtype passes for the speaker. Otherwise the game chooses among its own lines.
internal sealed unsafe class AddedDialogueLines
{
    internal const DIALOGUE_DATA.Subtype FirstSubtype = DIALOGUE_DATA.Subtype.kShow;
    internal const DIALOGUE_DATA.Subtype LastSubtype = DIALOGUE_DATA.Subtype.kLeaveWaterBreath;

    private static AddedDialogueLines? instance;
    private static delegate* unmanaged<nint, byte*, nint, nint, byte> originalCheckInfo;

    private readonly VoiceSilencer voiceSilencer;
    private readonly IFrameworkFunctionHooks functionHooks;
    private readonly ILog log;
    private readonly CreatedDialogueQuest quest;
    private readonly Lock listsLock;

    // The speaker and target of the check running on each thread, by managed thread ID, for GetTarget.
    private readonly ConcurrentDictionary<int, (nint Speaker, nint Target)> checks;

    // The lists the game chooses among, in the order added. Replaced and never modified, so the game's worker threads read it without the lock.
    private volatile AddedLineList[] lists;

    // Set once the game's data has loaded, after which the game's file system can be searched.
    private volatile bool dataLoaded;

    // The subtype of each created topic info, by address, assigned before the quest first starts.
    private volatile Dictionary<nint, DIALOGUE_DATA.Subtype>? infoSubtypes;

    // The lines with an end callback that speakers have begun, by speaker and topic info, until they end.
    private readonly ConcurrentDictionary<(FormId<Actor> Speaker, FormId<TopicInfo> Info), TaskCompletionSource> startedLines;

    public AddedDialogueLines(VoiceSilencer voiceSilencer, IFrameworkFunctionHooks functionHooks, GameTarget gameTarget, IGameEvents events, ITimekeeper timekeeper, IGameSession session, ILog log)
    {
        this.voiceSilencer = voiceSilencer;
        this.functionHooks = functionHooks;
        this.log = log;
        quest = new CreatedDialogueQuest($"{Product.Name} Added Dialogue Lines", AddTopics, gameTarget, events, timekeeper, session, log);
        listsLock = new Lock();
        lists = [];
        startedLines = new();
        checks = new();
        events.OnDataLoaded.Subscribe(args =>
        {
            dataLoaded = true;
            foreach (AddedLineList list in lists)
            {
                list.FindGameVoiceFilesOrRemove();
            }
            // The unchanged check passes a created info, which has no conditions, so the topics are created only with the detour installed.
            // Getting the quest creates it, and AddTopics lists the topics before it starts.
            if (instance == this)
            {
                _ = quest.Quest;
            }
        });
        // A topic event arrives on a worker thread.
        events.OnTopicInfo.Subscribe(args =>
        {
            if (args.Type == TESTopicInfoEvent.TopicInfoEventType.kTopicEnd && !startedLines.IsEmpty && args.SpeakerReference?.AsActor() is { } speaker
                && (FormId<TopicInfo>?)args.TopicInfoFormID is { } infoId && startedLines.TryRemove((speaker.FormId, infoId), out TaskCompletionSource? endSource))
            {
                endSource.TrySetResult();
            }
        });
        events.OnNewGameOrSaveLoading.Subscribe(_ =>
        {
            startedLines.Clear();
            foreach (AddedLineList list in lists)
            {
                list.ClearRound();
            }
        });
    }

    // Returns whether a speaker can say a topic info to a target: the info is not deleted or said once already, and its conditions pass.
    // Read in SkyrimSE.exe 1.5.97 and 1.6.1170 and in SkyrimVR.exe 1.4.15, whose address library lacks the identifier.
    internal static GameFunction CheckInfo { get; } = new(25074, 25615, 25074, 0x3A2610);

    internal ObjectReference? GetTarget(Actor speaker) => checks.TryGetValue(Environment.CurrentManagedThreadId, out (nint Speaker, nint Target) check) && check.Speaker == speaker.Address ? ObjectReference.OrNull(check.Target) : null;

    internal void Install()
    {
        try
        {
            delegate* unmanaged<nint, byte*, nint, nint, byte> replacement = &OnCheckInfo;
            originalCheckInfo = (delegate* unmanaged<nint, byte*, nint, nint, byte>)functionHooks.DetourFunction(CheckInfo, (nint)replacement);
            instance = this;
        }
        catch (InvalidOperationException ex)
        {
            log.Write($"{nameof(AddedDialogueLines)}.{nameof(Install)} failed, so the game says no line added with IDialogueLineReplacer.Add: {ex.Message}");
        }
    }

    // Throws if a fixed response's voice file from FromVoicePath is missing. Before the game's data has loaded, the OnDataLoaded handler searches for the files.
    internal void Add(AddedLineList list)
    {
        if (dataLoaded)
        {
            list.FindGameVoiceFiles();
        }
        lock (listsLock)
        {
            lists = [.. lists, list];
        }
    }

    internal void Remove(AddedLineList list)
    {
        lock (listsLock)
        {
            lists = [.. lists.Where(each => each != list)];
        }
    }

    // A later line of the speaker and info completes the wait of an earlier one that raised no kTopicEnd.
    internal Task WaitForEnd(FormId<Actor> speakerId, FormId<TopicInfo> infoId)
    {
        TaskCompletionSource endSource = new();
        if (startedLines.TryRemove((speakerId, infoId), out TaskCompletionSource? earlierSource))
        {
            earlierSource.TrySetResult();
        }
        startedLines[(speakerId, infoId)] = endSource;
        return endSource.Task;
    }

    // The type of dialogue each subtype belongs to, as the game's table of subtypes gives it.
    private static DIALOGUE_TYPES.DIALOGUE_TYPE GetDialogueType(DIALOGUE_DATA.Subtype subtype) => subtype switch
    {
        <= DIALOGUE_DATA.Subtype.kFlyingMountDestinationReached => DIALOGUE_TYPES.DIALOGUE_TYPE.kFavors,
        <= DIALOGUE_DATA.Subtype.kVoicePowerEndLong => DIALOGUE_TYPES.DIALOGUE_TYPE.kCombat,
        <= DIALOGUE_DATA.Subtype.kDetectFriendDie => DIALOGUE_TYPES.DIALOGUE_TYPE.kDetection,
        <= DIALOGUE_DATA.Subtype.kTrainingExit => DIALOGUE_TYPES.DIALOGUE_TYPE.kService,
        _ => DIALOGUE_TYPES.DIALOGUE_TYPE.kMiscellaneous,
    };

    private void AddTopics(Quest createdQuest)
    {
        // The game compares priorities as unsigned bytes, so -1, read as 255, is the highest.
        QUEST_DATA data = createdQuest.Data;
        data.Priority = -1;
        Dictionary<nint, DIALOGUE_DATA.Subtype> subtypes = [];
        for (DIALOGUE_DATA.Subtype subtype = FirstSubtype; subtype <= LastSubtype; subtype++)
        {
            TopicInfo info = CreatedTopicInfos.Create(createdQuest, GetDialogueType(subtype), subtype);
            // Silences a dialogue item the game builds for the info with no line chosen.
            voiceSilencer.UpdateResponses(info, [], true);
            createdQuest.AddTopic(info.ParentTopic!.Value);
            subtypes[info.Address] = subtype;
        }
        infoSubtypes = subtypes;
    }

    // The game reads only the result. The flag is set as the info's conditions are evaluated, and the original sets it whether the line passes or not.
    [UnmanagedCallersOnly]
    private static byte OnCheckInfo(nint info, byte* flag, nint speaker, nint target)
    {
        byte passes = originalCheckInfo(info, flag, speaker, target);
        if (passes != 0 && instance is { infoSubtypes: { } subtypes } lines && subtypes.TryGetValue(info, out DIALOGUE_DATA.Subtype subtype))
        {
            passes = lines.Choose(info, subtype, speaker, target) ? (byte)1 : (byte)0;
        }
        return passes;
    }

    private bool Choose(nint info, DIALOGUE_DATA.Subtype subtype, nint speakerAddress, nint targetAddress)
    {
        if (!lists.Any(list => list.Subtype == subtype) || ObjectReference.OrNull(speakerAddress)?.AsActor() is not { } speaker || voiceSilencer.PrecedesAddedLines(speaker, subtype))
        {
            return false;
        }
        int threadId = Environment.CurrentManagedThreadId;
        checks[threadId] = (speakerAddress, targetAddress);
        bool chosen = false;
        foreach (AddedLineList list in lists)
        {
            if (list.Subtype == subtype && list.Choose(speaker) is { } line)
            {
                voiceSilencer.SetChosenLine(speaker.FormId, TopicInfo.FromAddress(info).FormId, line.Responses, line.Begun);
                chosen = true;
                break;
            }
        }
        checks.TryRemove(threadId, out _);
        return chosen;
    }
}
