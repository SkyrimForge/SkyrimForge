using SkyrimForge.Events;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

// Every package whose condition passes is placed in the actor's instance of the alias, in the order added.
// The game runs the first of them whose schedule includes the current time and whose record's conditions pass, ahead of the actor's own packages.
// A package given with Actor.PutCreatedPackage ends as it completes, and the actor's own package then runs.
internal sealed class AliasPackages(string questName, Func<QuestReferenceAlias, FormId<ObjectReference>?> getReference, Func<Actor, bool> isBusy, Action<QuestReferenceAlias, ObjectReference, IReadOnlyList<Package>> setPackages, LinkedRefChanges linkedRefs, IGameSession session, ILog log)
{
    private readonly List<AliasPackage> packages = [];

    private readonly Dictionary<QuestReferenceAlias, AppliedPackages> appliedPackages = [];


    internal ISubscription Add(QuestReferenceAlias alias, FormId<Package> packageId, Func<Actor, bool>? condition) => Add(new AliasPackage(alias, packageId, condition));

    internal ISubscription Add(QuestReferenceAlias alias, LinkedRefPackage package, Func<FormId<ObjectReference>?> getLinkedRefId, Func<Actor, bool>? condition) =>
        Add(new AliasPackage(alias, package, getLinkedRefId, condition));

    internal ISubscription AddTravelPackage(QuestReferenceAlias alias, Func<FormId<ObjectReference>?> getDestinationId, uint radius, Func<Actor, bool>? condition, PACKAGE_DATA.PreferredSpeed? speed) =>
        Add(new AliasPackage(alias, getDestinationId, radius, condition, new SessionValue<Package?>(session, () => CreateTravelPackage(alias, speed))));

    private PackageRegistration Add(AliasPackage aliasPackage)
    {
        packages.Add(aliasPackage);
        return new PackageRegistration(this, aliasPackage);
    }

    private void Remove(AliasPackage aliasPackage)
    {
        if (!packages.Remove(aliasPackage))
        {
            return;
        }
        linkedRefs.Release(aliasPackage);
        if (appliedPackages.GetValueOrDefault(aliasPackage.Alias) is { } applied && applied.Entries.Any(entry => entry.AliasPackage == aliasPackage))
        {
            // The remaining packages are placed without first clearing the alias instance's packages, so a current package other than the removed one is not started again.
            Replace(aliasPackage.Alias, applied, [.. applied.Entries.Where(entry => entry.AliasPackage != aliasPackage)]);
        }
    }

    // A completed travel package stays completed after its location changes,
    // so a travel package is restarted when its actor, after reaching the location, is stationary outside it.
    internal void Run()
    {
        foreach (IGrouping<QuestReferenceAlias, AliasPackage> stack in packages.ToArray().GroupBy(aliasPackage => aliasPackage.Alias))
        {
            if (getReference(stack.Key)?.FormOrNull is not { } reference || reference.AsActor() is not { } actor || !actor.Is3DLoaded() || actor.IsDead() || isBusy(actor))
            {
                continue;
            }
            List<PreparedPackage> selected = PreparePassingPackages(actor, stack);
            foreach (AliasPackage other in stack.Where(aliasPackage => !selected.Any(package => package.AliasPackage == aliasPackage)))
            {
                linkedRefs.Release(other);
            }
            if (selected.Count == 0)
            {
                RemoveAppliedPackages(stack.Key);
                continue;
            }
            AppliedPackages? applied = appliedPackages.GetValueOrDefault(stack.Key) is { } previous && previous.ReferenceId == reference.FormId ? previous : null;
            // While a run-once package runs, such as one of type kMovementBlocked, Actor.GetCurrentPackage returns it in place of the process's current package.
            FormId<Package>? currentPackageId = actor.ActorRuntimeData.CurrentProcess?.CurrentPackage.Package?.FormId;
            if (applied != null && selected.FirstOrDefault(package => applied.IsRetargeted(package) && package.Package.FormId == currentPackageId) is { } retargeted)
            {
                Place(reference, actor, stack.Key, selected, applied, true);
                log.Write($"The quest \"{questName}\" restarted, for {actor.FormId} of its alias \"{stack.Key.Name}\", {Describe([retargeted])}.");
            }
            else if (applied == null || !applied.Matches(selected))
            {
                Place(reference, actor, stack.Key, selected, applied, false);
                log.Write($"The quest \"{questName}\" gave {actor.FormId}, of its alias \"{stack.Key.Name}\", {Describe(selected)}.");
            }
            else if (IsStoppedOutsideRadius(actor, selected, applied))
            {
                Place(reference, actor, stack.Key, selected, applied, true);
            }
        }
    }

    // A loaded game's alias instances have no packages.
    internal void ClearAppliedPackages() => appliedPackages.Clear();

    internal void ReleaseAlias(QuestReferenceAlias alias)
    {
        foreach (AliasPackage aliasPackage in packages.Where(aliasPackage => aliasPackage.Alias == alias))
        {
            linkedRefs.Release(aliasPackage);
        }
        RemoveAppliedPackages(alias);
    }

    // The packages whose conditions pass, in the order added, with only the first linked-ref package of each link keyword, since an actor's link is set per keyword.
    private List<PreparedPackage> PreparePassingPackages(Actor actor, IEnumerable<AliasPackage> stack)
    {
        List<PreparedPackage> selected = [];
        foreach (AliasPackage aliasPackage in stack)
        {
            if (aliasPackage.LinkedPackage is { } linkedPackage
                && selected.Any(package => package.AliasPackage.LinkedPackage is { } earlier && earlier.KeywordId == linkedPackage.KeywordId))
            {
                continue;
            }
            if (Passes(aliasPackage, actor) && Prepare(actor, aliasPackage) is { } preparedPackage)
            {
                selected.Add(preparedPackage);
            }
        }
        return selected;
    }

    private bool Passes(AliasPackage aliasPackage, Actor actor)
    {
        return ConditionGlobal.Evaluate(
            () =>
            {
                return aliasPackage.Condition?.Invoke(actor) != false && aliasPackage switch
                {
                    { LinkedPackage: { } linkedPackage } =>
                        linkedPackage.PackageId.FormOrNull != null
                        && (linkedPackage.KeywordId is not { } keywordId || keywordId.FormOrNull != null)
                        && aliasPackage.GetLinkedRefId!()?.FormOrNull != null,
                    { PackageId: { } packageId } => packageId.FormOrNull != null,
                    _ => aliasPackage.GetDestinationId!()?.FormOrNull != null
                };
            },
            ex => log.Write($"The condition of {aliasPackage.Name} on the alias \"{aliasPackage.Alias.Name}\" of the quest \"{questName}\" threw: {ex}"));
    }

    private PreparedPackage? Prepare(Actor actor, AliasPackage aliasPackage)
    {
        if (aliasPackage.PackageId is { } packageId)
        {
            return new PreparedPackage(aliasPackage, packageId.Form, null, aliasPackage.LinkedPackage != null ? SetLink(actor, aliasPackage, aliasPackage.LinkedPackage) : null);
        }
        if (aliasPackage.GetDestinationId!() is not { } destinationId || destinationId.FormOrNull is not { } nearReference || aliasPackage.RuntimePackage!.Value is not { } travelPackage)
        {
            return null;
        }
        return new PreparedPackage(aliasPackage, travelPackage, nearReference, null);
    }

    // Removing the packages and placing them again in one frame, with the actor's packages evaluated after each, starts a completed package again.
    // Evaluating the actor's packages alone does not.
    private void Place(ObjectReference reference, Actor actor, QuestReferenceAlias alias, List<PreparedPackage> selected, AppliedPackages? applied, bool restart)
    {
        foreach (PreparedPackage preparedPackage in selected)
        {
            if (preparedPackage.NearReference is { } nearReference)
            {
                TravelPackages.SetLocation(preparedPackage.Package, nearReference, preparedPackage.AliasPackage.Radius);
            }
        }
        if (restart)
        {
            setPackages(alias, reference, []);
            actor.EvaluatePackage(true, false);
        }
        setPackages(alias, reference, [.. selected.Select(preparedPackage => preparedPackage.Package)]);
        actor.EvaluatePackage(true, false);
        appliedPackages[alias] = new AppliedPackages(reference.FormId, [.. selected.Select(preparedPackage => new AppliedEntry(preparedPackage))], actor.GetPosition())
        {
            ReachedPackage = restart ? null : applied?.ReachedPackage
        };
    }

    private static bool IsStoppedOutsideRadius(Actor actor, List<PreparedPackage> selected, AppliedPackages applied)
    {
        const float restartMargin = 60f;
        const float stationaryDistance = 8f;
        const int requiredStationaryChecks = 4;
        if (selected.FirstOrDefault(preparedPackage => preparedPackage.NearReference != null && preparedPackage.Package.FormId == actor.GetCurrentPackage()?.FormId) is not
            { NearReference: { } nearReference } current)
        {
            applied.ReachedPackage = null;
            applied.StationaryCheckCount = 0;
            return false;
        }
        NiPoint3 position = actor.GetPosition();
        bool isStationary = position.GetDistance(applied.Position) < stationaryDistance;
        applied.Position = position;
        // The game starts a package again each time the actor's package changes to it, so after a change the actor must reach the location again before stationary checks count.
        bool isOutside = position.GetDistance(nearReference.GetPosition()) > current.AliasPackage.Radius + restartMargin;
        applied.ReachedPackage = !isOutside || applied.ReachedPackage == current.AliasPackage ? current.AliasPackage : null;
        applied.StationaryCheckCount = isStationary && isOutside && applied.ReachedPackage != null ? applied.StationaryCheckCount + 1 : 0;
        return applied.StationaryCheckCount >= requiredStationaryChecks;
    }

    private void RemoveAppliedPackages(QuestReferenceAlias alias)
    {
        if (appliedPackages.GetValueOrDefault(alias) is { } applied)
        {
            Replace(alias, applied, []);
        }
    }

    private void Replace(QuestReferenceAlias alias, AppliedPackages applied, AppliedEntry[] entries)
    {
        if (entries.Length == 0)
        {
            appliedPackages.Remove(alias);
        }
        else
        {
            applied.Entries = entries;
        }
        if (applied.ReferenceId.FormOrNull is not { } reference)
        {
            return;
        }
        setPackages(alias, reference, [.. entries.Select(entry => entry.PackageId.FormOrNull).OfType<Package>()]);
        if (reference.AsActor() is { } actor && !actor.IsDead())
        {
            actor.EvaluatePackage(true, false);
        }
    }

    private static string Describe(IEnumerable<PreparedPackage> selected) => string.Join(", then ", selected.Select(preparedPackage => preparedPackage.AliasPackage.Name
        + (preparedPackage.NearReference is { } nearReference ? $" (near {nearReference.FormId})"
            : preparedPackage.NewLinkTarget is { } target ? $" (with the actor's link set to {target.FormId})" : "")));

    private ObjectReference? SetLink(Actor actor, AliasPackage aliasPackage, LinkedRefPackage linkedPackage)
    {
        if (aliasPackage.GetLinkedRefId!()?.FormOrNull is not { } target)
        {
            return null;
        }
        Keyword? keyword = linkedPackage.KeywordId?.Form;
        if (linkedRefs.HasLink(aliasPackage, actor, keyword, target))
        {
            return null;
        }
        linkedRefs.SetLink(aliasPackage, actor, keyword, target);
        return target;
    }

    private Package? CreateTravelPackage(QuestReferenceAlias alias, PACKAGE_DATA.PreferredSpeed? speed)
    {
        Package? package = TravelPackages.Create(speed);
        if (package == null)
        {
            log.Write($"The game created no travel package with a location for the alias \"{alias.Name}\" of the quest \"{questName}\", so none is given.");
        }
        return package;
    }

    // A class rather than a record, so removing one registration never removes an equal one.
    private sealed class AliasPackage
    {
        internal AliasPackage(QuestReferenceAlias alias, FormId<Package> packageId, Func<Actor, bool>? condition)
        {
            Alias = alias;
            PackageId = packageId;
            Condition = condition;
        }

        internal AliasPackage(QuestReferenceAlias alias, LinkedRefPackage linkedPackage, Func<FormId<ObjectReference>?> getLinkedRefId, Func<Actor, bool>? condition)
        {
            Alias = alias;
            PackageId = linkedPackage.PackageId;
            LinkedPackage = linkedPackage;
            GetLinkedRefId = getLinkedRefId;
            Condition = condition;
        }

        internal AliasPackage(QuestReferenceAlias alias, Func<FormId<ObjectReference>?> getDestinationId, uint radius, Func<Actor, bool>? condition, SessionValue<Package?> runtimePackage)
        {
            Alias = alias;
            GetDestinationId = getDestinationId;
            Radius = radius;
            Condition = condition;
            RuntimePackage = runtimePackage;
        }

        internal QuestReferenceAlias Alias { get; }

        internal Func<Actor, bool>? Condition { get; }

        internal FormId<Package>? PackageId { get; }

        internal LinkedRefPackage? LinkedPackage { get; }

        internal Func<FormId<ObjectReference>?>? GetLinkedRefId { get; }

        internal Func<FormId<ObjectReference>?>? GetDestinationId { get; }

        internal uint Radius { get; }

        internal SessionValue<Package?>? RuntimePackage { get; }

        internal string Name => PackageId is { } packageId ? $"the package {packageId}" : "the travel package";
    }

    private sealed record PreparedPackage(AliasPackage AliasPackage, Package Package, ObjectReference? NearReference, ObjectReference? NewLinkTarget);

    private sealed record AppliedEntry(AliasPackage AliasPackage, FormId<Package> PackageId, FormId<ObjectReference>? NearReferenceId)
    {
        internal AppliedEntry(PreparedPackage preparedPackage) : this(preparedPackage.AliasPackage, preparedPackage.Package.FormId, preparedPackage.NearReference?.FormId)
        {
        }
    }

    private sealed class AppliedPackages(FormId<ObjectReference> referenceId, IReadOnlyList<AppliedEntry> entries, NiPoint3 position)
    {
        internal FormId<ObjectReference> ReferenceId { get; } = referenceId;

        internal IReadOnlyList<AppliedEntry> Entries { get; set; } = entries;

        internal NiPoint3 Position { get; set; } = position;

        internal int StationaryCheckCount { get; set; }

        internal AliasPackage? ReachedPackage { get; set; }

        internal bool Matches(List<PreparedPackage> selected) => selected.Select(preparedPackage => new AppliedEntry(preparedPackage)).SequenceEqual(Entries);

        // Whether the package's link changed, or the package was not placed with the reference its location is near.
        internal bool IsRetargeted(PreparedPackage preparedPackage) => preparedPackage.NewLinkTarget != null || !Entries.Contains(new AppliedEntry(preparedPackage));
    }

    private sealed class PackageRegistration(AliasPackages aliasPackages, AliasPackage package) : ISubscription
    {
        public void Unsubscribe() => aliasPackages.Remove(package);
    }
}
