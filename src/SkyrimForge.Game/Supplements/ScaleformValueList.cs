using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.Game;

/// <summary>Scaleform values freed together, such as the elements <see cref="GFxValueExtensions.GetElements"/> copies out of an array.</summary>
/// <remarks>
/// Dispose it on the game's thread or inside an <see cref="ITaskQueue"/> task. Reading an element after the list is disposed throws <see cref="ObjectDisposedException"/>.
/// </remarks>
public sealed class ScaleformValueList : IReadOnlyList<GFxValue>, IDisposable
{
    private readonly ScaleformValue[] values;

    internal ScaleformValueList(ScaleformValue[] values) => this.values = values;

    /// <inheritdoc/>
    public GFxValue this[int index] => values[index].Value;

    /// <inheritdoc/>
    public int Count => values.Length;

    /// <inheritdoc/>
    public IEnumerator<GFxValue> GetEnumerator() => values.Select(value => value.Value).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Frees every value in the list.</summary>
    public void Dispose()
    {
        foreach (ScaleformValue value in values)
        {
            value.Dispose();
        }
    }
}
