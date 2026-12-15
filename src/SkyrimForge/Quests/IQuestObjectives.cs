using SkyrimForge.Game;
using System.Collections.Generic;

namespace SkyrimForge.Quests;

internal interface IQuestObjectives
{
    IRuntimeQuest Quest { get; }

    bool IsDisplayed(QuestObjective objective);

    bool IsHidden(QuestObjective objective);

    bool IsCompleted(QuestObjective objective);

    bool IsFailed(QuestObjective objective);

    void Display(QuestObjective objective);

    void Complete(QuestObjective objective);

    void Fail(QuestObjective objective);

    void Hide(QuestObjective objective);

    void Reopen(QuestObjective objective);

    void SetText(QuestObjective objective, string text);

    void SetTargetReferences<TReference>(QuestObjective objective, params IEnumerable<FormId<TReference>> referenceIds) where TReference : struct, IObjectReference;
}
