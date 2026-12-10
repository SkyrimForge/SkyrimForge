using System;
using System.Globalization;
using System.Text.Json.Serialization;

namespace SkyrimForge.Game;

/// <summary>The game's handle to a reference of type <typeparamref name="TReference"/>, which a reference's <c>Handle</c> returns.</summary>
/// <remarks>
/// A view such as <see cref="ObjectReference"/> contains the reference's address, and the game can free the reference during an await.
/// Read the reference's <c>Handle</c> before the await, and the handle's <c>Reference</c> or <c>ReferenceOrNull</c> after it.
/// Once the game frees the reference, the handle looks up no reference, including after the game assigns the reference's form ID to another form.
/// The game assigns the handle's slot in its table to later references, and a handle contains a 6-bit count of the slot's assignments,
/// so a handle whose slot is assigned 64 more times identifies another reference.
/// The type is not checked. Reading <c>Reference</c> throws for a reference of another type, and <c>ReferenceOrNull</c> returns null.
/// To store a reference beyond the running process, store its <see cref="FormId{TForm}"/>. System.Text.Json throws <see cref="NotSupportedException"/> for a handle.
/// </remarks>
[JsonConverter(typeof(ReferenceHandleJsonConverter))]
public readonly record struct ReferenceHandle<TReference> where TReference : struct, IObjectReference
{
    internal ReferenceHandle(uint value) => Value = value;

    /// <summary>The number the game identifies the reference by.</summary>
    internal uint Value { get; }

    /// <summary>Converts <paramref name="handle"/> to a handle to a reference of any type.</summary>
    public static implicit operator ReferenceHandle<ObjectReference>(ReferenceHandle<TReference> handle) => new(handle.Value);

    /// <summary>Converts <paramref name="handle"/> to a handle to a <typeparamref name="TReference"/> without checking the reference's type.</summary>
    public static explicit operator ReferenceHandle<TReference>(ReferenceHandle<ObjectReference> handle) => new(handle.Value);

    /// <summary>Returns the handle as eight hexadecimal digits.</summary>
    public override string ToString() => Value.ToString("X8", CultureInfo.InvariantCulture);
}
