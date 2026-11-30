namespace SkyrimForge.Papyrus;

/// <summary>Prevents the game from creating instances of named Papyrus scripts, so a plugin can replace them.</summary>
/// <remarks>
/// The game creates no instance of a blocked script for a record, a save, a plugin's bind, or the console's AttachPapyrusScript.
/// Loading a save discards its instances of the script, with their property values and suspended functions.
/// A block applies to every plugin until the game exits.
/// </remarks>
public interface IPapyrusScriptBlocker
{
    /// <summary>Blocks the script named <paramref name="scriptName"/>, in any letter case.</summary>
    /// <remarks>Call during <see cref="IPlugin.Start"/>. Scripts that extend it are not blocked.</remarks>
    /// <exception cref="System.ArgumentNullException"><paramref name="scriptName"/> is <c>null</c>.</exception>
    /// <exception cref="System.ArgumentException"><paramref name="scriptName"/> is empty.</exception>
    /// <exception cref="System.InvalidOperationException">The Papyrus virtual machine exists, or the hooks that block scripts could not be installed.</exception>
    void Block(string scriptName);
}
