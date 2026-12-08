using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Papyrus;

// A dispatch's callback frees the list passed to it. Other code calls Free.
internal sealed class VirtualMachineArgumentList
{
    private int count;

    private VirtualMachineArgumentList(IFunctionArguments nativeArguments) => NativeArguments = nativeArguments;

    internal static VirtualMachineArgumentList Allocate() => new(IFunctionArguments.FromAddress(NativePapyrus.SF_Papyrus_BeginArguments()));

    internal IFunctionArguments NativeArguments { get; }

    internal bool ContainsObjects { get; private set; }

    internal void Free() => NativePapyrus.SF_Papyrus_DeleteArguments(NativeArguments.Address);

    // The returned address stays valid as further arguments are appended.
    internal Variable Append()
    {
        count++;
        return Variable.FromAddress(NativePapyrus.SF_Papyrus_AppendArgument(NativeArguments.Address));
    }

    internal void AppendObject(nint papyrusObject, int typeId)
    {
        count++;
        if (papyrusObject != 0)
        {
            ContainsObjects = true;
        }
        NativePapyrus.SF_Papyrus_AppendObject(NativeArguments.Address, papyrusObject, typeId);
    }

    internal void AppendObjectArray(nint[] objects, int[] typeIds)
    {
        NativePapyrus.SF_Papyrus_AppendObjectArray(NativeArguments.Address, objects, typeIds, objects.Length);
        count++;
        ContainsObjects = true;
    }

    internal void AppendArray<T>(IReadOnlyCollection<T> values, TypeInfo.RawType arrayRawType, Action<Variable, T> setEntry)
    {
        Array_ array = Array_.OrNull(NativePapyrus.SF_Papyrus_SetVariableArray(Append().Address, arrayRawType, 0, (uint)values.Count)) ??
            throw new InvalidOperationException($"No {arrayRawType} of {values.Count} entries was allocated. Either no Papyrus virtual machine exists, or it did not allocate the array.");
        foreach ((Variable entry, T value) in array.GetEntries().Zip(values))
        {
            setEntry(entry, value);
        }
    }

    internal int Bind(string className, string functionName)
    {
        // An object bound to any class other than the one its parameter declares makes the Papyrus VM skip the function and return None to the callback.
        int status = NativePapyrus.SF_Papyrus_BindArgumentsFor(NativeArguments.Address, className, functionName, out int declaredCount, out int returnObjectType);
        if (status == 0)
        {
            if (returnObjectType >= 0) { return returnObjectType; }

            throw new InvalidOperationException($"Reading the declared return type of {className}.{functionName} faulted.");
        }

        throw new InvalidOperationException(status switch
        {
            1 => "The Papyrus virtual machine is not available.",
            2 => $"The Papyrus virtual machine has no script class {className}, or the class did not link.",
            3 => $"Neither {className} nor any class it inherits from has a function {functionName}.",
            4 => $"{className}.{functionName} declares {declaredCount} parameter(s), but {count} argument(s) were passed.",
            5 => $"{className}.{functionName} declares an object parameter with no class.",
            6 => $"{className}.{functionName} received a form, a quest alias, or an active magic effect for a parameter that is not an object.",
            7 => $"{className}.{functionName} received a scalar for a parameter that is an object.",
            8 => $"Reading a declared parameter type of {className}.{functionName} faulted.",
            9 => $"{className}.{functionName} received an array of objects for a parameter that is not an array of objects.",
            10 => $"The Papyrus virtual machine did not allocate the array {className}.{functionName} declares, or allocated one of another length.",
            11 => $"{className}.{functionName} received an object of a class its parameter does not accept, such as a quest alias where a form is declared.",
            12 => $"{className}.{functionName} received an object to which no instance of the script class its parameter declares is bound.",
            _ => $"Binding the arguments for {className}.{functionName} returned the unrecognized status {status}."
        });
    }
}

internal static partial class NativePapyrus
{
    // BSScript::IFunctionArguments is an abstract C++ class, which managed code can pass but not construct.
    [LibraryImport(library)]
    internal static partial nint SF_Papyrus_BeginArguments();

    [LibraryImport(library)]
    internal static partial void SF_Papyrus_DeleteArguments(nint args);

    [LibraryImport(library)]
    internal static partial nint SF_Papyrus_AppendArgument(nint args);

    [LibraryImport(library)]
    internal static partial void SF_Papyrus_AppendObject(nint args, nint papyrusObject, int typeId);

    [LibraryImport(library)]
    internal static partial void SF_Papyrus_AppendObjectArray(nint args, [In] nint[] objects, [In] int[] typeIds, int count);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_BindArgumentsFor(nint args, string className, string functionName, out int declaredCount, out int returnObjectType);

    [LibraryImport(library)]
    internal static partial void SF_Papyrus_SetVariableObject(nint variable, nint papyrusObject, int typeId);

    // The raw type is the array's. The object type is read only for an array of objects.
    [LibraryImport(library)]
    internal static partial nint SF_Papyrus_SetVariableArray(nint variable, TypeInfo.RawType rawType, int objectTypeId, uint size);
}
