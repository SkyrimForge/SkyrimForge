using SkyrimForge.Events;
using SkyrimForge.Papyrus;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class RuntimeQuestAliases(IRuntimeQuest quest, RuntimeQuestFactory factory, GameTarget gameTarget, IGameEvents events, ITimekeeper timekeeper, IGameSession session, SavedQuestStore store, RuntimeQuestRecord record, AliasPackages packages, AliasActorState actorState, QuestDeclaration declaration) : IQuestAliases
{
    private static readonly TimeSpan distanceCheckInterval = TimeSpan.FromSeconds(1);

    public IRuntimeQuest Quest { get; } = quest;

    internal AliasPackages Packages { get; } = packages;

    internal AliasFillQuests FillQuests { get; } = new(gameTarget, timekeeper, alias => record.CreateForm($"{quest.Name}: {alias.Name}"));

    public IQuestReferenceAliasEvents GetEvents(QuestReferenceAlias alias) => new QuestReferenceAliasEvents(events, () => GetReference(alias));

    public ISubscription AddPackage(QuestReferenceAlias alias, FormId<Package> packageId, Func<Actor, bool>? condition) =>
        RunPackages(Packages.Add(alias, packageId, condition));

    public ISubscription AddPackage(QuestReferenceAlias alias, LinkedRefPackage package, Func<FormId<ObjectReference>?> getLinkedRefId, Func<Actor, bool>? condition)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(getLinkedRefId);
        return RunPackages(Packages.Add(alias, package, getLinkedRefId, condition));
    }

    public ISubscription AddTravelPackage(QuestReferenceAlias alias, Func<FormId<ObjectReference>?> getDestinationId, uint radius, Func<Actor, bool>? condition, PACKAGE_DATA.PreferredSpeed? speed)
    {
        ArgumentNullException.ThrowIfNull(getDestinationId);
        return RunPackages(Packages.AddTravelPackage(alias, getDestinationId, radius, condition, speed));
    }

    private ISubscription RunPackages(ISubscription registration)
    {
        factory.StartAliasPackageRuns();
        return registration;
    }

    private void ReleaseAlias(QuestReferenceAlias alias, FormId<ObjectReference>? nextReferenceId)
    {
        FormId<ObjectReference>? referenceId = GetReference(alias);
        // A runtime alias object cannot be emptied, so the alias's flags and keywords apply to its last reference until its instance is removed.
        if ((alias.IsQuestObject || alias.IsEssential || alias.IsProtected || alias.Keywords.Count > 0) && referenceId != nextReferenceId
            && referenceId?.FormOrNull is { } reference)
        {
            record.RemoveAliasInstance(alias, reference);
        }
        if (store.Read().Aliases.GetValueOrDefault(alias.Name)?.HasCreatedMarker == true && referenceId?.FormOrNull is { } marker)
        {
            marker.DisableAndDelete();
        }
        actorState.Apply(alias, referenceId, false);
        Packages.ReleaseAlias(alias);
    }

    public void Fill<TReference>(QuestReferenceAlias alias, FormId<TReference> referenceId) where TReference : struct, IObjectReference =>
        Fill(alias, referenceId.Cast<ObjectReference>(), false);

    private void Fill(QuestReferenceAlias alias, FormId<ObjectReference> referenceId, bool createdMarker)
    {
        FillQuests.Stop(alias);
        Fill(alias, new SavedAlias(referenceId, createdMarker, null, null));
    }

    private void Fill(QuestReferenceAlias alias, SavedAlias savedAlias)
    {
        ReleaseAlias(alias, savedAlias.ReferenceId);
        SetAlias(alias, savedAlias);
        if (alias.DisplayName != null)
        {
            savedAlias.ReferenceId.FormOrNull?.SetDisplayName(alias.DisplayName, true);
        }
        ApplyToReference(alias, savedAlias.ReferenceId);
    }

    public Task<FormId<ObjectReference>?> FillUniqueActorAsync(QuestReferenceAlias alias, FormId<ActorBase> actorBaseId) =>
        FillAsync(alias, new SavedAliasFill(actorBaseId, null, null));

    public Task<FormId<ObjectReference>?> FillFromLocationAsync(QuestReferenceAlias alias, FormId<Location> locationId, FormId<LocationRefType> locationRefTypeId) =>
        FillAsync(alias, new SavedAliasFill(null, locationId, locationRefTypeId));

    private async Task<FormId<ObjectReference>?> FillAsync(QuestReferenceAlias alias, SavedAliasFill fill)
    {
        FormId<ObjectReference>? referenceId = await FillQuests.FillAsync(alias, fill, session.NewGameOrSaveLoading);
        if (referenceId is { } id)
        {
            Fill(alias, new SavedAlias(id, false, fill, FillQuests.GetQuestId(alias)));
        }
        else
        {
            Clear(alias);
        }
        return referenceId;
    }

    // No save contains the quest that fills an alias, and the reference is persistent only while that quest runs, so each saved fill is made again.
    internal Task ApplyFillsAsync()
    {
        List<Task> fillTasks = [];
        SavedQuest savedQuest = store.Read();
        foreach (QuestReferenceAlias alias in declaration.Aliases)
        {
            if (savedQuest.Aliases.GetValueOrDefault(alias.Name) is { Fill: { } fill, FillQuestId: { } fillQuestId } savedAlias)
            {
                fillTasks.Add(RefillAsync(alias, savedAlias.ReferenceId, fill, fillQuestId));
            }
            else
            {
                FillQuests.Stop(alias);
            }
        }
        return Task.WhenAll(fillTasks);
    }

    private async Task RefillAsync(QuestReferenceAlias alias, FormId<ObjectReference> savedReferenceId, SavedAliasFill fill, FormId<Quest> savedQuestId)
    {
        try
        {
            await FillAsync(alias, fill);
        }
        finally
        {
            // Also when the refill fails, or filling or emptying the alias cancels it, since the saved owner would leave the saved reference persistent.
            if (!session.NewGameOrSaveLoading.IsCancellationRequested)
            {
                FillQuests.RemoveSavedOwners(savedReferenceId, savedQuestId);
            }
        }
    }

    // The game makes an actor essential or protected while the actor has an instance of an alias with the flag,
    // and a reference has the keywords of each alias it has an instance of, whether or not the quest is running.
    private void ApplyToReference(QuestReferenceAlias alias, FormId<ObjectReference>? referenceId)
    {
        actorState.Apply(alias, referenceId, true);
        if ((alias.IsEssential || alias.IsProtected || alias.Keywords.Count > 0) && referenceId?.FormOrNull is { } reference)
        {
            record.AddAliasInstance(alias, reference);
        }
    }

    public Actor CreateActor(QuestReferenceAlias alias, FormId<ActorBase> actorBaseId, NiPoint3 position, bool persistent)
    {
        Actor actor = gameTarget.Player.PlaceActor(gameTarget.DataHandler, actorBaseId, position, persistent: persistent);
        Fill(alias, actor.FormId);
        return actor;
    }

    public async Task<Actor> CreateActorAsync(QuestReferenceAlias alias, FormId<ActorBase> actorBaseId, NiPoint3 position, FormId<Outfit>? outfitId, IReadOnlyList<FormId<Weapon>>? weaponIds,
        bool persistent, CancellationToken cancellationToken)
    {
        Actor actor = CreateActor(alias, actorBaseId, position, persistent);
        // Looked up again after each await, during which the game can free the actor.
        ReferenceHandle<Actor> handle = actor.Handle;
        TimeSpan loadTimeout = TimeSpan.FromSeconds(10);
        TimeSpan equipTime = TimeSpan.FromSeconds(2);
        using (CancellationTokenSource stopSource = LinkToGame(cancellationToken))
        {
            await actor.WaitFor3DLoadAsync(timekeeper, loadTimeout, stopSource.Token);
            actor = handle.Reference;
            if (outfitId is { } outfit)
            {
                actor.SetOutfit(outfit.Form);
            }
            if (weaponIds == null)
            {
                return actor;
            }
            await timekeeper.WaitAsync(equipTime, cancellationToken: stopSource.Token);
            actor = handle.Reference;
            List<(TESBoundObject Weapon, int Count)> heldWeapons;
            using (DisposableGameList<KeyValuePair<TESBoundObject, (int First, InventoryEntryData Second)>> inventory = actor.GetInventory())
            {
                heldWeapons = [.. inventory.Where(item => item.Key.AsWeapon() != null && item.Value.First > 0).Select(item => (item.Key, item.Value.First))];
            }
            foreach ((TESBoundObject heldWeapon, int count) in heldWeapons)
            {
                actor.RemoveItem(heldWeapon, count, ITEM_REMOVE_REASON.kRemove, null, null);
            }
            foreach (FormId<Weapon> weaponId in weaponIds)
            {
                actor.AddObjectToContainer(weaponId.Form, null, 1, null);
            }
            if (weaponIds.Count > 0)
            {
                gameTarget.ActorEquipManager.EquipObject(actor, weaponIds[0].Form, forceEquip: true, playSounds: false);
            }
            return actor;
        }
    }

    public ObjectReference CreateMarker(QuestReferenceAlias alias, NiPoint3 position)
    {
        ObjectReference marker = gameTarget.Player.Place(gameTarget.DataHandler, KnownForms.XMarker, position);
        Fill(alias, marker.FormId, true);
        return marker;
    }

    public async Task DisableAndClearAsync(QuestReferenceAlias alias, float distance, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using (CancellationTokenSource stopSource = LinkToGame(cancellationToken))
        {
            stopSource.Token.ThrowIfCancellationRequested();
            if (GetReference(alias) is not { } referenceId)
            {
                return;
            }
            // Looked up by its handle after each wait, since the game can free the reference and give its form ID to another.
            ReferenceHandle<ObjectReference>? handle = referenceId.FormOrNull?.Handle;
            for (TimeSpan elapsed = TimeSpan.Zero; elapsed < timeout && handle?.ReferenceOrNull?.GetDistance(gameTarget.Player) < distance; elapsed += distanceCheckInterval)
            {
                await timekeeper.WaitAsync(distanceCheckInterval, cancellationToken: stopSource.Token);
            }
            if (handle?.ReferenceOrNull is { } reference)
            {
                await reference.Papyrus.Disable(true);
            }
            stopSource.Token.ThrowIfCancellationRequested();
            if (GetReference(alias) == referenceId)
            {
                Clear(alias);
            }
        }
    }

    // Linked to the game the call begins in, so a reference created in one game never fills or empties an alias in the next.
    private CancellationTokenSource LinkToGame(CancellationToken cancellationToken) => CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, session.NewGameOrSaveLoading);

    public void Clear(QuestReferenceAlias alias)
    {
        ReleaseAlias(alias, null);
        FillQuests.Stop(alias);
        SetAlias(alias, null);
    }

    private void SetAlias(QuestReferenceAlias alias, SavedAlias? savedAlias)
    {
        SavedQuest savedQuest = store.Read();
        Dictionary<string, SavedAlias> aliases = new(savedQuest.Aliases);
        if (savedAlias != null)
        {
            aliases[alias.Name] = savedAlias;
        }
        else
        {
            aliases.Remove(alias.Name);
        }
        record.Write(savedQuest with { Aliases = aliases });
    }

    public void Fill(QuestLocationAlias alias, FormId<Location> locationId) => SetLocation(alias, locationId);

    public void Clear(QuestLocationAlias alias) => SetLocation(alias, null);

    private void SetLocation(QuestLocationAlias alias, FormId<Location>? locationId)
    {
        SavedQuest savedQuest = store.Read();
        Dictionary<string, FormId<Location>> locationAliasIds = new(savedQuest.LocationAliases);
        if (locationId is { } id)
        {
            locationAliasIds[alias.Name] = id;
        }
        else
        {
            locationAliasIds.Remove(alias.Name);
        }
        record.Write(savedQuest with { LocationAliases = locationAliasIds });
    }

    public FormId<Location>? GetLocationId(QuestLocationAlias alias) => store.GetLocationId(alias);

    public IQuestLocationAliasEvents GetEvents(QuestLocationAlias alias) => new QuestLocationAliasEvents(gameTarget, events, () => GetLocationId(alias));

    // A save does not record the quest, so a reference can be without its instance of the alias after a load.
    internal void ApplyToReferences()
    {
        foreach (QuestReferenceAlias alias in declaration.Aliases)
        {
            ApplyToReference(alias, GetReference(alias));
        }
    }

    // The game returns no form for a reference that is not persistent while its cell is unloaded, so the reference's aliases are applied as its cell attaches.
    internal void ApplyToAttachedReference(ObjectReference reference)
    {
        foreach (QuestReferenceAlias alias in declaration.Aliases)
        {
            if (GetReference(alias) == reference.FormId)
            {
                ApplyToReference(alias, reference.FormId);
            }
        }
    }

    public FormId<ObjectReference>? GetReference(QuestReferenceAlias alias) => store.GetReference(alias);

    internal void ReleaseAllAliases()
    {
        foreach (QuestReferenceAlias alias in declaration.Aliases)
        {
            ReleaseAlias(alias, null);
            FillQuests.Stop(alias);
        }
    }
}
