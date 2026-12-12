using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

// The game loads a reference whose cell is not loaded for an alias it fills by unique actor, or from a location alias by a location ref type,
// and the reference is persistent while the alias's quest runs. Each alias the game fills has a created quest of its own, so filling one alias restarts no other's quest.
internal sealed class AliasFillQuests(GameTarget gameTarget, ITimekeeper timekeeper, Func<QuestReferenceAlias, Quest> createQuestRecord)
{
    private readonly Dictionary<QuestReferenceAlias, FillQuest> fillQuests = [];

    // Returns the reference with which the game fills the alias, or null if it finds none.
    // Canceled once the alias is filled again or stopped before the game fills it, or once a new game or a load begins.
    internal async Task<FormId<ObjectReference>?> FillAsync(QuestReferenceAlias alias, SavedAliasFill fill, CancellationToken newGameOrSaveLoadingToken)
    {
        if (!fillQuests.TryGetValue(alias, out FillQuest? fillQuest))
        {
            fillQuest = new FillQuest(gameTarget, createQuestRecord(alias), alias.Name);
            fillQuests.Add(alias, fillQuest);
        }
        fillQuest.InterruptionSource?.Cancel();
        using CancellationTokenSource interruptionSource = CancellationTokenSource.CreateLinkedTokenSource(newGameOrSaveLoadingToken);
        fillQuest.InterruptionSource = interruptionSource;
        try
        {
            Quest quest = fillQuest.Quest;
            // Stopped again each frame, since a stop made at a load leaves the quest enabled until a frame after the load.
            while (quest.IsEnabled() || quest.IsStopping())
            {
                quest.StopIfEnabledAndNotStopping();
                await timekeeper.WaitAsync(TimeSpan.Zero, cancellationToken: interruptionSource.Token);
            }
            fillQuest.SetFill(fill);
            if (!quest.Start())
            {
                throw new InvalidOperationException($"The game did not start the quest that fills the alias \"{alias.Name}\".");
            }
            while (quest.IsStarting())
            {
                await timekeeper.WaitAsync(TimeSpan.Zero, cancellationToken: interruptionSource.Token);
            }
            return fillQuest.GetReference();
        }
        finally
        {
            if (fillQuest.InterruptionSource == interruptionSource)
            {
                fillQuest.InterruptionSource = null;
            }
        }
    }

    internal FormId<Quest>? GetQuestId(QuestReferenceAlias alias) => fillQuests.GetValueOrDefault(alias)?.Quest.FormId;

    // A save records the quest that fills an alias as a promotion owner of the reference, and no save contains the quest. A load resolves the owner to null,
    // or to whichever form has the quest's ID, which can be another alias's fill quest.
    // A quest removes itself as an owner only when it releases a reference that its promoted references list, and it lists a reference once,
    // so an owner entry that no such quest removes would leave the reference persistent.
    internal void RemoveSavedOwners(FormId<ObjectReference> referenceId, FormId<Quest> savedQuestId)
    {
        if (referenceId.FormOrNull is { } reference && reference.ExtraList.GetByType(ExtraDataType.kPromotedRef)?.AsExtraPromotedRef() is { } promotedRef)
        {
            List<Form?> savedOwners = [.. promotedRef.PromotedRefOwners.GetSlots().Where(owner => owner == null || owner.Value.FormId.Value == savedQuestId.Value)];
            if (savedOwners.FirstOrDefault(owner => owner?.AsQuest() is { } quest && quest.PromotedRefs.Contains(reference)) is { } releasingQuest)
            {
                savedOwners.Remove(releasingQuest);
            }
            foreach (Form? owner in savedOwners)
            {
                gameTarget.DynamicPersistenceManager.DemoteReference(reference, owner);
            }
        }
    }

    // Stopping the quest lets the game unload the reference once its cell is unloaded.
    internal void Stop(QuestReferenceAlias alias)
    {
        if (fillQuests.TryGetValue(alias, out FillQuest? fillQuest))
        {
            fillQuest.InterruptionSource?.Cancel();
            fillQuest.Quest.StopIfEnabledAndNotStopping();
        }
    }

    private sealed class FillQuest
    {
        private readonly Alias locationAliasObject;
        private readonly Alias referenceAliasObject;

        internal FillQuest(GameTarget gameTarget, Quest quest, string aliasName)
        {
            Quest = quest;
            // Temporary, so the game records no change to the quest and no save contains it.
            // A load creates each quest the save contains whose ID no form has. The quest it creates has no name, and it can be enabled.
            // The journal omits the objectives of a temporary quest, and a fill quest has none.
            RuntimeForms.SetTemporary(quest, true);
            locationAliasObject = QuestRecordAliases.CreateLocationAliasObject(gameTarget, quest, 0, "Location");
            locationAliasObject.FillType = Alias.FILL_TYPE.kForced;
            referenceAliasObject = QuestRecordAliases.CreateReferenceAliasObject(gameTarget, quest, 1, aliasName);
            // Optional, so the quest starts when the game finds no reference.
            // The other flags admit a reserved, disabled, dead, or destroyed reference, as QuestReferenceAlias.Fill does.
            referenceAliasObject.Flags = Alias.FLAGS.kOptional | Alias.FLAGS.kAllowReserved | Alias.FLAGS.kAllowDisabled | Alias.FLAGS.kAllowDead | Alias.FLAGS.kAllowDestroyed;
        }

        internal Quest Quest { get; }

        internal CancellationTokenSource? InterruptionSource { get; set; }

        internal FormId<ObjectReference>? GetReference() => ReferenceAlias.FromAddress(referenceAliasObject.Address).GetReference()?.FormId;

        internal void SetFill(SavedAliasFill fill)
        {
            Alias alias = referenceAliasObject;
            ReferenceAlias referenceAlias = ReferenceAlias.FromAddress(alias.Address);
            if (fill.ActorBaseId is { } actorBaseId)
            {
                alias.FillType = Alias.FILL_TYPE.kUniqueActor;
                ReferenceAlias.UniqueActorFillData uniqueActor = referenceAlias.FillData.UniqueActor;
                uniqueActor.UniqueActor = actorBaseId.Form;
                Quest.Aliases.Replace([alias]);
            }
            else
            {
                LocationAlias locationAlias = LocationAlias.FromAddress(locationAliasObject.Address);
                locationAlias.ForcedLocation = fill.LocationId!.Value.Form;
                alias.FillType = Alias.FILL_TYPE.kFromAlias;
                ReferenceAlias.FromAliasFillData fromAlias = referenceAlias.FillData.FromAlias;
                fromAlias.ForcedFromAlias = locationAliasObject.AliasID;
                fromAlias.ForcedRefType = fill.LocationRefTypeId!.Value.Form;
                Quest.Aliases.Replace([locationAliasObject, alias]);
            }
        }
    }
}
