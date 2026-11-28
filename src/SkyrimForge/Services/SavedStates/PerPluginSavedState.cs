using SkyrimForge.Game;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace SkyrimForge;

/// <summary><paramref name="readStringsFromSave"/> returns the strings this plugin stored in a save, or null for a save with no co-save.</summary>
internal sealed class PerPluginSavedState(CoSaveStore store, string pluginTypeName, Func<string, IReadOnlyDictionary<string, string>?> readStringsFromSave)
    : SavedStateEntries(store, new CoSaveScope(pluginTypeName, null, [])), IPerPluginSavedState
{
    /// <inheritdoc/>
    public ISavedStateEntries GetFormEntries(FormId<Form> formId) => new SavedStateEntries(Store, new CoSaveScope(pluginTypeName, formId.Value, []));

    /// <inheritdoc/>
    public IReadOnlyCollection<FormId<Form>> GetFormEntriesKeys() => [.. Store.GetFormEntriesKeys(pluginTypeName).Select(formId => new FormId<Form>(formId))];

    /// <inheritdoc/>
    public void RemoveFormEntries(FormId<Form> formId) => Store.RemoveFormEntries(pluginTypeName, formId.Value);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> ReadStringsFromSave(string saveFileName)
    {
        ArgumentNullException.ThrowIfNull(saveFileName);
        return readStringsFromSave(saveFileName) ?? ReadOnlyDictionary<string, string>.Empty;
    }
}
