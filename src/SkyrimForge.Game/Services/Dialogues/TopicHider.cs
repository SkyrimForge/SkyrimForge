using SkyrimForge.Events;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

// Call members on the game's thread.
// The game deletes the topic infos of a quest's dialogue after the quest stops running, and on a start it reads them from the file again,
// clearing the conditions of an info that still exists. So this class stores no pointer to a game info or condition, and each update finds its conditions by their global.
internal sealed class TopicHider
{
    private readonly GameTarget gameTarget;
    private readonly ITimekeeper timekeeper;

    // TopicInfoClearHook stops the game from deleting an info created at runtime.
    private readonly List<(TopicInfo Info, PlayerTopic Topic)> createdInfos = [];

    // A slot's conditions compare to its global, whose value is 0, so the global identifies them.
    private readonly List<GlobalVariable> globalsBySlot = [];
    private readonly List<Actor?> speakersBySlot = [];

    private readonly Dictionary<object, (int Slot, IReadOnlyCollection<PlayerTopic> Topics)> owners = [];

    // The game never deletes a topic.
    private IReadOnlyList<Topic>? listedTopics;

    public TopicHider(GameTarget gameTarget, ITimekeeper timekeeper, IGameEvents events)
    {
        this.gameTarget = gameTarget;
        this.timekeeper = timekeeper;
        // A load frees the hidden actors' addresses.
        events.OnNewGameOrSaveLoading.Subscribe(_ => ReleaseAll());
        events.OnQuestStartStop.Subscribe(OnQuestStartStopAsync);
    }

    // The event arrives on a worker thread, and the update waits for the game's thread.
    // On 1.7.104, the game reads the infos on a worker while the quest is starting, and the event arrives after the read ends.
    private async Task OnQuestStartStopAsync(QuestStartStopEventArgs args)
    {
        if (args.Started)
        {
            await timekeeper.WaitForGameThreadAsync();
            if (speakersBySlot.Any(speaker => speaker != null))
            {
                Apply(args.FormID);
            }
        }
    }

    // The player is never the speaker, so a condition on this address matches no speaker.
    private nint NobodyAddress => gameTarget.Player.Address;

    internal void Hide(object owner, Actor speaker, IReadOnlyCollection<PlayerTopic> ownTopics)
    {
        RemoveOwner(owner);
        int slot = speakersBySlot.FindIndex(hidden => hidden?.FormId == speaker.FormId);
        if (slot < 0)
        {
            slot = speakersBySlot.FindIndex(hidden => hidden == null);
        }
        if (slot < 0)
        {
            globalsBySlot.Add(RuntimeConditions.CreateGlobal());
            speakersBySlot.Add(null);
            slot = speakersBySlot.Count - 1;
        }
        speakersBySlot[slot] = speaker;
        owners[owner] = (slot, ownTopics);
        Apply();
    }

    internal void Release(object owner)
    {
        if (RemoveOwner(owner))
        {
            Apply();
        }
    }

    private bool RemoveOwner(object owner)
    {
        if (!owners.Remove(owner, out (int Slot, IReadOnlyCollection<PlayerTopic> Topics) entry))
        {
            return false;
        }
        if (!owners.Values.Any(other => other.Slot == entry.Slot))
        {
            speakersBySlot[entry.Slot] = null;
        }
        return true;
    }

    private void ReleaseAll()
    {
        owners.Clear();
        if (speakersBySlot.Any(speaker => speaker != null))
        {
            for (int i = 0; i < speakersBySlot.Count; i++)
            {
                speakersBySlot[i] = null;
            }
            Apply();
        }
    }

    internal void AddInfo(TopicInfo info, PlayerTopic topic)
    {
        createdInfos.Add((info, topic));
        SetConditions(info, topic);
    }

    // On 1.7.104, the game's thread runs while a worker reads the infos of a starting quest, so the topics of such a quest are skipped,
    // except those of the quest whose start event is being handled. The game's thread waits while a worker deletes the infos of a stopped quest.
    private void Apply(FormId<Form>? startedQuestId = null)
    {
        // The menu lists only the starting topics of top-level branches, and the game opens a conversation with that of a blocking branch.
        listedTopics ??= FindListedTopics(gameTarget);
        foreach (Topic topic in listedTopics)
        {
            if (topic.OwnerQuest is { } quest && quest.IsStarting() && quest.FormId.Value != startedQuestId?.Value)
            {
                continue;
            }
            foreach (TopicInfo info in topic.TopicInfos.Get())
            {
                SetConditions(info, null);
            }
        }
        foreach ((TopicInfo info, PlayerTopic topic) in createdInfos)
        {
            SetConditions(info, topic);
        }
    }

    internal static IReadOnlyList<Topic> FindListedTopics(GameTarget gameTarget)
    {
        const BGSDialogueBranch.Flag listedBranches = BGSDialogueBranch.Flag.kTopLevel | BGSDialogueBranch.Flag.kBlocking;
        return [.. gameTarget.DataHandler.GetFormArray<Topic>().Where(topic => topic.FormId.Value < 0xFF000000 && topic.Data.Type == DIALOGUE_TYPES.DIALOGUE_TYPE.kPlayerDialogue
            && topic.OwnerBranch is { } branch && (branch.Flags & listedBranches) != 0 && branch.StartingTopic?.FormId == topic.FormId)];
    }

    private void SetConditions(TopicInfo info, PlayerTopic? topic)
    {
        for (int slot = 0; slot < globalsBySlot.Count; slot++)
        {
            TESConditionItem condition = FindCondition(info, globalsBySlot[slot]) ?? PrependCondition(info, globalsBySlot[slot]);
            condition.Data.FunctionData.Params.Set(0, GetParameter(slot, topic));
        }
    }

    private static TESConditionItem? FindCondition(TopicInfo info, GlobalVariable global)
    {
        for (TESConditionItem? condition = info.ObjConditions.Head; condition is { } item; condition = item.Next)
        {
            CONDITION_ITEM_DATA data = item.Data;
            if (data.GetFlags().Global && data.ComparisonValue.G?.Address == global.Address)
            {
                return item;
            }
        }
        return null;
    }

    private TESConditionItem PrependCondition(TopicInfo info, GlobalVariable global)
    {
        TESConditionItem condition = RuntimeConditions.PrependIsReference(info, NobodyAddress, 0f);
        CONDITION_ITEM_DATA data = condition.Data;
        CONDITION_ITEM_DATA.Flags flags = data.GetFlags();
        flags.Global = true;
        CONDITION_ITEM_DATA.GlobalOrFloat comparison = data.ComparisonValue;
        comparison.G = global;
        return condition;
    }

    private nint GetParameter(int slot, PlayerTopic? topic) =>
        speakersBySlot[slot] is { } speaker && (topic == null || !owners.Values.Any(entry => entry.Slot == slot && entry.Topics.Contains(topic))) ? speaker.Address : NobodyAddress;
}
