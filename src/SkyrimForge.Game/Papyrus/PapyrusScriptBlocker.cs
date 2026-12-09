using SkyrimForge.Hooks;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace SkyrimForge.Papyrus;

// The virtual machine runs OnInit on an instance it created even if it is never bound,
// so the replacements of its three creation functions return false for a blocked script without calling the originals.
// The game creates instances for records, plugin binds, and save loads only through these three, and calls them only through the table.
internal sealed unsafe class PapyrusScriptBlocker(GameTarget gameTarget, IFrameworkFunctionHooks functionHooks) : IPapyrusScriptBlocker
{
    private const string virtualMachineType = "BSScript__Internal__VirtualMachine";

    // Written only during IPlugin.Start, before the virtual machine exists, so the replacements read them on any thread without a lock.
    private static readonly HashSet<string> blockedNames = [with(StringComparer.OrdinalIgnoreCase)];
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> blockedNameLookup = blockedNames.GetAlternateLookup<ReadOnlySpan<char>>();
    private static int longestNameLength;
    private static bool installAttempted;
    private static string? installFailure;

    private static delegate* unmanaged[Thiscall]<nint, nint, nint, nint, byte> originalCreateObject1;
    private static delegate* unmanaged[Thiscall]<nint, nint, nint, byte> originalCreateObject2;
    private static delegate* unmanaged[Thiscall]<nint, nint, uint, nint, byte> originalCreateObjectWithProperties;

    public void Block(string scriptName)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptName);
        if (gameTarget.HasPapyrusVirtualMachine)
        {
            throw new InvalidOperationException($"{scriptName} was not blocked, because the game has built the Papyrus virtual machine, which may already have created an instance of it. Block scripts during IPlugin.Start.");
        }
        // Installed once, since a second attempt after a partial failure would chain a replacement to itself.
        if (!installAttempted)
        {
            installAttempted = true;
            try
            {
                Install();
            }
            catch (InvalidOperationException ex)
            {
                installFailure = ex.Message;
            }
        }
        if (installFailure != null)
        {
            throw new InvalidOperationException($"{scriptName} was not blocked, because the hooks that block scripts could not be installed: {installFailure}");
        }
        blockedNames.Add(scriptName);
        longestNameLength = Math.Max(longestNameLength, scriptName.Length);
    }

    private void Install()
    {
        delegate* unmanaged[Thiscall]<nint, nint, nint, nint, byte> createObject1 = &OnCreateObject1;
        originalCreateObject1 = (delegate* unmanaged[Thiscall]<nint, nint, nint, nint, byte>)functionHooks.ReplaceVirtualFunction(virtualMachineType, "CreateObject1", (nint)createObject1);
        delegate* unmanaged[Thiscall]<nint, nint, nint, byte> createObject2 = &OnCreateObject2;
        originalCreateObject2 = (delegate* unmanaged[Thiscall]<nint, nint, nint, byte>)functionHooks.ReplaceVirtualFunction(virtualMachineType, "CreateObject2", (nint)createObject2);
        delegate* unmanaged[Thiscall]<nint, nint, uint, nint, byte> createObjectWithProperties = &OnCreateObjectWithProperties;
        originalCreateObjectWithProperties = (delegate* unmanaged[Thiscall]<nint, nint, uint, nint, byte>)functionHooks.ReplaceVirtualFunction(virtualMachineType,
            "CreateObjectWithProperties", (nint)createObjectWithProperties);
    }

    // className is the address of a BSFixedString, whose only member is the address of its text.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvThiscall)])]
    private static byte OnCreateObject1(nint virtualMachine, nint className, nint property, nint objectPointer) =>
        IsBlocked(*(byte**)className) ? (byte)0 : originalCreateObject1(virtualMachine, className, property, objectPointer);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvThiscall)])]
    private static byte OnCreateObject2(nint virtualMachine, nint className, nint objectPointer) =>
        IsBlocked(*(byte**)className) ? (byte)0 : originalCreateObject2(virtualMachine, className, objectPointer);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvThiscall)])]
    private static byte OnCreateObjectWithProperties(nint bindInterface, nint className, uint propertyCount, nint objectPointer) =>
        IsBlocked(*(byte**)className) ? (byte)0 : originalCreateObjectWithProperties(bindInterface, className, propertyCount, objectPointer);

    // Compares without allocating, since a save's load creates every restored instance through these functions.
    private static bool IsBlocked(byte* scriptName)
    {
        ReadOnlySpan<byte> name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(scriptName);
        // Rejecting longer names bounds the stackalloc below.
        if (name.Length > longestNameLength)
        {
            return false;
        }
        Span<char> characters = stackalloc char[name.Length];
        Encoding.Latin1.GetChars(name, characters);
        return blockedNameLookup.Contains(characters);
    }
}
