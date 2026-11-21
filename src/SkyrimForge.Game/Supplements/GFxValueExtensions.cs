using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="GFxValue"/>.</summary>
public static class GFxValueExtensions
{
    extension(GFxValue value)
    {
        /// <summary>Sets the member <paramref name="name"/> of this ActionScript object to an ActionScript Boolean.</summary>
        /// <returns>Whether the member was set.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool SetMember(string name, bool val)
        {
            ArgumentNullException.ThrowIfNull(name);
            return NativeSupplements.SF_GFxValue_SetMemberBoolean(value.Address, name, val);
        }

        /// <summary>Sets the member <paramref name="name"/> of this ActionScript object to an ActionScript Number.</summary>
        /// <returns>Whether the member was set.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool SetMember(string name, double val)
        {
            ArgumentNullException.ThrowIfNull(name);
            return NativeSupplements.SF_GFxValue_SetMemberNumber(value.Address, name, val);
        }

        /// <summary>Sets the member <paramref name="name"/> of this ActionScript object to an ActionScript String.</summary>
        /// <returns>Whether the member was set.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="val"/> is <c>null</c>.</exception>
        public bool SetMember(string name, string val)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(val);
            return NativeSupplements.SF_GFxValue_SetMemberString(value.Address, name, val);
        }

        /// <summary>Appends an ActionScript Boolean to this ActionScript array.</summary>
        /// <returns>Whether the element was appended.</returns>
        public bool PushBack(bool val) => NativeSupplements.SF_GFxValue_PushBackBoolean(value.Address, val);

        /// <summary>Appends an ActionScript Number to this ActionScript array.</summary>
        /// <returns>Whether the element was appended.</returns>
        public bool PushBack(double val) => NativeSupplements.SF_GFxValue_PushBackNumber(value.Address, val);

        /// <summary>Appends an ActionScript String to this ActionScript array.</summary>
        /// <returns>Whether the element was appended.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="val"/> is <c>null</c>.</exception>
        public bool PushBack(string val)
        {
            ArgumentNullException.ThrowIfNull(val);
            return NativeSupplements.SF_GFxValue_PushBackString(value.Address, val);
        }

        /// <summary>Sets the element at <paramref name="idx"/> of this ActionScript array to an ActionScript Boolean.</summary>
        /// <returns>Whether the element was set.</returns>
        public bool SetElement(uint idx, bool val) => NativeSupplements.SF_GFxValue_SetElementBoolean(value.Address, idx, val);

        /// <summary>Sets the element at <paramref name="idx"/> of this ActionScript array to an ActionScript Number.</summary>
        /// <returns>Whether the element was set.</returns>
        public bool SetElement(uint idx, double val) => NativeSupplements.SF_GFxValue_SetElementNumber(value.Address, idx, val);

        /// <summary>Sets the element at <paramref name="idx"/> of this ActionScript array to an ActionScript String.</summary>
        /// <returns>Whether the element was set.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="val"/> is <c>null</c>.</exception>
        public bool SetElement(uint idx, string val)
        {
            ArgumentNullException.ThrowIfNull(val);
            return NativeSupplements.SF_GFxValue_SetElementString(value.Address, idx, val);
        }

        /// <summary>Copies the elements of this ActionScript array into values that stay valid, even if the array changes, until the list is disposed.</summary>
        /// <exception cref="InvalidOperationException">The value is not an ActionScript array.</exception>
        public ScaleformValueList GetElements()
        {
            if (!value.IsArray())
            {
                throw new InvalidOperationException("The Scaleform value is not an array, so it has no elements.");
            }
            return new ScaleformValueList([.. Enumerable.Range(0, (int)value.GetArraySize()).Select(i => CopyElement(value, (uint)i))]);
        }

        /// <summary>Reads the member <paramref name="name"/> of this ActionScript object if it is an ActionScript Boolean.</summary>
        /// <returns>Whether the object has the member and it is a Boolean.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool TryGetBoolean(string name, out bool boolean)
        {
            ArgumentNullException.ThrowIfNull(name);
            return NativeSupplements.SF_GFxValue_GetMemberBoolean(value.Address, name, out boolean);
        }

        /// <summary>Reads the member <paramref name="name"/> of this ActionScript object if it is an ActionScript Number.</summary>
        /// <returns>Whether the object has the member and it is a Number.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool TryGetNumber(string name, out double number)
        {
            ArgumentNullException.ThrowIfNull(name);
            return NativeSupplements.SF_GFxValue_GetMemberNumber(value.Address, name, out number);
        }

        /// <summary>Copies the text of the member <paramref name="name"/> of this ActionScript object if it is an ActionScript String.</summary>
        /// <returns>Whether the object has the member and it is a String.</returns>
        /// <remarks>Text longer than 256 bytes is read a second time, so a member that is a property runs its getter twice.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool TryGetString(string name, [NotNullWhen(true)] out string? text)
        {
            ArgumentNullException.ThrowIfNull(name);
            text = Sequences.ReadStringOrEmpty((ref byte first, int capacity) => NativeSupplements.SF_GFxValue_GetMemberString(value.Address, name, ref first, capacity));
            return text != null;
        }

        /// <summary>Calls the method <paramref name="name"/> of this ActionScript object with arguments that convert implicitly from plain values.</summary>
        /// <param name="name">The method's name.</param>
        /// <param name="result">The value that receives the method's return value, or <c>null</c> to discard it.</param>
        /// <param name="args">The arguments, each a <see cref="ScaleformArgument"/> converted from a bool, a double, a string, or a <see cref="GFxValue"/>.</param>
        /// <returns>Whether the method was called.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>, or an argument is a null string.</exception>
        /// <exception cref="ArgumentException">An argument is a <see cref="GFxValue"/> that addresses nothing.</exception>
        public bool Invoke(string name, GFxValue? result, params ReadOnlySpan<ScaleformArgument> args)
        {
            ArgumentNullException.ThrowIfNull(name);
            ScaleformArgument.Split(args, out uint[] kinds, out double[] numbers, out string?[] texts, out nint[] values);
            return NativeSupplements.SF_GFxValue_InvokeArguments(value.Address, name, result?.Address ?? 0, kinds, numbers, texts, values, args.Length);
        }
    }

    // A new value is undefined, and stays undefined if the element cannot be read.
    private static ScaleformValue CopyElement(GFxValue array, uint index)
    {
        ScaleformValue element = ScaleformValue.Create();
        array.GetElement(index, element.Value);
        return element;
    }
}

internal static partial class NativeSupplements
{
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetMemberBoolean(nint self, string name, [MarshalAs(UnmanagedType.U1)] bool value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetMemberNumber(nint self, string name, double value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetMemberString(nint self, string name, string value);

    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_PushBackBoolean(nint self, [MarshalAs(UnmanagedType.U1)] bool value);

    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_PushBackNumber(nint self, double value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_PushBackString(nint self, string value);

    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetElementBoolean(nint self, uint index, [MarshalAs(UnmanagedType.U1)] bool value);

    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetElementNumber(nint self, uint index, double value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_SetElementString(nint self, uint index, string value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_GetMemberBoolean(nint self, string name, [MarshalAs(UnmanagedType.U1)] out bool value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_GetMemberNumber(nint self, string name, out double value);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SF_GFxValue_GetMemberString(nint self, string name, ref byte buffer, int capacity);

    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxValue_InvokeArguments(nint self, string name, nint result, uint[] kinds, double[] numbers, string?[] texts, nint[] values, int count);
}
