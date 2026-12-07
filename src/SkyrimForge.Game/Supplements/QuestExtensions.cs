using System;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="Quest"/>.</summary>
public static class QuestExtensions
{
    extension(Quest quest)
    {
        /// <summary>Sets the text of the quest's objective with <paramref name="index"/>, adding the objective if the quest has none with that index.</summary>
        /// <returns>The objective, which the quest retains until the process exits.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        /// <remarks>Call on the game's thread.</remarks>
        public BGSQuestObjective SetObjective(ushort index, string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (quest.Objectives.Get().FirstOrNull(existing => existing.Index == index) is not { } objective)
            {
                objective = BGSQuestObjective.New();
                objective.OwnerQuest = quest;
                objective.Index = index;
                objective.Initialized = true;
                quest.Objectives.Add(objective);
            }
            objective.DisplayText = text;
            return objective;
        }

        /// <summary>Adds <paramref name="topic"/> to this quest's player dialogue, in the branch it starts or else in a new top-level branch.</summary>
        /// <returns>Whether the quest's branch table lists the branch afterward.</returns>
        /// <remarks>The dialogue menu lists only the starting topics of top-level branches. Call on the game's thread, while no conversation is open.</remarks>
        /// <exception cref="InvalidOperationException">The topic starts no branch, and the game's form factory created none.</exception>
        public bool AddPlayerTopic(Topic topic) =>
            NativeSupplements.SF_Repair_TESQuest_BranchedDialogue_Emplace(quest.Address, (int)DIALOGUE_TYPES.DIALOGUE_TYPE.kPlayerDialogue, FindBranch(quest, topic).Address, topic.Address);

        /// <summary>Adds <paramref name="topic"/> to the end of this quest's topics of the topic's type, such as combat or miscellaneous dialogue.</summary>
        /// <remarks>
        /// The game checks the topics of a type in order, so the topic is checked after those already listed.
        /// The game's worker threads read a started quest's topics as actors choose lines, so call this on the game's thread before the quest first starts.
        /// </remarks>
        /// <exception cref="ArgumentException">The topic's type is not one from scene to miscellaneous dialogue. A quest lists player and command dialogue by branch.</exception>
        public void AddTopic(Topic topic)
        {
            DIALOGUE_TYPES.DIALOGUE_TYPE type = topic.Data.Type;
            if (type is < DIALOGUE_TYPES.DIALOGUE_TYPE.kBranchedTotal or >= DIALOGUE_TYPES.DIALOGUE_TYPE.kTotal)
            {
                throw new ArgumentException($"The topic's type is {type}, and only a type from kSceneDialogue to kMiscellaneous can be added.", nameof(topic));
            }
            NativeSupplements.SF_Repair_TESQuest_Topics_PushBack(quest.Address, (int)type, topic.Address);
        }

        /// <summary>Returns whether the quest's stage <paramref name="stage"/> is done, as Papyrus's IsStageDone does.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="stage"/> is outside 0 to 65535.</exception>
        /// <remarks>Returns <c>false</c> if the quest has no such stage. Call on the game's thread.</remarks>
        public bool IsStageDone(int stage)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(stage);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(stage, ushort.MaxValue);
            return quest.ExecutedStages.Get().FirstOrNull(candidate => candidate.Data.Index == stage)?.Data.Flags.HasFlag(QUEST_STAGE_DATA.Flag.kDone) == true;
        }

        internal void StopIfEnabledAndNotStopping()
        {
            if (quest.IsEnabled() && !quest.IsStopping())
            {
                quest.Stop();
            }
        }
    }

    private static BGSDialogueBranch FindBranch(Quest quest, Topic topic)
    {
        if (topic.OwnerBranch is { } ownerBranch && ownerBranch.StartingTopic == topic)
        {
            return ownerBranch;
        }
        BGSDialogueBranch branch = RuntimeForms.Create(FormType.DialogueBranch).AsBGSDialogueBranch()!.Value;
        branch.Flags |= BGSDialogueBranch.Flag.kTopLevel;
        branch.Quest = quest;
        branch.StartingTopic = topic;
        branch.Type = DIALOGUE_TYPES.DIALOGUE_TYPE.kPlayerDialogue;
        topic.OwnerBranch = branch;
        topic.OwnerQuest = quest;
        return branch;
    }
}

internal static partial class NativeSupplements
{
    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_Repair_TESQuest_BranchedDialogue_Emplace(nint quest, int type, nint branch, nint topic);

    [LibraryImport(library)]
    internal static partial void SF_Repair_TESQuest_Topics_PushBack(nint quest, int type, nint topic);
}
