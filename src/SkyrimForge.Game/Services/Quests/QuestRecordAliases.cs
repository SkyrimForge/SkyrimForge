using SkyrimForge.Hooks;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

// A started quest looks up the alias object for each alias ID in its objectives' targets, and the process ends if it finds none.
// CommonLib declares no function that empties an alias object, so one whose alias is emptied remains filled with its last reference.
internal sealed class QuestRecordAliases
{
    private readonly GameTarget gameTarget;
    private readonly Quest record;

    // The index of each alias object is its alias ID.
    private readonly List<ReferenceAlias> aliasObjects = [];

    private readonly Dictionary<QuestReferenceAlias, uint> referenceAliasIds = [];
    private readonly Dictionary<QuestLocationAlias, uint> locationAliasIds = [];
    private readonly Dictionary<(ushort Objective, int Position), uint> referenceTargetIds = [];

    // Forcing an alias object to its current reference adds no instance, so Force adds one if RemoveInstance removed it.
    private readonly HashSet<uint> removedInstanceIds = [];

    internal QuestRecordAliases(GameTarget gameTarget, Quest record, QuestDeclaration declaration) : this(gameTarget, record, declaration.Aliases, declaration.LocationAliases, true)
    {
        // The game's map from each reference alias to the keyword form that lists its keywords.
        // BGSRefAlias::Load adds an entry as it reads an alias's keywords from a quest record, TESObjectREFR::HasKeyword looks up each alias the reference has an instance of,
        // and the alias's destructor erases the alias's entry and deletes the form.
        // The address library has identifiers for the map's fields from offset 8, the address the game's own functions receive, and Skyrim VR's library has none of them.
        GameVariable keywordFormMapFields = new(502236, 369286, 0, 0x1E910F0);
        const int keywordFormMapFieldsOffset = 8;
        foreach ((QuestReferenceAlias alias, uint id) in referenceAliasIds)
        {
            Keyword[] keywords = [.. alias.Keywords.Select(keywordId => keywordId.FormOrNull).WhereNotNull()];
            if (keywords.Length > 0)
            {
                // CommonLib asserts this size for BGSKeywordForm.
                BGSKeywordForm keywordForm = BGSKeywordForm.FromAddress(GameHeap.AllocateObject(gameTarget, 0x18, "BGSKeywordForm"));
                keywordForm.AddKeywords(keywords);
                NativeSupplements.SF_AliasKeywordForms_Add(AddressLibrary.Resolve(keywordFormMapFields) - keywordFormMapFieldsOffset, aliasObjects[(int)id].Address,
                    keywordForm.Address);
            }
        }
    }

    // A scene's record sets no quest object, essential, or protected flag and no keywords, since only the quest removes the instance as its alias empties.
    internal QuestRecordAliases(GameTarget gameTarget, Quest record, IEnumerable<QuestReferenceAlias> aliases) : this(gameTarget, record, aliases, [], false)
    {
    }

    private QuestRecordAliases(GameTarget gameTarget, Quest record, IEnumerable<QuestReferenceAlias> aliases, IEnumerable<QuestLocationAlias> locationAliases, bool setsAliasFlags)
    {
        this.gameTarget = gameTarget;
        this.record = record;
        foreach (QuestReferenceAlias alias in aliases)
        {
            referenceAliasIds.Add(alias, Create(alias.Name, setsAliasFlags ? GetFlags(alias) : Alias.FLAGS.kNone));
        }
        foreach (QuestLocationAlias alias in locationAliases)
        {
            locationAliasIds.Add(alias, Create(alias.Name, Alias.FLAGS.kNone));
        }
    }

    private static Alias.FLAGS GetFlags(QuestReferenceAlias alias) =>
        (alias.IsQuestObject ? Alias.FLAGS.kQuestObject : Alias.FLAGS.kNone) | (alias.IsEssential ? Alias.FLAGS.kEssential : Alias.FLAGS.kNone) | (alias.IsProtected ? Alias.FLAGS.kProtected : Alias.FLAGS.kNone);

    internal uint GetId(QuestReferenceAlias alias) => referenceAliasIds[alias];

    internal uint GetId(QuestLocationAlias alias) => locationAliasIds[alias];

    internal uint GetId(ushort objective, int position)
    {
        if (!referenceTargetIds.TryGetValue((objective, position), out uint id))
        {
            id = Create($"Objective {objective} target {position}", Alias.FLAGS.kNone);
            referenceTargetIds.Add((objective, position), id);
        }
        return id;
    }

    internal void ForceAll(Func<QuestReferenceAlias, FormId<ObjectReference>?> getReference)
    {
        foreach ((QuestReferenceAlias alias, uint id) in referenceAliasIds)
        {
            if (getReference(alias)?.FormOrNull is { } reference)
            {
                Force(id, reference);
            }
        }
    }

    internal void Force(uint id, ObjectReference reference)
    {
        ReferenceAlias alias = aliasObjects[(int)id];
        if (alias.GetReference()?.Address != reference.Address)
        {
            removedInstanceIds.Remove(id);
            alias.ForceRefTo(reference);
        }
        else if (removedInstanceIds.Remove(id))
        {
            NativeSupplements.SF_AliasInstance_Add(reference.Address, record.Address, alias.Address);
        }
    }

    internal void SetPackages(uint id, ObjectReference reference, IReadOnlyList<Package> packages)
    {
        nint[] addresses = [.. packages.Select(package => package.Address)];
        NativeSupplements.SF_AliasInstance_SetPackages(reference.Address, record.Address, aliasObjects[(int)id].Address, addresses, addresses.Length);
    }

    internal void AddInstance(uint id, ObjectReference reference) => NativeSupplements.SF_AliasInstance_Add(reference.Address, record.Address, aliasObjects[(int)id].Address);

    internal void RemoveInstance(uint id, ObjectReference reference)
    {
        NativeSupplements.SF_AliasInstance_Remove(reference.Address, record.Address, aliasObjects[(int)id].Address);
        removedInstanceIds.Add(id);
    }

    private uint Create(string name, Alias.FLAGS flags)
    {
        uint id = (uint)aliasObjects.Count;
        Alias alias = CreateReferenceAliasObject(gameTarget, record, id, name);
        alias.FillType = Alias.FILL_TYPE.kForced;
        // Without kOptional a quest whose alias is empty does not start, and without kAllowReserved an alias does not fill with an actor another quest's alias reserves.
        alias.Flags = Alias.FLAGS.kOptional | Alias.FLAGS.kAllowReserved | flags;
        record.Aliases.Add(alias);
        aliasObjects.Add(ReferenceAlias.FromAddress(alias.Address));
        return id;
    }

    // The sizes are those CommonLib asserts for BGSRefAlias and BGSLocAlias.
    internal static Alias CreateReferenceAliasObject(GameTarget gameTarget, Quest owner, uint id, string name) => CreateAliasObject(gameTarget, owner, id, name, "BGSRefAlias", 0x48);

    internal static Alias CreateLocationAliasObject(GameTarget gameTarget, Quest owner, uint id, string name) => CreateAliasObject(gameTarget, owner, id, name, "BGSLocAlias", 0x60);

    private static Alias CreateAliasObject(GameTarget gameTarget, Quest owner, uint id, string name, string type, int size)
    {
        Alias alias = Alias.FromAddress(GameHeap.AllocateObject(gameTarget, size, type));
        alias.AliasName = name;
        alias.OwningQuest = owner;
        alias.AliasID = id;
        return alias;
    }
}

internal static partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial void SF_AliasInstance_SetPackages(nint reference, nint quest, nint alias, [In] nint[] packages, int count);

    [LibraryImport(library)]
    internal static partial void SF_AliasInstance_Add(nint reference, nint quest, nint alias);

    [LibraryImport(library)]
    internal static partial void SF_AliasInstance_Remove(nint reference, nint quest, nint alias);

    [LibraryImport(library)]
    internal static partial void SF_AliasKeywordForms_Add(nint keywordForms, nint alias, nint keywordForm);
}
