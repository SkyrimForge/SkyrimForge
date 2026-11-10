namespace SkyrimForge.Hooks;

internal static class VirtualTables
{
    internal static string CreateNoAddressMessage(string typeName, int table) =>
        $"No virtual method table address is known for VTABLE_{typeName}[{table}]. CommonLib declares no such table, or the running game version has no address for it.";
}
