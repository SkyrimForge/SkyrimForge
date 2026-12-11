namespace SkyrimForge.PapyrusScripts;

/// <summary>The class a plugin's script renders as, and the view of the game class the script extends, directly or through other scripts.</summary>
/// <remarks>
/// A value of the script's class is passed to and from Papyrus as the object to which its instance is bound,
/// so C# passes an instance's Receiver and converts a returned object with GetIfBound or GetBound.
/// Reading an array that has a None entry throws, whether a property stores it or a function returns it.
/// </remarks>
internal sealed record ScriptType(string ClassName, string View)
{
    internal string GetParameterType(bool array) => array ? $"IReadOnlyCollection<{ClassName}>" : ClassName;

    internal string GetResultType(bool array) => array ? ClassName + "[]" : ClassName + "?";

    /// <summary>The type a dispatch reads the result as, before it is converted.</summary>
    internal string GetDispatchType(bool array) => array ? View + "[]" : View + "?";

    /// <summary>The receivers of the instances in <paramref name="name"/>. An array's is a sequence.</summary>
    internal static string GetReceivers(string name, bool array, bool nullable) => $"{name}{(nullable ? "?" : "")}.{(array ? "Select(script => script.Receiver)" : "Receiver")}";

    /// <summary>The receivers of the instances in a setter's value, which the dispatcher takes as a collection.</summary>
    internal static string GetSetterReceivers(bool array) => GetReceivers("value", array, true) + (array ? ".ToArray()" : "");

    /// <summary>Converts the task <paramref name="call"/> returns, whose result is <see cref="GetDispatchType"/>, into one whose result is <see cref="GetResultType"/>.</summary>
    internal string ConvertResult(string call, bool array) => array
        ? $"PapyrusScriptResults.GetBoundAsync({call}!, receiver => {ClassName}.GetBound(receiver))"
        : $"PapyrusScriptResults.GetIfBoundAsync({call}, receiver => {ClassName}.GetIfBound(receiver))";
}
