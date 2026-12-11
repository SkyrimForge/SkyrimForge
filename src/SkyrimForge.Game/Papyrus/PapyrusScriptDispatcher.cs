using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SkyrimForge.Papyrus;

/// <summary>Calls the functions and accesses the properties of one Papyrus script, for a script with no generated binding.</summary>
/// <remarks>
/// A receiver is a view over an object to which an instance of this script is bound,
/// or a <see cref="PapyrusScriptObject"/> that is an instance of this script or of a script that extends it.
/// A call on a script object runs even once the game has unbound it from its object.
/// An active magic effect can be a receiver only if it has a target and a nonzero <c>UsUniqueID</c>, without which the game gives it no handle.
/// A call of a function of one of the game's classes, such as Actor, on a view first binds an instance of the class to its object if the object has none,
/// as passing a form to a parameter of that class does.
/// A string or an array read as a result or a property is never <c>null</c>. Papyrus has no None string, and a None array reads as one with no entries.
/// Every task here completes from work queued on <see cref="ITaskQueue"/>, under the terms that interface documents.
/// </remarks>
public sealed class PapyrusScriptDispatcher
{
    /// <summary>Creates a dispatcher for the script <paramref name="scriptName"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="scriptName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="scriptName"/> is empty.</exception>
    public PapyrusScriptDispatcher(string scriptName)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptName);
        ScriptName = scriptName;
    }

    /// <summary>The script these calls name.</summary>
    public string ScriptName { get; }

    /// <summary>Calls a function of this script on a receiver, reading the return value as <typeparamref name="TValue"/>.</summary>
    /// <returns>
    /// A task with the return value. It faults if the value cannot be read as <typeparamref name="TValue"/>,
    /// and is canceled if the call was destroyed without running.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="arguments"/> was passed to a call already. The exception is stored in the returned task instead if no Papyrus virtual machine exists,
    /// the script or the function does not exist, the arguments do not match the parameters the function declares,
    /// the script is one of the game's classes and an instance of it could not be bound to the receiver,
    /// the script is not and the receiver has no instance of it bound, which <see cref="Bind"/> makes,
    /// or the receiver is a script object that is an instance of neither this script nor a script that extends it.
    /// </exception>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="functionName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException">
    /// <paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released. The exception is stored in the returned task.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="functionName"/> is empty.</exception>
    public Task<TValue?> CallAsync<TValue>(IPapyrusReceiver receiver, string functionName, PapyrusArguments? arguments = null)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        arguments?.Consume();
        return PapyrusDispatcher.Instance.DispatchFunctionCallAsync<TValue>(receiver, ScriptName, functionName, arguments);
    }

    /// <summary>Calls a function whose return value is of no interest.</summary>
    /// <inheritdoc cref="CallAsync{TValue}(IPapyrusReceiver, string, PapyrusArguments?)" path="/exception"/>
    public Task CallAsync(IPapyrusReceiver receiver, string functionName, PapyrusArguments? arguments = null)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        arguments?.Consume();
        return PapyrusDispatcher.Instance.DispatchFunctionCallAsync(receiver, ScriptName, functionName, arguments);
    }

    /// <summary>Calls a global (static) function of this script.</summary>
    /// <inheritdoc cref="CallAsync{TValue}(IPapyrusReceiver, string, PapyrusArguments?)" path="/returns"/>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="arguments"/> was passed to a call already. The exception is stored in the returned task instead if no Papyrus virtual machine exists,
    /// the script or the function does not exist, or the arguments do not match the parameters the function declares.
    /// </exception>
    /// <exception cref="ArgumentNullException"><paramref name="functionName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="functionName"/> is empty.</exception>
    public Task<TValue?> CallAsync<TValue>(string functionName, PapyrusArguments? arguments = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        arguments?.Consume();
        return PapyrusDispatcher.Instance.DispatchStaticCallAsync<TValue>(ScriptName, functionName, arguments);
    }

    /// <summary>Calls a global function whose return value is of no interest.</summary>
    /// <inheritdoc cref="CallAsync{TValue}(string, PapyrusArguments?)" path="/exception"/>
    public Task CallAsync(string functionName, PapyrusArguments? arguments = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        arguments?.Consume();
        return PapyrusDispatcher.Instance.DispatchStaticCallAsync(ScriptName, functionName, arguments);
    }

    /// <summary>Reads an Auto property of this script from a receiver.</summary>
    /// <remarks>Read a full property through <see cref="CallGetterAsync"/>. Call on the game's thread.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="InvalidOperationException">The property could not be read.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public TValue? GetProperty<TValue>(IPapyrusReceiver receiver, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        return PapyrusPropertyAccessor.Get<TValue>(receiver, ScriptName, propertyName);
    }

    /// <summary>Returns the type of the property <paramref name="propertyName"/> that this script declares or inherits, or <c>null</c> if it has none.</summary>
    /// <remarks>
    /// A property declaring a script's class, or an array of one, reports the nearest game class the script extends, such as ReferenceAlias,
    /// or <see cref="PapyrusType.Form(FormType)"/> with <see cref="FormType.None"/> if it extends none. Call on the game's thread.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// No Papyrus virtual machine exists, the script is not installed or did not link, or the class the property declares could not be read.
    /// </exception>
    public PapyrusType? GetPropertyType(string propertyName)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        return PapyrusPropertyAccessor.GetPropertyType(ScriptName, propertyName);
    }

    /// <summary>Writes an int into an Auto property of this script on a receiver.</summary>
    /// <remarks>Write a full property through <see cref="CallSetter(IPapyrusReceiver, string, int)"/>. Call on the game's thread.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="InvalidOperationException">The property could not be written, or it is declared as another type.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, int value) => SetProperty(receiver, propertyName, TypeInfo.RawType.kInt, variable => variable.SetSInt(value));

    /// <summary>Writes a float into an Auto property of this script on a receiver.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, float value) => SetProperty(receiver, propertyName, TypeInfo.RawType.kFloat, variable => variable.SetFloat(value));

    /// <summary>Writes a bool into an Auto property of this script on a receiver.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, bool value) => SetProperty(receiver, propertyName, TypeInfo.RawType.kBool, variable => variable.SetBool(value));

    /// <summary>Writes a string into an Auto property of this script on a receiver. Null is written as the empty string.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, string? value) => SetProperty(receiver, propertyName, TypeInfo.RawType.kString, variable => variable.SetString(value ?? ""));

    /// <summary>
    /// Writes a Papyrus object, or None for null, into an Auto object property of this script on a receiver.
    /// A literal <c>null</c> matches multiple overloads and does not compile, so pass <c>(IPapyrusObject?)null</c>.
    /// </summary>
    /// <remarks>
    /// A property declaring a script's class stores that script's instance bound to the object, and the write fails if none is bound.
    /// Write a full property through <see cref="CallSetter(IPapyrusReceiver, string, int)"/>. Call on the game's thread.
    /// </remarks>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, IPapyrusObject? value)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PapyrusPropertyAccessor.SetObject(receiver, ScriptName, propertyName, value);
    }

    /// <summary>Writes an array of ints into an Auto array property of this script on a receiver. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="values"/> has more than 128 entries.</exception>
    /// <exception cref="InvalidOperationException">The property could not be written, or it is declared as another type.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<int>? values) =>
        SetPropertyArray(receiver, propertyName, values, TypeInfo.RawType.kIntArray, (entry, value) => entry.SetSInt(value));

    /// <summary>Writes an array of floats into an Auto array property of this script on a receiver. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<float>? values) =>
        SetPropertyArray(receiver, propertyName, values, TypeInfo.RawType.kFloatArray, (entry, value) => entry.SetFloat(value));

    /// <summary>Writes an array of bools into an Auto array property of this script on a receiver. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<bool>? values) =>
        SetPropertyArray(receiver, propertyName, values, TypeInfo.RawType.kBoolArray, (entry, value) => entry.SetBool(value));

    /// <summary>
    /// Writes an array of strings into an Auto array property of this script on a receiver.
    /// Null writes None, not an empty array, and a <c>null</c> entry is written as the empty string.
    /// </summary>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void SetProperty(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<string?>? values) =>
        SetPropertyArray(receiver, propertyName, values, TypeInfo.RawType.kStringArray, (entry, value) => entry.SetString(value ?? ""));

    /// <summary>Writes an array of Papyrus objects into an Auto array property of this script on a receiver. Null writes None, not an empty array.</summary>
    /// <remarks>
    /// A null entry is written as None.
    /// A property declaring an array of a script's class stores that script's instance bound to each object, and the write fails if any object has none bound.
    /// It also fails if an object does not fit the game class the entries declare. Every object is checked first, so a failed write writes nothing.
    /// Write a full property through <see cref="CallSetter(IPapyrusReceiver, string, int)"/>. Call on the game's thread.
    /// </remarks>
    /// <inheritdoc cref="SetProperty(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void SetProperty<TObject>(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<TObject?>? values) where TObject : IPapyrusObject
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PapyrusArguments.ThrowIfArrayTooLong(values);
        PapyrusPropertyAccessor.SetObjectArray(receiver, ScriptName, propertyName, values);
    }

    internal void SetProperty(IPapyrusReceiver receiver, string propertyName, TypeInfo.RawType writtenType, Action<Variable> setPropertyValue)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PapyrusPropertyAccessor.Set(receiver, ScriptName, propertyName, writtenType, setPropertyValue);
    }

    private void SetPropertyArray<T>(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<T>? values, TypeInfo.RawType arrayType, Action<Variable, T> setEntry)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PapyrusArguments.ThrowIfArrayTooLong(values);
        PapyrusPropertyAccessor.SetArray(receiver, ScriptName, propertyName, values, arrayType, setEntry);
    }

    /// <summary>Runs the getter of a full property, which is a Papyrus function and not a stored variable.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="InvalidOperationException">The getter could not be called. The exception is stored in the returned task.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public Task<TValue?> CallGetterAsync<TValue>(IPapyrusReceiver receiver, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        return PapyrusDispatcher.Instance.DispatchPropertyGetAsync<TValue>(receiver, ScriptName, propertyName);
    }

    /// <summary>Runs a full property's setter with an int.</summary>
    /// <remarks>Returns once the write is accepted. The setter runs a frame or two later.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="InvalidOperationException">The setter could not be called.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, int value) => CallSetter(receiver, propertyName, variable => variable.SetSInt(value));

    /// <summary>Runs a full property's setter with a float.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, float value) => CallSetter(receiver, propertyName, variable => variable.SetFloat(value));

    /// <summary>Runs a full property's setter with a bool.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, bool value) => CallSetter(receiver, propertyName, variable => variable.SetBool(value));

    /// <summary>Runs a full property's setter with a string. Null is written as the empty string.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, string? value) => CallSetter(receiver, propertyName, variable => variable.SetString(value ?? ""));

    /// <summary>Runs a full object property's setter with a Papyrus object. Null writes None.</summary>
    /// <remarks>
    /// A property declaring a script's class receives that script's instance bound to the object.
    /// Returns once the write is accepted. The setter runs a frame or two later.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="InvalidOperationException">
    /// The setter could not be called, the property is not declared as an object, the class of <paramref name="value"/> does not fit the class the property declares,
    /// or the property declares a script's class and no instance of it is bound to <paramref name="value"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, IPapyrusObject? value) =>
        CallSetter(receiver, propertyName, argument => PapyrusPropertyAccessor.WriteObjects<IPapyrusObject>(ScriptName, propertyName, argument, [value], false));

    /// <summary>Runs a full array property's setter with an array of ints. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, int)" path="/remarks"/>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> or <paramref name="propertyName"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="receiver"/> is a <see cref="PapyrusScriptObject"/> that was released.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="values"/> has more than 128 entries.</exception>
    /// <exception cref="InvalidOperationException">The setter could not be called, or the property is declared as another type.</exception>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty.</exception>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<int>? values) =>
        CallSetterArray(receiver, propertyName, values, TypeInfo.RawType.kIntArray, (entry, value) => entry.SetSInt(value));

    /// <summary>Runs a full array property's setter with an array of floats. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<float>? values) =>
        CallSetterArray(receiver, propertyName, values, TypeInfo.RawType.kFloatArray, (entry, value) => entry.SetFloat(value));

    /// <summary>Runs a full array property's setter with an array of bools. Null writes None, not an empty array.</summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<bool>? values) =>
        CallSetterArray(receiver, propertyName, values, TypeInfo.RawType.kBoolArray, (entry, value) => entry.SetBool(value));

    /// <summary>
    /// Runs a full array property's setter with an array of strings.
    /// Null writes None, not an empty array, and a <c>null</c> entry is written as the empty string.
    /// </summary>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/remarks"/>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void CallSetter(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<string?>? values) =>
        CallSetterArray(receiver, propertyName, values, TypeInfo.RawType.kStringArray, (entry, value) => entry.SetString(value ?? ""));

    /// <summary>Runs a full array property's setter with an array of Papyrus objects. Null writes None, not an empty array, and a null entry writes None.</summary>
    /// <remarks>
    /// An array of a script's class receives that script's instance bound to each object.
    /// Nothing is called if any object has none bound, or does not fit the game class the entries declare.
    /// Returns once the write is accepted. The setter runs a frame or two later.
    /// </remarks>
    /// <inheritdoc cref="CallSetter(IPapyrusReceiver, string, IReadOnlyCollection{int})" path="/exception"/>
    public void CallSetter<TObject>(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<TObject?>? values) where TObject : IPapyrusObject
    {
        PapyrusArguments.ThrowIfArrayTooLong(values);
        CallSetter(receiver, propertyName, argument =>
        {
            if (values != null)
            {
                PapyrusPropertyAccessor.WriteObjects(ScriptName, propertyName, argument, values, true);
            }
        });
    }

    private void CallSetter(IPapyrusReceiver receiver, string propertyName, Action<Variable> setPropertyValue)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PapyrusDispatcher.Instance.SetProperty(receiver, ScriptName, propertyName, setPropertyValue);
    }

    private void CallSetterArray<T>(IPapyrusReceiver receiver, string propertyName, IReadOnlyCollection<T>? values, TypeInfo.RawType arrayType, Action<Variable, T> setEntry)
    {
        PapyrusArguments.ThrowIfArrayTooLong(values);
        CallSetter(receiver, propertyName, argument =>
        {
            // Left unset for None. An empty array is a different value and is allocated.
            if (values != null)
            {
                PapyrusPropertyAccessor.WriteArray(ScriptName, propertyName, argument, values, arrayType, setEntry);
            }
        });
    }

    /// <summary>Binds an instance of this script to a receiver. Does nothing if one is bound already.</summary>
    /// <remarks>
    /// Call on the game's thread. An instance bound here starts at the defaults its script declares, because no Creation Kit record supplies its property values.
    /// A save records the binding and the property values, so the script must stay installed while those saves are played.
    /// The Papyrus VM raises OnInit on the new instance within a frame of the bind.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Nothing was bound.</exception>
    public void Bind(IPapyrusObject receiver)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        int status = NativePapyrus.SF_Papyrus_BindScript(receiver.Address, PapyrusObjectType.GetTypeId(receiver), ScriptName);
        if (status != 0)
        {
            throw new InvalidOperationException(status switch
            {
                1 => $"There is no Papyrus virtual machine, so {ScriptName} was not bound.",
                2 => $"The Papyrus virtual machine has no handle for that receiver, so {ScriptName} cannot be bound to it.",
                3 => $"The Papyrus virtual machine has no script called {ScriptName}, or the script did not link. Install the compiled {ScriptName}.pex in the game's Data\\Scripts folder.",
                4 => $"The Papyrus virtual machine did not create an instance of {ScriptName}.",
                5 => $"The bind of {ScriptName} to that receiver ran, but reading it back found nothing bound.",
                6 => $"The Papyrus virtual machine did not bind {ScriptName} to that receiver. A script binds only to an object of the class its Scriptname extends.",
                _ => $"Binding {ScriptName} returned the unrecognized status {status}."
            });
        }
    }

    /// <summary>Returns whether an instance of this script, or of a script that extends it, is bound to <paramref name="receiver"/>.</summary>
    /// <remarks>A script that is not installed is bound to nothing. Call on the game's thread.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">No Papyrus virtual machine exists.</exception>
    public bool IsBoundTo(IPapyrusObject receiver)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        return IsBound(receiver, ScriptName);
    }

    /// <summary>Throws unless an instance of this script, or of a script that extends it, is bound to <paramref name="receiver"/>.</summary>
    /// <inheritdoc cref="IsBoundTo(IPapyrusObject)" path="/remarks"/>
    /// <exception cref="ArgumentNullException"><paramref name="receiver"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    /// No instance of this script, or of a script that extends it, is bound to <paramref name="receiver"/>, or no Papyrus virtual machine exists.
    /// </exception>
    public void ThrowIfNotBoundTo(IPapyrusObject receiver)
    {
        if (!IsBoundTo(receiver))
        {
            throw new InvalidOperationException($"Neither {ScriptName} nor a script that extends it is bound to {Describe(receiver)}. "
                + "A script is bound to an object when a record attaches it to that object or a plugin binds it, and only while the script's .pex file is installed.");
        }
    }

    /// <summary>
    /// Retains the script object of this script, or of a script that extends it, bound to <paramref name="receiver"/>, or returns <c>null</c> if none is bound.
    /// </summary>
    /// <remarks>
    /// A script that is not installed is bound to nothing. Call on the game's thread.
    /// The returned object stays valid across an await until it is disposed or the game ends,
    /// and the script class's FromScriptObject returns an instance that calls the script on it.
    /// Dispose the returned object once no code uses it.
    /// </remarks>
    /// <inheritdoc cref="IsBoundTo(IPapyrusObject)" path="/exception"/>
    public PapyrusScriptObject? GetScriptObject(IPapyrusObject receiver)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        int status = NativePapyrus.SF_Papyrus_RetainBoundObject(receiver.Address, PapyrusObjectType.GetTypeId(receiver), ScriptName, out nint retained);
        return IsBound(status, ScriptName) ? PapyrusScriptObject.Adopt(retained) : null;
    }

    /// <summary>Throws unless <paramref name="scriptObject"/> is an instance of this script or of a script that extends it.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="scriptObject"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="scriptObject"/> is an instance of neither this script nor a script that extends it.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="scriptObject"/> was released.</exception>
    public void ThrowIfNotInstance(PapyrusScriptObject scriptObject)
    {
        ArgumentNullException.ThrowIfNull(scriptObject);
        if (!scriptObject.IsInstance(ScriptName))
        {
            throw new InvalidOperationException($"The script object is an instance of neither {ScriptName} nor a script that extends it.");
        }
    }

    private static string Describe(IPapyrusObject receiver) => receiver switch
    {
        { Address: 0 } => "a view over address zero",
        IForm form => $"the form {form.FormID:X8}",
        IAlias alias => alias.OwningQuest is { } quest ? $"the alias {alias.AliasName} of the quest {quest.FormID:X8}" : $"the alias {alias.AliasName}",
        IActiveMagicEffect effect => effect.GetBaseObject() is { } magicEffect ? $"an active magic effect of the magic effect {magicEffect.FormID:X8}" : "an active magic effect",
        _ => receiver.GetType().Name
    };

    internal static bool IsBound(IPapyrusObject receiver, string className)
    {
        return IsBound(NativePapyrus.SF_Papyrus_HasBoundObject(receiver.Address, PapyrusObjectType.GetTypeId(receiver), className), className);
    }

    // Reads a status that SF_Papyrus_HasBoundObject or SF_Papyrus_RetainBoundObject returns.
    private static bool IsBound(int status, string className)
    {
        return status switch
        {
            0 => true,
            2 => false,
            1 => throw new InvalidOperationException($"There is no Papyrus virtual machine, so whether {className} is bound to that receiver is unknown."),
            _ => throw new InvalidOperationException($"Testing whether {className} is bound to that receiver returned the unrecognized status {status}.")
        };
    }
}

internal static partial class NativePapyrus
{
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_BindScript(nint receiver, int receiverTypeId, string className);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_HasBoundObject(nint receiver, int receiverTypeId, string className);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_Papyrus_RetainBoundObject(nint receiver, int receiverTypeId, string className, out nint retained);
}
