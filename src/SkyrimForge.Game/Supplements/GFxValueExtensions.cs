using System;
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
}
