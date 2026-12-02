using SkyrimForge.Hooks;
using System;
using System.Runtime.InteropServices;

namespace SkyrimForge;

internal static partial class NativeRuntime
{
    internal const string Library = "SkyrimForge.Runtime.dll";

    internal static Version GameVersion { get; } = ReadGameVersion();

    internal static nint GetAddress(GameFunction function) =>
        SF_Hook_FunctionAddress(function.SpecialEdition, function.GetAnniversaryEdition(GameVersion), function.VR, function.VROffset);

    private static unsafe Version ReadGameVersion()
    {
        ushort* parts = stackalloc ushort[4];
        SF_Module_Version(parts);
        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }

    [LibraryImport(Library)]
    private static unsafe partial void SF_Module_Version(ushort* parts);

    [LibraryImport(Library)]
    internal static partial nint SF_Hook_FunctionAddress(ulong se, ulong ae, ulong vr, ulong vrOffset);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint SF_Hook_VTable(string name, uint table);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Hook_FindVTable(string typeName, string baseTypeName, out uint table);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Hook_FindVirtualFunction(string typeName, string functionName, out uint table, out uint index);

    [LibraryImport(Library)]
    internal static partial void SF_Callbacks_SetRelease(nint release);

    [LibraryImport(Library)]
    internal static partial nint SF_Callbacks_Create(int token);

    [LibraryImport(Library)]
    internal static partial void SF_Callbacks_Release(nint callback);
}
