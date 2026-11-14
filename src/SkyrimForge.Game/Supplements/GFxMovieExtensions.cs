using System;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="IGFxMovie"/>.</summary>
public static class GFxMovieExtensions
{
    extension<T>(T movie) where T : IGFxMovie
    {
        /// <summary>Sets the variable at <paramref name="pathToVar"/> to an ActionScript Boolean.</summary>
        /// <returns>Whether the variable was set.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="pathToVar"/> is <c>null</c>.</exception>
        public bool SetVariable(string pathToVar, bool value, GFxMovie.SetVarType setType = GFxMovie.SetVarType.kSticky)
        {
            using (ScaleformValue booleanValue = ScaleformValue.Create())
            {
                booleanValue.Value.SetBoolean(value);
                return movie.SetVariable(pathToVar, booleanValue.Value, setType);
            }
        }

        /// <summary>Calls the ActionScript method at <paramref name="methodName"/>.</summary>
        /// <param name="methodName">The method's path, such as <c>_root.menu.SetData</c>.</param>
        /// <param name="result">Receives the method's return value, or <c>null</c> to discard it.</param>
        /// <param name="args">The arguments, each converted implicitly from a bool, a double, a string, or a <see cref="GFxValue"/>.</param>
        /// <returns>Whether the method was called.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="methodName"/> is <c>null</c>, or an argument is a null string.</exception>
        /// <exception cref="ArgumentException">An argument is a <see cref="GFxValue"/> that addresses nothing.</exception>
        public bool Invoke(string methodName, GFxValue? result, params ReadOnlySpan<ScaleformArgument> args)
        {
            ArgumentNullException.ThrowIfNull(methodName);
            ScaleformArgument.Split(args, out uint[] kinds, out double[] numbers, out string?[] texts, out nint[] values);
            return NativeSupplements.SF_GFxMovie_InvokeArguments(movie.Address, methodName, result?.Address ?? 0, kinds, numbers, texts, values, args.Length);
        }
    }
}

internal static partial class NativeSupplements
{
    [LibraryImport(library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_GFxMovie_InvokeArguments(nint self, string name, nint result, uint[] kinds, double[] numbers, string?[] texts, nint[] values, int count);
}
