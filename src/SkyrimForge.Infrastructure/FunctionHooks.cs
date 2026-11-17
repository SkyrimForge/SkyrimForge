using SkyrimForge.Hooks;
using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Infrastructure;

internal sealed class FunctionHooks(string owner) : IFrameworkFunctionHooks
{
    internal static string? ConflictOwner => Marshal.PtrToStringUTF8(NativeGlobals.SF_Hook_ConflictOwner()) is { Length: > 0 } name ? name : null;

    /// <inheritdoc/>
    public nint ReplaceVirtualTableEntry(string typeName, int index, nint replacement) => ReplaceVirtualTableEntry(typeName, 0, index, replacement);

    /// <inheritdoc/>
    public nint ReplaceVirtualTableEntry(string typeName, int table, int index, nint replacement)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        ArgumentOutOfRangeException.ThrowIfNegative(table);
        ArgumentOutOfRangeException.ThrowIfZero(replacement);
        // The native side reads the entry before validating it, and an unmapped address faults.
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 0x1000);
        string tableName = $"VTABLE_{typeName}[{table}]";
        nint vtable = NativeRuntime.SF_Hook_VTable(typeName, (uint)table);
        if (vtable == 0)
        {
            throw new InvalidOperationException(VirtualTables.CreateNoAddressMessage(typeName, table));
        }
        nint displacedAddress = NativeGlobals.SF_Hook_WriteVirtual(vtable, (uint)index, replacement, owner);
        if (displacedAddress == 0)
        {
            throw new InvalidOperationException(NativeGlobals.SF_Hook_Fault() == PatchFault.Overlap
                ? $"Entry 0x{index:X} of {tableName} overlaps memory {ConflictOwner} already changed. Nothing was written."
                : $"Entry 0x{index:X} of {tableName} does not address code in a loaded module, and no earlier hook replaced it. The index may be past the table's end. Nothing was written.");
        }
        return displacedAddress;
    }

    /// <inheritdoc/>
    public nint ReplaceVirtualTableEntry(string typeName, string baseTypeName, int index, nint replacement)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        ArgumentNullException.ThrowIfNull(baseTypeName);
        int status = NativeRuntime.SF_Hook_FindVTable(typeName, baseTypeName, out uint table);
        return status switch
        {
            0 => ReplaceVirtualTableEntry(typeName, (int)table, index, replacement),
            1 => throw new InvalidOperationException(VirtualTables.CreateNoAddressMessage(typeName, 0)),
            2 => throw new InvalidOperationException(VirtualTables.CreateNoAddressMessage(baseTypeName, 0)),
            3 => throw new InvalidOperationException($"{baseTypeName} is not a base class of {typeName} in the running game version."),
            4 => throw new InvalidOperationException($"{baseTypeName} occurs more than once among the base classes of {typeName}, so the name selects no single table."),
            5 => throw new InvalidOperationException($"{baseTypeName} is a virtual base class of {typeName}, whose table this lookup does not find."),
            _ => throw new InvalidOperationException($"None of the tables CommonLib declares for {typeName} begins its {baseTypeName} subobject in the running game version.")
        };
    }

    /// <inheritdoc/>
    public nint ReplaceVirtualFunction(string typeName, string functionName, nint replacement)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        ArgumentNullException.ThrowIfNull(functionName);
        ArgumentOutOfRangeException.ThrowIfZero(replacement);
        int status = NativeRuntime.SF_Hook_FindVirtualFunction(typeName, functionName, out uint table, out uint index);
        return status switch
        {
            0 => ReplaceVirtualTableEntry(typeName, (int)table, (int)index, replacement),
            1 => throw new InvalidOperationException(VirtualTables.CreateNoAddressMessage(typeName, 0)),
            2 => throw new InvalidOperationException(
                $"Neither {typeName} nor any of its base classes with a virtual method table on the running game version introduces a public virtual function called {functionName}."),
            3 => throw new InvalidOperationException($"A class that introduces {functionName} for {typeName} declares more than one function of that name, so the name selects no single function."),
            4 => throw new InvalidOperationException($"Two of the classes among {typeName} and its base classes that declare {functionName} give it different tables or entries."),
            5 => throw new InvalidOperationException($"A class that introduces {functionName} occurs more than once among the base classes of {typeName}, is a virtual base, or begins none of its tables."),
            6 => throw new InvalidOperationException($"CommonLib's call of {functionName} reads no entry of the first table of the class that declares it on the running game version."),
            _ => throw new InvalidOperationException($"The entry CommonLib's call of {functionName} reads lies past the end of the table of {typeName} on the running game version.")
        };
    }

    /// <inheritdoc/>
    public nint FindCallSite(GameFunction caller, GameFunction callee, int occurrence = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(occurrence);
        nint callSite = NativeGlobals.SF_Hook_FindCall(GetAddress(caller), GetAddress(callee), (uint)occurrence);
        if (callSite == 0)
        {
            string calls = occurrence == 0 ? "no call" : $"fewer than {occurrence + 1} calls";
            throw new InvalidOperationException($"{caller} contains {calls} to {callee}, or no entry of the executable's exception directory begins at the caller's address. "
                + "A call whose target another SKSE plugin replaced is not matched, and FindCallSite with the call's offset finds it.");
        }
        return callSite;
    }

    /// <inheritdoc/>
    public nint FindCallSite(GameFunction caller, GameOffset offset)
    {
        nint callSite = NativeGlobals.SF_Hook_CallAt(GetAddress(caller), offset.SpecialEdition, offset.AnniversaryEdition, offset.VR);
        if (callSite == 0)
        {
            throw new InvalidOperationException($"The offset into {caller} does not address a call to game code or to an absolute jump stub on this runtime.");
        }
        return callSite;
    }

    /// <inheritdoc/>
    public nint ReplaceCallTarget(nint callSite, nint replacement)
    {
        ArgumentOutOfRangeException.ThrowIfZero(callSite);
        ArgumentOutOfRangeException.ThrowIfZero(replacement);
        return ThrowIfNotReplaced(NativeGlobals.SF_Hook_WriteCall(callSite, replacement, owner), callSite, "call",
            "does not contain a call to code in the same section or to an absolute jump stub");
    }

    /// <inheritdoc/>
    public nint ReplaceJumpTarget(nint jumpSite, nint replacement)
    {
        ArgumentOutOfRangeException.ThrowIfZero(jumpSite);
        ArgumentOutOfRangeException.ThrowIfZero(replacement);
        return ThrowIfNotReplaced(NativeGlobals.SF_Hook_WriteJump(jumpSite, replacement, owner), jumpSite, "jump",
            "does not contain a jump to code in the same section or to an absolute jump stub, or contains a jump whose target lies past the first byte of a function");
    }

    /// <inheritdoc/>
    public nint DetourFunction(GameFunction function, nint replacement)
    {
        ArgumentOutOfRangeException.ThrowIfZero(replacement);
        nint entry = GetAddress(function);
        nint trampoline = NativeGlobals.SF_Hook_WriteEntry(entry, replacement, owner);
        if (trampoline == 0)
        {
            string reason = NativeGlobals.SF_Hook_Fault() switch
            {
                PatchFault.Overlap => $"Its opening instructions overlap code {ConflictOwner} already changed, other than a jump written at its entry.",
                PatchFault.ContainsTarget => $"Its opening instructions contain, past their first byte, the target of a jump or call {ConflictOwner} applied.",
                PatchFault.NoImage or PatchFault.ExcludedImage or PatchFault.NotExecutable => "Its opening instructions do not lie in the executable code of a module SkyrimForge patches.",
                PatchFault.NoNearMemory => "No memory within a 32-bit displacement of it could be allocated for the trampoline.",
                PatchFault.NotRelocatable => $"Its opening instructions cannot be moved to a trampoline. Its first 16 bytes are {DescribeCode(entry, 16)}.",
                PatchFault.MovedCallNotLast => "Its opening instructions contain a call followed by another instruction the jump overwrites.",
                PatchFault.BranchWithinMoved => "Its opening instructions contain a branch to one of the instructions the jump overwrites.",
                PatchFault.BranchIntoPatch => "A direct branch elsewhere in the function lands inside the instructions the jump overwrites, past their first byte.",
                _ => "The jump could not be written to its entry."
            };
            throw new InvalidOperationException($"The function at 0x{entry:X} was not detoured. {reason}");
        }
        return trampoline;
    }

    private static nint ThrowIfNotReplaced(nint displacedAddress, nint site, string branch, string notBranchReason)
    {
        if (displacedAddress != 0)
        {
            return displacedAddress;
        }
        string reason = NativeGlobals.SF_Hook_Fault() switch
        {
            PatchFault.Overlap => $"overlaps code {ConflictOwner} already changed, other than a {branch} written at the same address",
            PatchFault.NoImage or PatchFault.ExcludedImage or PatchFault.NotExecutable => "does not lie in the executable code of a module SkyrimForge patches",
            PatchFault.NoNearMemory => $"lies farther than a 32-bit displacement from any memory that could be allocated for the stub the {branch} reaches",
            _ => notBranchReason
        };
        throw new InvalidOperationException($"The address 0x{site:X} {reason}. Nothing was written.");
    }

    private static nint GetAddress(GameFunction function) => NativeRuntime.GetAddress(function) is var address and not 0
        ? address
        : throw new InvalidOperationException($"The address library does not contain the identifier of {function} on this runtime.");

    // Reads without a check: the native side confirmed the bytes lie in a module's code, all of them for CodePatcher and the first 5 of the 16 for a detour.
    internal static unsafe string DescribeCode(nint address, int length) =>
        string.Join(" ", new ReadOnlySpan<byte>((void*)address, length).ToArray().Select(value => value.ToString("X2")));
}
