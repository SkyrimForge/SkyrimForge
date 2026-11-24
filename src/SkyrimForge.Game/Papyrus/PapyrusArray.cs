using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Generic;

namespace SkyrimForge.Papyrus;

/// <summary>The entries of a Papyrus array, each read as a <see cref="PapyrusValue"/>.</summary>
/// <remarks>Valid only as long as the <see cref="PapyrusValue"/> that produced it.</remarks>
public readonly ref struct PapyrusArray
{
    private readonly IReadOnlyList<Variable> entries;
    private readonly int objectTypeId;

    internal PapyrusArray(IReadOnlyList<Variable> entries, int objectTypeId)
    {
        this.entries = entries;
        this.objectTypeId = objectTypeId;
    }

    /// <summary>The number of entries. Zero for a None array.</summary>
    public int Count => Entries.Count;

    private IReadOnlyList<Variable> Entries => entries ?? [];

    /// <summary>The entry at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or not less than <see cref="Count"/>.</exception>
    public PapyrusValue this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return new(Entries[index], objectTypeId);
        }
    }
}
