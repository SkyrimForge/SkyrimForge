using System;

namespace SkyrimForge.Game;

/// <summary>An argument to an ActionScript function, converted implicitly from a bool, a double, a string, or a <see cref="GFxValue"/>.</summary>
public readonly struct ScaleformArgument
{
    private readonly Kind kind;
    private readonly double number;
    private readonly string? text;
    private readonly nint value;

    private ScaleformArgument(Kind kind, double number = 0, string? text = null, nint value = 0)
    {
        this.kind = kind;
        this.number = number;
        this.text = text;
        this.value = value;
    }

    /// <summary>The kinds the runtime's ArgumentKind lists, in the same order.</summary>
    private enum Kind : uint
    {
        Boolean,
        Number,
        String,
        Value
    }

    /// <summary>Converts a bool to an ActionScript Boolean.</summary>
    public static implicit operator ScaleformArgument(bool value) => new(Kind.Boolean, value ? 1 : 0);

    /// <summary>Converts a double to an ActionScript Number.</summary>
    public static implicit operator ScaleformArgument(double value) => new(Kind.Number, value);

    /// <summary>Converts a string to an ActionScript String.</summary>
    public static implicit operator ScaleformArgument(string value) => new(Kind.String, text: value);

    /// <summary>Converts a value already built, such as an object or an array, to an argument.</summary>
    public static implicit operator ScaleformArgument(GFxValue value) => new(Kind.Value, value: value.Address);

    internal static void Split(ReadOnlySpan<ScaleformArgument> args, out uint[] kinds, out double[] numbers, out string?[] texts, out nint[] values)
    {
        kinds = new uint[args.Length];
        numbers = new double[args.Length];
        texts = new string?[args.Length];
        values = new nint[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            ScaleformArgument argument = args[i];
            if (argument.kind == Kind.String && argument.text == null)
            {
                throw new ArgumentNullException(nameof(args), $"Argument {i} is a null string.");
            }
            if (argument.kind == Kind.Value && argument.value == 0)
            {
                throw new ArgumentException($"Argument {i} is a GFxValue that addresses nothing.", nameof(args));
            }
            kinds[i] = (uint)argument.kind;
            numbers[i] = argument.number;
            texts[i] = argument.text;
            values[i] = argument.value;
        }
    }
}
