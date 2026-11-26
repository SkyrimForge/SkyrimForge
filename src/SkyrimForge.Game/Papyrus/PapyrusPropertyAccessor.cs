using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Papyrus;

internal static class PapyrusPropertyAccessor
{
    public static TValue? Get<TValue>(IPapyrusObject receiver, string className, string propertyName)
    {
        Variable variable = GetPropertyVariable(receiver, className, propertyName, "read");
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

    public static void Set(IPapyrusObject receiver, string className, string propertyName, Action<Variable> setPropertyValue)
    {
        setPropertyValue(GetPropertyVariable(receiver, className, propertyName, "write"));
    }

    public static void SetObject(IPapyrusObject receiver, string className, string propertyName, IPapyrusObject? value)
    {
        // The class is read first. The other order writes a handle into a variable declared as something else, without a report.
        int status = ReadDeclaredClass(className, propertyName, out int classId);
        if (status is not (0 or 5))
        {
            throw CreateClassException(status, className, propertyName, "write");
        }
        nint variable = GetPropertyVariable(receiver, className, propertyName, "write").Address;
        if (status == 0)
        {
            PapyrusObjectType.Write(variable, value, classId);
            return;
        }
        // Status 5 marks a script's class, whose variable stores the script instance bound to the value.
        int writeStatus = NativePapyrus.SF_Papyrus_SetVariableScriptObject(variable, className, propertyName, value?.Address ?? 0, value == null ? 0 : PapyrusObjectType.GetTypeId(value));
        if (writeStatus != 0)
        {
            throw new InvalidOperationException(writeStatus switch
            {
                1 => $"{className}.{propertyName} does not declare a script's class.",
                2 => $"No instance of the script class {className}.{propertyName} declares is bound to the {value!.GetType().Name}, so the property cannot store it.",
                _ => $"Writing {className}.{propertyName} returned the unrecognized status {writeStatus}."
            });
        }
    }

    public static void SetArray<T>(IPapyrusObject receiver, string className, string propertyName, IReadOnlyCollection<T>? values, Action<Variable, T> setEntry)
    {
        if (values == null)
        {
            ClearArray(receiver, className, propertyName);
            return;
        }
        WriteArray(className, propertyName, GetPropertyVariable(receiver, className, propertyName, "write"), values, setEntry);
    }

    public static void SetObjectArray<TObject>(IPapyrusObject receiver, string className, string propertyName, IReadOnlyCollection<TObject>? objects) where TObject : IPapyrusObject
    {
        if (objects == null)
        {
            ClearArray(receiver, className, propertyName);
            return;
        }
        WriteObjectArray(className, propertyName, GetPropertyVariable(receiver, className, propertyName, "write"), objects);
    }

    public static void ClearArray(IPapyrusObject receiver, string className, string propertyName)
    {
        int status = NativePapyrus.SF_Papyrus_ClearPropertyArray(receiver.Address, PapyrusObjectType.GetTypeId(receiver), className, propertyName);
        if (status != 0)
        {
            throw new InvalidOperationException(status switch
            {
                1 => $"There is no Papyrus virtual machine, so {className}.{propertyName} was not cleared.",
                2 => $"That receiver has no instance of {className} bound to it, so it has no {className}.{propertyName} to clear.",
                3 => $"{className} declares no property called {propertyName}.",
                4 => $"{className}.{propertyName} is a full property and has no storage to clear. Run its accessors through {nameof(PapyrusScriptDispatcher)}.",
                5 => $"{className}.{propertyName} refers to a variable past the ones its object has, so the compiled script is older than the code reading it. Recompile it.",
                6 => $"{className}.{propertyName} is not declared as an array. Clear an object property by passing a null {nameof(IPapyrusObject)} to {nameof(PapyrusScriptDispatcher)}.{nameof(PapyrusScriptDispatcher.SetProperty)}.",
                _ => $"Clearing {className}.{propertyName} returned the unrecognized status {status}."
            });
        }
    }

    internal static void WriteArray<T>(string className, string propertyName, Variable destination, IReadOnlyCollection<T> values, Action<Variable, T> setEntry)
    {
        foreach ((Variable entry, T value) in Allocate(className, propertyName, destination, values.Count).Entries.Zip(values))
        {
            setEntry(entry, value);
        }
    }

    internal static void WriteObjectArray<TObject>(string className, string propertyName, Variable destination, IReadOnlyCollection<TObject> objects) where TObject : IPapyrusObject
    {
        (IReadOnlyList<Variable> entries, int elementTypeId) =
            Allocate(className, propertyName, destination, objects.Count);
        foreach ((Variable entry, TObject papyrusObject) in entries.Zip(objects))
        {
            PapyrusObjectType.Write(entry.Address, papyrusObject, elementTypeId);
        }
    }

    private static (IReadOnlyList<Variable> Entries, int ElementTypeId) Allocate(string className, string propertyName, Variable destination, int count)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyArray(className, propertyName, destination.Address, (uint)count, out nint array, out int elementTypeId);
        if (status == 0)
        {
            return (Array_.FromAddress(array).GetEntries(), elementTypeId);
        }
        throw CreateArrayException(status, className, propertyName);
    }

    internal static int GetDeclaredClassId(string className, string propertyName, string operation)
    {
        int status = ReadDeclaredClass(className, propertyName, out int classId);
        return status == 0 ? classId : throw CreateClassException(status, className, propertyName, operation);
    }

    private static int ReadDeclaredClass(string className, string propertyName, out int classId)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyType(className, propertyName, out TypeInfo.RawType rawType, out classId);
        // The type is kNone only for a property not found.
        if (rawType is not (TypeInfo.RawType.kObject or TypeInfo.RawType.kNone))
        {
            throw new InvalidOperationException($"{className}.{propertyName} is not declared as an object, so no form, quest alias, or active magic effect can be written to it.");
        }
        return status;
    }

    public static PapyrusType? GetPropertyType(string className, string propertyName)
    {
        int status = NativePapyrus.SF_Papyrus_PropertyType(className, propertyName, out TypeInfo.RawType rawType, out int declaredClass);
        return status switch
        {
            0 or 5 => new PapyrusType(rawType, declaredClass),
            3 => null,
            _ => throw CreateClassException(status, className, propertyName, "lookup")
        };
    }

    private static Variable GetPropertyVariable(IPapyrusObject receiver, string className, string propertyName, string operation)
    {
        int status = NativePapyrus.SF_Papyrus_PropertySlot(receiver.Address, PapyrusObjectType.GetTypeId(receiver), className, propertyName, out nint variableAddress);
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
            2 => $"That receiver has no instance of {className} bound to it, so it has no {className}.{propertyName} to {operation}.",
            3 => $"{className} declares no property called {propertyName}.",
            4 => $"{className}.{propertyName} is a full property and has no stored variable to {operation}. "
                + "Run its accessors through " + nameof(PapyrusScriptDispatcher) + ".",
            5 => $"{className}.{propertyName} refers to a variable past the ones its object has, so the compiled script is older than the code reading it. Recompile it.",
            _ => $"An attempt to {operation} {className}.{propertyName} returned the unrecognized status {status}."
        });
    }

    private static InvalidOperationException CreateClassException(int status, string className, string propertyName, string operation)
    {
        return new InvalidOperationException(status switch
        {
            1 => $"There is no Papyrus virtual machine, so the {operation} of {className}.{propertyName} did not happen.",
            2 => $"The Papyrus virtual machine has no script class {className}, or the class did not link.",
            3 => $"{className} declares no property called {propertyName}.",
            5 => $"{className}.{propertyName} declares a script's class rather than one of the game's classes, and C# writes an object to such a property only when it is Auto.",
            6 => $"Reading the class {className}.{propertyName} declares faulted.",
            _ => $"Reading the class {className}.{propertyName} declares returned the unrecognized status {status}."
        });
    }

    private static InvalidOperationException CreateArrayException(int status, string className, string propertyName) => new(status switch
        {
            1 => $"There is no Papyrus virtual machine, so {className}.{propertyName} was not written.",
            2 => $"The Papyrus virtual machine has no script class {className}, or the class did not link.",
            3 => $"{className} declares no property called {propertyName}.",
            4 => $"{className}.{propertyName} is not declared as an array, so no array can be written to it.",
            5 => $"{className}.{propertyName} declares entries of a script's class rather than one of the game's classes, so no array can be written to it from C#.",
            6 => $"Reading the class the entries of {className}.{propertyName} declare faulted.",
            7 => $"The Papyrus virtual machine did not allocate the array {className}.{propertyName} declares, or allocated one of another length.",
            _ => $"Allocating the array for {className}.{propertyName} returned the unrecognized status {status}."
        });
}

internal static partial class NativePapyrus
{
    // The Papyrus VM's own GetPropertyValue and SetPropertyValue each return true and do nothing.
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertySlot(nint receiver, int receiverTypeId, string className, string propertyName, out nint variableAddress);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertyType(string className, string propertyName, out TypeInfo.RawType rawType, out int typeId);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_SetVariableScriptObject(nint variable, string className, string propertyName, nint papyrusObject, int typeId);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_PropertyArray(string className, string propertyName, nint variable, uint size, out nint array, out int elementTypeId);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_ClearPropertyArray(nint receiver, int receiverTypeId, string className, string propertyName);
}
