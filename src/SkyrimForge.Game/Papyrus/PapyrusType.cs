using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;

namespace SkyrimForge.Papyrus;

/// <summary>A Papyrus type, as a script declares it for a parameter, a return value, or a property.</summary>
public readonly record struct PapyrusType
{
    internal PapyrusType(TypeInfo.RawType rawType, int objectTypeId)
    {
        Raw = rawType;
        ObjectTypeId = objectTypeId;
    }

    /// <summary>The return type of a function declaring none. Papyrus has no None parameter.</summary>
    public static PapyrusType None => new(TypeInfo.RawType.kNone, 0);

    /// <summary>The Papyrus int type.</summary>
    public static PapyrusType Int => new(TypeInfo.RawType.kInt, 0);

    /// <summary>The Papyrus float type.</summary>
    public static PapyrusType Float => new(TypeInfo.RawType.kFloat, 0);

    /// <summary>The Papyrus bool type.</summary>
    public static PapyrusType Bool => new(TypeInfo.RawType.kBool, 0);

    /// <summary>The Papyrus string type.</summary>
    public static PapyrusType String => new(TypeInfo.RawType.kString, 0);

    /// <summary>
    /// Builds the type for a form of <paramref name="objectType"/>,
    /// such as <c>ObjectReference</c> for <see cref="FormType.Reference"/> or <c>Actor</c> for <see cref="FormType.ActorCharacter"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="objectType"/> is not a form type.</exception>
    public static PapyrusType Form(FormType objectType)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)objectType, nameof(objectType));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)objectType, (int)FormType.Max, nameof(objectType));
        return new PapyrusType(TypeInfo.RawType.kObject, (int)objectType);
    }

    /// <summary>Builds the type for an array of <paramref name="elementType"/>, such as <c>Int[]</c> or <c>Form[]</c>.</summary>
    /// <exception cref="NotSupportedException"><paramref name="elementType"/> is an array or None.</exception>
    public static PapyrusType MakeArrayType(PapyrusType elementType) => elementType.Raw switch
    {
        TypeInfo.RawType.kInt => new PapyrusType(TypeInfo.RawType.kIntArray, 0),
        TypeInfo.RawType.kFloat => new PapyrusType(TypeInfo.RawType.kFloatArray, 0),
        TypeInfo.RawType.kBool => new PapyrusType(TypeInfo.RawType.kBoolArray, 0),
        TypeInfo.RawType.kString => new PapyrusType(TypeInfo.RawType.kStringArray, 0),
        TypeInfo.RawType.kObject => new PapyrusType(TypeInfo.RawType.kObjectArray, elementType.ObjectTypeId),
        _ => throw new NotSupportedException($"Papyrus has no array of {elementType.Raw}.")
    };

    /// <summary>
    /// Gets the Papyrus type of <typeparamref name="T"/>, which is <c>int</c>, <c>float</c>, <c>bool</c>, <c>string</c>,
    /// a view that implements <see cref="IPapyrusObject"/>, such as <see cref="Actor"/> or <see cref="ReferenceAlias"/>, or an array of one of those.
    /// A nullable type maps to the type it wraps.
    /// </summary>
    /// <exception cref="TypeInitializationException">
    /// Papyrus has no such type, wrapping the <see cref="NotSupportedException"/> that identifies it.
    /// </exception>
    public static PapyrusType FromType<T>() => PapyrusMarshalling<T>.DeclaredParameterType;

    internal int GetReceiverTypeId(string parameterName) => Raw == TypeInfo.RawType.kObject
        ? ObjectTypeId
        : throw new ArgumentException($"A receiver is a form, a quest alias, or an active magic effect, so the receiver type must be an object type, not {Raw}.", parameterName);

    internal TypeInfo.RawType Raw { get; }

    /// <summary>The Papyrus type ID of the class an object type or an object array type declares. For a form class it equals the form type.</summary>
    internal int ObjectTypeId { get; }

    internal bool IsArray => Raw is TypeInfo.RawType.kIntArray or TypeInfo.RawType.kFloatArray or TypeInfo.RawType.kBoolArray or TypeInfo.RawType.kStringArray or TypeInfo.RawType.kObjectArray;
}
