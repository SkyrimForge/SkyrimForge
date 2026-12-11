using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;

namespace SkyrimForge.Papyrus;

/// <summary>One Papyrus value, read as whichever type is requested: an argument a script passed, a value a function returned, or a property.</summary>
/// <remarks>
/// An argument or receiver is valid only for the duration of the <see cref="PapyrusCall"/> that provided it. Copy a value out to use it after the call.
/// </remarks>
public readonly ref struct PapyrusValue
{
    private readonly Variable variable;

    private readonly int objectTypeId;

    internal PapyrusValue(Variable variable, int objectTypeId)
    {
        this.variable = variable;
        this.objectTypeId = objectTypeId;
    }

    /// <summary>The shims dereference the variable without checking, so a missing one would fault the game.</summary>
    private Variable Variable => variable.Exists ? variable : throw new InvalidOperationException("The value has no variable.");

    // Every read tests the type first, because Variable's accessors check with an assert that release builds remove, and then read the union regardless.

    /// <summary>The value as an int.</summary>
    /// <exception cref="InvalidOperationException">It stores another type.</exception>
    public int Int => Variable.IsInt() ? Variable.GetSInt() : throw GetTypeMismatchException("Int");

    /// <summary>The value as a float.</summary>
    /// <exception cref="InvalidOperationException">It stores another type.</exception>
    public float Float => Variable.IsFloat() ? Variable.GetFloat() : throw GetTypeMismatchException("Float");

    /// <summary>The value as a bool.</summary>
    /// <exception cref="InvalidOperationException">It stores another type.</exception>
    public bool Bool => Variable.IsBool() ? Variable.GetBool() : throw GetTypeMismatchException("Bool");

    /// <summary>The value as a string, empty if nothing wrote one.</summary>
    /// <exception cref="InvalidOperationException">It stores another type.</exception>
    public string String => Variable.IsString() ? Variable.GetString() : throw GetTypeMismatchException("String");

    /// <summary>The value as a form, or <c>null</c> if it is None.</summary>
    /// <exception cref="InvalidOperationException">It stores a type other than an object, or its declared class is a quest alias or an active magic effect.</exception>
    public Form? Form => PapyrusObjectType.IsForm(objectTypeId) ? Game.Form.OrNull(GetObjectAddress()) : throw GetTypeMismatchException("a form");

    /// <summary>Reads the value as an array, with no entries if the value is None.</summary>
    /// <exception cref="InvalidOperationException">It stores a type other than an array.</exception>
    public PapyrusArray Array()
    {
        // A native can return a None value that has no array type, as SKSE's FormList.ToArray does for an empty list.
        if (!Variable.IsArray() && !Variable.IsNoneArray() && !Variable.IsNoneObject())
        {
            throw GetTypeMismatchException("an array");
        }

        return new PapyrusArray(Variable.IsArray() && Variable.GetArray() is { } array ? array.GetEntries() : [], objectTypeId);
    }

    /// <summary>
    /// Reads the value as <typeparamref name="T"/>, which is <c>int</c>, <c>float</c>, <c>bool</c>, <c>string</c>,
    /// a view that implements <see cref="IPapyrusObject"/>, such as <see cref="Actor"/> or <see cref="ReferenceAlias"/>, or an array of one of those.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// It stores another type, an object that is not a <typeparamref name="T"/>, an array entry that is not of <typeparamref name="T"/>'s element type,
    /// or it is None and <typeparamref name="T"/> is a non-nullable value type.
    /// </exception>
    /// <exception cref="TypeInitializationException">Papyrus has no such type, wrapping the <see cref="NotSupportedException"/> that identifies it.</exception>
    public T? As<T>()
    {
        object? argumentValue = PapyrusMarshalling<T>.ReadArgument(this);
        if (argumentValue == null && default(T) != null)
        {
            throw new InvalidOperationException($"A Papyrus value containing {TypeName} was read as {typeof(T)}, which cannot represent None. Read it as the nullable type to accept it.");
        }
        return (T?)argumentValue;
    }

    /// <summary>Retains the script object the value stores and returns it, or returns <c>null</c> if the value is None.</summary>
    /// <remarks>
    /// Unlike the value, the returned object remains valid after the call that provided the value returns, until it is disposed or the game ends.
    /// Each call retains the script object again and returns a new instance, which is disposed separately.
    /// A native's <see cref="PapyrusCall.Self"/> stores the script object the native was called on even once the game has unbound it from its receiver,
    /// as the game unbinds an active magic effect's scripts before their OnEffectFinish runs. Self then reads as None through <see cref="As{T}"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">It stores a type other than an object.</exception>
    public PapyrusScriptObject? GetScriptObject() => GetStoredObject() is { } scriptObject ? PapyrusScriptObject.Retain(scriptObject) : null;

    internal nint GetObjectAddress() => GetStoredObject()?.Resolve((uint)objectTypeId) ?? 0;

    /// <summary>Returns the stored object's address, or zero for None, after checking that its class fits <paramref name="view"/>.</summary>
    internal nint GetObjectAddress(PapyrusObjectType view)
    {
        nint address = GetObjectAddress();
        if (address == 0)
        {
            return address;
        }
        // An object resolved as an alias class is an alias, which reports its own class. Any other object is of the class the value declares.
        int ownTypeId = NativePapyrus.SF_Papyrus_FitsClass(objectTypeId, PapyrusObjectType.FromView(typeof(Alias)).TypeId) ? (int)Alias.FromAddress(address).GetVMTypeID() : objectTypeId;
        return NativePapyrus.SF_Papyrus_FitsClass(ownTypeId, view.TypeId)
            ? address : throw new InvalidOperationException($"A Papyrus value storing an object of the class with type ID {ownTypeId} was read as {view.View.Name}, which that object is not.");
    }

    private Object_? GetStoredObject()
    {
        if (!(Variable.IsObject() || Variable.IsNoneObject()))
        {
            throw GetTypeMismatchException("an object");
        }
        return Variable.GetObject();
    }

    private InvalidOperationException GetTypeMismatchException(string readAs)
    {
        return new InvalidOperationException($"A Papyrus value containing {TypeName} was read as {readAs}. For an argument, the registration and the implementation disagree about the parameter. "
            + "For a return value or a property, the type requested is not the type the script declares.");
    }

    // The None tests precede IsObject and IsArray, which also accept a None variable.
    private string TypeName => Variable.IsInt() ? "Int"
            : Variable.IsFloat() ? "Float"
            : Variable.IsBool() ? "Bool"
            : Variable.IsString() ? "String"
            : Variable.IsNoneObject() ? "None, an object variable with nothing in it"
            : Variable.IsNoneArray() ? "None, an array variable with nothing in it" : Variable.IsObject() ? "an object" : Variable.IsArray() ? "an array" : "an unrecognized type";
}
