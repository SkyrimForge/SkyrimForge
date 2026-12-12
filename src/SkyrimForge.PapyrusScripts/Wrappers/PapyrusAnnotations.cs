using System.Collections.Generic;

namespace SkyrimForge.PapyrusScripts;

/// <summary>The generator of the game's own scripts overrides these members. A Render member returns text ending in a newline, or an empty string.</summary>
internal class PapyrusAnnotations
{
    internal virtual string RenderFunctionObsolete(PapyrusScript script, PapyrusFunction function, PapyrusTypes types, string? receiver, bool onClass,
        IReadOnlyDictionary<int, string> typeParametersByIndex, string constraints, string indent) => "";

    internal virtual string RenderPropertyObsolete(string scriptName, PapyrusProperty property, PapyrusTypes types, string? receiver) => "";

    internal virtual string RenderNote(string scriptName, PapyrusFunction function, string indent) => "";

    /// <summary>
    /// Whether an array of objects the native function returns can have None entries, so its entries are declared nullable.
    /// True here, since SkyrimForge cannot check what a native returns. The generator of the game's own scripts returns true only for its list of such functions.
    /// </summary>
    internal virtual bool ReturnsNoneEntries(string scriptName, PapyrusFunction function) => true;

    /// <summary>Whether a parameter the script does not default to None is declared nullable, so that null passes None.</summary>
    internal virtual bool AcceptsNone(string scriptName, PapyrusFunction function, PapyrusParameter parameter) => false;
}
