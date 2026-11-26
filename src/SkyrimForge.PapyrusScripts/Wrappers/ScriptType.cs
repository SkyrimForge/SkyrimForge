namespace SkyrimForge.PapyrusScripts;

/// <summary>The class a plugin's script renders as, and the view of the game class the script extends, directly or through other scripts.</summary>
internal sealed record ScriptType(string ClassName, string View);
