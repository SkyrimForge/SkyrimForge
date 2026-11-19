using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization;

namespace SkyrimForge.Game;

/// <summary>
/// The ID of a form of type <typeparamref name="TForm"/> within the .esm, .esp, or .esl file that declares it, which does not change with the load order.
/// </summary>
/// <remarks>
/// <para>
/// Its text is the ID in hexadecimal, a tilde, and the file's name, as in 0x12EB7~Skyrim.esm.
/// <see cref="Parse"/> also accepts a vertical bar in place of the tilde, and an ID without the 0x prefix.
/// An ID that includes the file's load-order index, as xEdit shows it, such as 0100ABCD or FE001801, is reduced to the ID within the file,
/// and one with the index FF, which a form created at runtime has, is rejected.
/// </para>
/// <para>
/// <c>TESDataHandler.GetFormId</c> returns the ID in the running load order, and a form's <c>FileFormId</c> property returns its own. The type is not checked.
/// </para>
/// </remarks>
/// <param name="FileName">The name of the .esm, .esp, or .esl file that declares the form, such as Skyrim.esm.</param>
/// <param name="LocalFormId">The form's ID without the file's load-order index.</param>
[JsonConverter(typeof(FileFormIdJsonConverter))]
public readonly record struct FileFormId<TForm>(string FileName, uint LocalFormId) where TForm : struct, IForm
{
    /// <summary>Parses any of the text forms the type's remarks state.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
    /// <exception cref="FormatException">
    /// <paramref name="text"/> is not an ID and a file name joined by a tilde or a vertical bar, or its ID has the load-order index FF.
    /// </exception>
    public static FileFormId<TForm> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TryParse(text, out FileFormId<TForm> id) ? id : throw new FormatException(CreateParseErrorMessage(text));
    }

    internal static string CreateParseErrorMessage(string? text) =>
        $"\"{text}\" is not an ID and a file name joined by a tilde or a vertical bar, or its ID has the load-order index FF.";

    /// <summary>Parses as <see cref="Parse"/> does, returning false in place of throwing.</summary>
    public static bool TryParse([NotNullWhen(true)] string? text, out FileFormId<TForm> id)
    {
        const uint localFormIdMask = 0xFFFFFF;
        const uint lightLocalFormIdMask = 0xFFF;
        const uint lightIndex = 0xFE;
        const uint runtimeIndex = 0xFF;
        id = default;
        if (text == null)
        {
            return false;
        }
        int separator = text.IndexOfAny(['~', '|']);
        if (separator < 0)
        {
            return false;
        }
        ReadOnlySpan<char> number = text.AsSpan(0, separator).Trim();
        string fileName = text[(separator + 1)..].Trim();
        if (number.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            number = number[2..];
        }
        if (fileName.Length == 0 || !uint.TryParse(number, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
        {
            return false;
        }
        uint index = value >> 24;
        if (index == runtimeIndex)
        {
            return false;
        }
        id = new(fileName, index == lightIndex ? value & lightLocalFormIdMask : value & localFormIdMask);
        return true;
    }

    /// <summary>Returns the text form, as in 0x12EB7~Skyrim.esm.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"0x{LocalFormId:X}~{FileName}");

    /// <summary>Compares the local IDs, and the file names without regard to case.</summary>
    public bool Equals(FileFormId<TForm> other) => LocalFormId == other.LocalFormId && string.Equals(FileName, other.FileName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns a hash code that ignores the file name's case.</summary>
    public override int GetHashCode() => HashCode.Combine(LocalFormId, string.GetHashCode(FileName, StringComparison.OrdinalIgnoreCase));
}
