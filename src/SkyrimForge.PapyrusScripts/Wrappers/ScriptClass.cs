using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.PapyrusScripts;

/// <summary>The class a plugin's script renders as, which derives from the class of the script it extends if the plugin declares that script.</summary>
internal sealed class ScriptClass(string? baseClassName, IReadOnlyList<string> inheritedNames)
{
    private readonly List<string> declaredNames = [];

    internal string? BaseClassName { get; } = baseClassName;

    internal IReadOnlyList<string> MemberNames => [.. inheritedNames, .. declaredNames];

    /// <summary>Records a declared member and returns "new " if an inherited member has its name, or an empty string.</summary>
    /// <remarks>
    /// Names are compared without parameters, since Papyrus requires an overriding function to declare the parameters of the function it overrides.
    /// A function that shares only its name with an inherited method is marked new without hiding it, which C# reports as warning CS0109.
    /// </remarks>
    internal string Declare(string name)
    {
        declaredNames.Add(name);
        return inheritedNames.Contains(name) ? "new " : "";
    }
}
