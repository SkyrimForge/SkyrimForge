using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Papyrus;

internal static class PapyrusPropertyAccessor
{
    public static TValue? Get<TValue>(IPapyrusReceiver receiver, string className, string propertyName)
    {
        Variable variable = GetPropertyVariable(receiver, className, propertyName, "read", out _);
        return new PapyrusValue(variable, GetReadTypeId(className, propertyName)).As<TValue>();
    }

    // A form is read against Form, so a property declaring a narrower class returns the form typed as its base.
    // An alias or an active magic effect is read against the declared class, because neither is a form.
    // Status 5 marks a script class, and declaredClass is then the nearest game class it extends.
    internal static int GetReadTypeId(string className, string propertyName)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyType(className, propertyName, out _, out int declaredClass);
        return status is 0 or 5 && !PapyrusObjectType.IsForm(declaredClass) ? declaredClass : 0;
    }

    /// <summary>Runs <paramref name="setPropertyValue"/> on the property's variable, which must be declared as <paramref name="writtenType"/>.</summary>
    public static void Set(IPapyrusReceiver receiver, string className, string propertyName, TypeInfo.RawType writtenType, Action<Variable> setPropertyValue)
    {
        Variable variable = GetPropertyVariable(receiver, className, propertyName, "write", out TypeInfo.RawType declaredType);
        if (declaredType != writtenType)
        {
            throw new InvalidOperationException($"{className}.{propertyName} is declared as {Name(declaredType)}, so {Name(writtenType)} cannot be written to it. Nothing was written.");
        }
        setPropertyValue(variable);
    }

    public static void SetObject(IPapyrusReceiver receiver, string className, string propertyName, IPapyrusObject? value)
    {
        WriteObjects<IPapyrusObject>(className, propertyName, GetPropertyVariable(receiver, className, propertyName, "write", out _), [value], false);
    }

    public static void SetArray<T>(IPapyrusReceiver receiver, string className, string propertyName, IReadOnlyCollection<T>? values, TypeInfo.RawType arrayType, Action<Variable, T> setEntry)
    {
        if (values == null)
        {
            ClearArray(receiver, className, propertyName);
            return;
        }
        WriteArray(className, propertyName, GetPropertyVariable(receiver, className, propertyName, "write", out _), values, arrayType, setEntry);
    }

    public static void SetObjectArray<TObject>(IPapyrusReceiver receiver, string className, string propertyName, IReadOnlyCollection<TObject?>? objects) where TObject : IPapyrusObject
    {
        if (objects == null)
        {
            ClearArray(receiver, className, propertyName);
            return;
        }
        WriteObjects(className, propertyName, GetPropertyVariable(receiver, className, propertyName, "write", out _), objects, true);
    }

    public static void ClearArray(IPapyrusReceiver receiver, string className, string propertyName)
    {
        (nint receiverAddress, int receiverTypeId, nint scriptObject) = GetNativeReceiver(receiver);
        int status = NativePapyrus.SF_Papyrus_ClearPropertyArray(receiverAddress, receiverTypeId, scriptObject, className, propertyName);
        if (status != 0)
        {
            throw new InvalidOperationException(status switch
            {
                1 => $"There is no Papyrus virtual machine, so {className}.{propertyName} was not cleared.",
                2 => $"That receiver has no instance of {className}, so it has no {className}.{propertyName} to clear.",
                3 => $"{className} declares no property called {propertyName}.",
                4 => $"{className}.{propertyName} is a full property and has no storage to clear. Run its accessors through {nameof(PapyrusScriptDispatcher)}.",
                5 => $"{className}.{propertyName} refers to a variable past the ones its object has, so the compiled script is older than the code reading it. Recompile it.",
                6 => $"{className}.{propertyName} is not declared as an array. Clear an object property by passing a null {nameof(IPapyrusObject)} to {nameof(PapyrusScriptDispatcher)}.{nameof(PapyrusScriptDispatcher.SetProperty)}.",
                _ => $"Clearing {className}.{propertyName} returned the unrecognized status {status}."
            });
        }
    }

    internal static void WriteArray<T>(string className, string propertyName, Variable destination, IReadOnlyCollection<T> values, TypeInfo.RawType arrayType, Action<Variable, T> setEntry)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyArray(className, propertyName, destination.Address, arrayType, (uint)values.Count, out nint array);
        if (status != 0)
        {
            throw CreateWriteException(status, className, propertyName, arrayType);
        }
        foreach ((Variable entry, T value) in Array_.FromAddress(array).GetEntries().Zip(values))
        {
            setEntry(entry, value);
        }
    }

    /// <summary>
    /// Writes one object, or an array when <paramref name="array"/> is true, to a property declaring an object or an array of objects:
    /// for a game class, each object bound to that class, and for a script's class, that script's instance bound to each object. A null object is written as None.
    /// Every object is checked first, so a failed write writes nothing.
    /// </summary>
    internal static void WriteObjects<TObject>(string className, string propertyName, Variable destination, IReadOnlyCollection<TObject?> objects, bool array) where TObject : IPapyrusObject
    {
        TObject?[] entries = [.. objects];
        nint[] objectAddresses = [.. entries.Select(papyrusObject => papyrusObject is null ? 0 : papyrusObject.Address)];
        int[] typeIds = [.. entries.Select(papyrusObject => papyrusObject is null ? 0 : PapyrusObjectType.GetTypeId(papyrusObject))];
        int status = NativePapyrus.SF_Papyrus_SetVariableObjects(destination.Address, className, propertyName, array, objectAddresses, typeIds, (uint)entries.Length, out uint failedIndex);
        string entry = array ? $" at entry {failedIndex}" : "";
        switch (status)
        {
            case 0:
                return;
            case 11:
                throw new InvalidOperationException($"{className}.{propertyName} cannot store the {entries[failedIndex]!.GetType().Name}{entry}, because Papyrus would read it as the class the property declares. Nothing was written.");
            case 12:
                throw new InvalidOperationException($"No instance of the script class {className}.{propertyName} declares is bound to the object{entry}, so the property cannot store it. Nothing was written.");
            default:
                throw CreateWriteException(status, className, propertyName, array ? TypeInfo.RawType.kObjectArray : TypeInfo.RawType.kObject);
        }
    }

    public static PapyrusType? GetPropertyType(string className, string propertyName)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyType(className, propertyName, out TypeInfo.RawType rawType, out int declaredClass);
        return status switch
        {
            0 or 5 => new PapyrusType(rawType, declaredClass),
            3 => null,
            _ => throw CreateClassException(status, className, propertyName)
        };
    }

    /// <summary>The arguments that pass a receiver to the shims: a view's address and its class's type ID, or else a script object's address.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    internal static (nint Receiver, int ReceiverTypeId, nint ScriptObject) GetNativeReceiver(IPapyrusReceiver receiver) => receiver switch
    {
        PapyrusScriptObject scriptObject => (0, 0, scriptObject.Address),
        IPapyrusObject papyrusObject => (papyrusObject.Address, PapyrusObjectType.GetTypeId(papyrusObject), 0),
        _ => throw new ArgumentException($"{receiver.GetType()} is neither an {nameof(IPapyrusObject)} nor a {nameof(PapyrusScriptObject)}.", nameof(receiver))
    };


    private static Variable GetPropertyVariable(IPapyrusReceiver receiver, string className, string propertyName, string operation, out TypeInfo.RawType declaredType)
    {
        (nint receiverAddress, int receiverTypeId, nint scriptObject) = GetNativeReceiver(receiver);
        int status = NativePapyrus.SF_Papyrus_PropertySlot(receiverAddress, receiverTypeId, scriptObject, className, propertyName, out nint variableAddress, out declaredType);
        if (status == 0)
        {
            return Variable.FromAddress(variableAddress);
        }
        throw CreatePropertyException(status, className, propertyName, operation);
    }

    private static InvalidOperationException CreatePropertyException(int status, string className, string propertyName, string operation)
    {
        return new InvalidOperationException(status switch
        {
            1 => $"There is no Papyrus virtual machine, so the {operation} of {className}.{propertyName} did not happen.",
            2 => $"That receiver has no instance of {className}, so it has no {className}.{propertyName} to {operation}.",
            3 => $"{className} declares no property called {propertyName}.",
            4 => $"{className}.{propertyName} is a full property and has no stored variable to {operation}. "
                + "Run its accessors through " + nameof(PapyrusScriptDispatcher) + ".",
            5 => $"{className}.{propertyName} refers to a variable past the ones its object has, so the compiled script is older than the code reading it. Recompile it.",
            _ => $"An attempt to {operation} {className}.{propertyName} returned the unrecognized status {status}."
        });
    }

    private static InvalidOperationException CreateClassException(int status, string className, string propertyName)
    {
        return new InvalidOperationException(status switch
        {
            1 => $"There is no Papyrus virtual machine, so the lookup of {className}.{propertyName} did not happen.",
            2 => $"The Papyrus virtual machine has no script class {className}, or the class did not link.",
            3 => $"{className} declares no property called {propertyName}.",
            6 => $"Reading the class {className}.{propertyName} declares faulted.",
            _ => $"Reading the class {className}.{propertyName} declares returned the unrecognized status {status}."
        });
    }

    private static string Name(TypeInfo.RawType rawType) => rawType switch
    {
        TypeInfo.RawType.kInt => "an int",
        TypeInfo.RawType.kFloat => "a float",
        TypeInfo.RawType.kBool => "a bool",
        TypeInfo.RawType.kString => "a string",
        TypeInfo.RawType.kObject => "an object",
        TypeInfo.RawType.kIntArray => "an int array",
        TypeInfo.RawType.kFloatArray => "a float array",
        TypeInfo.RawType.kBoolArray => "a bool array",
        TypeInfo.RawType.kStringArray => "a string array",
        TypeInfo.RawType.kObjectArray => "an object array",
        _ => $"the type {rawType}"
    };

    private static InvalidOperationException CreateWriteException(int status, string className, string propertyName, TypeInfo.RawType writtenType) => new(status switch
        {
            1 => $"There is no Papyrus virtual machine, so {className}.{propertyName} was not written.",
            2 => $"The Papyrus virtual machine has no script class {className}, or the class did not link.",
            3 => $"{className} declares no property called {propertyName}.",
            4 => $"{className}.{propertyName} is not declared as {Name(writtenType)}, so nothing was written to it.",
            5 => $"{className}.{propertyName} declares an object type with no class, so nothing was written to it.",
            6 => $"Reading the class {className}.{propertyName} declares faulted.",
            10 => $"The Papyrus virtual machine did not allocate the array {className}.{propertyName} declares, or allocated one of another length.",
            _ => $"Writing {className}.{propertyName} returned the unrecognized status {status}."
        });
}

internal static partial class NativePapyrus
{
    // The Papyrus VM's own GetPropertyValue and SetPropertyValue run the property's getter or setter as a Papyrus call, which PapyrusDispatcher makes.
    // The functions below work on the property's variable and declared type directly.
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertySlot(nint receiver, int receiverTypeId, nint scriptObject, string className, string propertyName, out nint variableAddress, out TypeInfo.RawType rawType);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertyType(string className, string propertyName, out TypeInfo.RawType rawType, out int typeId);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_SetVariableObjects(nint variable, string className, string propertyName, [MarshalAs(UnmanagedType.U1)] bool array, [In] nint[] objects, [In] int[] typeIds, uint count, out uint failedIndex);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertyArray(string className, string propertyName, nint variable, TypeInfo.RawType arrayType, uint size, out nint array);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_ClearPropertyArray(nint receiver, int receiverTypeId, nint scriptObject, string className, string propertyName);
}
