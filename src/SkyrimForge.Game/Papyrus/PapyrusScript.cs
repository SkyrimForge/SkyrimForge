using SkyrimForge.Game;

namespace SkyrimForge.Papyrus;

/// <summary>A Papyrus object with its Papyrus functions callable on it, which the object's <c>Papyrus</c> property returns.</summary>
/// <remarks>
/// A function both a script and a script it extends declare is instead a static of each script's class taking the receiver first, such as <c>FormScript.GetWeight(form)</c>.
/// </remarks>
public sealed class PapyrusScript<T> where T : IPapyrusObject
{
    internal PapyrusScript(T receiver) => Receiver = receiver;

    /// <summary>The object the functions are called on.</summary>
    public T Receiver { get; }
}
