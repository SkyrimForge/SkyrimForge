using System;
using System.Collections.Generic;

namespace SkyrimForge.PapyrusScripts;

internal sealed class PapyrusTypes(IReadOnlyDictionary<string, string> views, IReadOnlyDictionary<string, string> interfacesByView,
    IReadOnlyDictionary<string, ScriptType>? scriptTypes = null)
{
    private static readonly Dictionary<string, string> scalars = new(StringComparer.OrdinalIgnoreCase)
    {
        { "int", "int" },
        { "float", "float" },
        { "bool", "bool" },
        { "string", "string" }
    };

    internal static bool IsScalar(string papyrusType) => scalars.ContainsKey(papyrusType);

    internal static bool IsArray(string? papyrusType)
    {
        return papyrusType != null && papyrusType.EndsWith("[]", StringComparison.Ordinal);
    }

    internal static string GetElementTypeName(string arrayType) => arrayType.Substring(0, arrayType.Length - 2);

    /// <summary>A string entry is nullable to match the bound overload.</summary>
    internal static string GetElementType(string mappedType) => mappedType == "string" ? "string?" : mappedType;

    internal string? GetValueType(string papyrusType)
    {
        bool array = IsArray(papyrusType);
        string element = array ? GetElementTypeName(papyrusType) : papyrusType;
        string? mappedType = scalars.TryGetValue(element, out string? scalar) ? scalar : views.TryGetValue(element, out string? view) ? view : null;
        return mappedType == null ? null : array ? mappedType + "[]" : mappedType;
    }

    /// <summary>
    /// Returns the class of a plugin's script for that script's type or an array of it, or null for any other type.
    /// A game class whose source the plugin includes is a view, not a script's class.
    /// </summary>
    internal ScriptType? GetScriptType(string papyrusType)
    {
        string element = IsArray(papyrusType) ? GetElementTypeName(papyrusType) : papyrusType;
        return !views.ContainsKey(element) && scriptTypes != null && scriptTypes.TryGetValue(element, out ScriptType? scriptType) ? scriptType : null;
    }

    internal string? GetInterfaceType(string papyrusType)
    {
        return views.TryGetValue(papyrusType, out string? view) && interfacesByView.TryGetValue(view, out string? interfaceType) ? interfaceType : null;
    }

    internal string? GetReceiverType(string papyrusClass)
    {
        return GetInterfaceType(papyrusClass) ?? (views.TryGetValue(papyrusClass, out string? view) ? view : null);
    }

    internal bool IsObject(string papyrusType)
    {
        return !IsArray(papyrusType) && GetValueType(papyrusType) != null && !IsScalar(papyrusType);
    }

    internal bool CanBeNone(string papyrusType)
    {
        return (GetValueType(papyrusType) != null && (IsArray(papyrusType) || !IsScalar(papyrusType))) || GetScriptType(papyrusType) != null;
    }

    /// <summary>
    /// An object is nullable, since Papyrus can return None for one. A scalar has no None, and an array that is None reads as empty.
    /// An object array's entries are nullable if <paramref name="entriesCanBeNone"/> is true, since a view is a struct, which cannot be null.
    /// </summary>
    internal string GetDispatchResultType(string papyrusType, bool entriesCanBeNone = false)
    {
        string mappedType = GetValueType(papyrusType)!;
        if (!IsArray(papyrusType))
        {
            return IsScalar(papyrusType) ? mappedType : mappedType + "?";
        }
        string element = GetElementTypeName(papyrusType);
        return entriesCanBeNone && !IsScalar(element) ? GetValueType(element) + "?[]" : mappedType;
    }

    /// <summary>An unwritten string variable is empty, and PapyrusValue.Array returns no entries for None, so neither read returns null.</summary>
    internal string GetNullForgivingOperator(string? papyrusType) =>
        papyrusType != null && (IsArray(papyrusType) || GetValueType(papyrusType) == "string") ? "!" : "";
}
