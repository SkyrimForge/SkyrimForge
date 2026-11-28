namespace SkyrimForge;

internal readonly record struct CoSaveScope(string PluginTypeName, uint? FormId, string[] Path);
