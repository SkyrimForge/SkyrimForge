using System;
using System.Collections.ObjectModel;

namespace SkyrimForge.Dialogue;

// The choices of a topic or a line, which become read-only once a dialogue branch is created from them.
internal sealed class ChoiceCollection : Collection<DialogueTopic>
{
    internal bool IsReadOnly { get; set; }

    protected override void InsertItem(int index, DialogueTopic item)
    {
        ThrowIfReadOnly();
        base.InsertItem(index, item);
    }

    protected override void SetItem(int index, DialogueTopic item)
    {
        ThrowIfReadOnly();
        base.SetItem(index, item);
    }

    protected override void RemoveItem(int index)
    {
        ThrowIfReadOnly();
        base.RemoveItem(index);
    }

    protected override void ClearItems()
    {
        ThrowIfReadOnly();
        base.ClearItems();
    }

    private void ThrowIfReadOnly()
    {
        if (IsReadOnly)
        {
            throw new InvalidOperationException("Choices cannot change once a dialogue branch that reaches them is created.");
        }
    }
}
