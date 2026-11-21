using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="FxDelegateArgs"/>.</summary>
public static class FxDelegateArgsExtensions
{
    extension(FxDelegateArgs call)
    {
        /// <summary>The values in the array of parameters the movie passed to <c>gfx.io.GameDelegate.call</c>.</summary>
        /// <remarks>Read them only while the call's handler runs.</remarks>
        public IReadOnlyList<GFxValue> Args =>
            [.. Enumerable.Range(0, (int)call.GetArgCount()).Select(i => GFxValue.FromAddress(NativeSupplements.SF_FxDelegateArgs_Arg(call.Address, (uint)i)))];

        /// <summary>Copies the values the movie passed, so they can be read after the call's handler returns.</summary>
        /// <returns>Each String as a string, Number as a double, and Boolean as a bool, or <c>null</c> for any other value and for a String whose text pointer is null.</returns>
        /// <remarks>Call it only while the call's handler runs.</remarks>
        public IReadOnlyList<object?> CopyArgs() => [.. call.Args.Select(CopyPlainValue)];

        /// <summary>Calls the ActionScript callback the movie passed to <c>gfx.io.GameDelegate.call</c>, with <paramref name="values"/> as its arguments.</summary>
        /// <remarks>Call it only while the call's handler runs.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is <c>null</c>.</exception>
        public void Respond(IReadOnlyList<GFxValue> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            NativeSupplements.SF_FxDelegateArgs_RespondWith(call.Address, values.Addresses, values.Count);
        }
    }

    private static object? CopyPlainValue(GFxValue value) =>
        value.IsString() ? value.GetString() : value.IsStringW() ? value.GetStringW() : value.IsNumber() ? value.GetNumber() : value.IsBool() ? value.GetBool() : null;
}

internal static partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial nint SF_FxDelegateArgs_Arg(nint args, uint index);

    [LibraryImport(library)]
    internal static partial void SF_FxDelegateArgs_RespondWith(nint args, [In] nint[] values, int count);
}
