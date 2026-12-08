using System.Collections.Generic;

namespace SkyrimForge.PapyrusScripts;

internal sealed record PapyrusFunction(string Name, string? ReturnType, bool IsGlobal, bool IsNative, IReadOnlyList<PapyrusParameter> Parameters, IReadOnlyList<string> Comment, int Line)
{
    public IReadOnlyList<string> Body { get; init; } = [];

    /// <summary>The declaration is an event, which Papyrus code can also call as a function.</summary>
    public bool IsEvent { get; init; }
}
