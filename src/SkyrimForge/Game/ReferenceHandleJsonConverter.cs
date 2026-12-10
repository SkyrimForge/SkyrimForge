using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkyrimForge.Game;

// A handle is valid only while the game runs, so reading or writing one as JSON throws, and the message names the type to store instead.
internal sealed class ReferenceHandleJsonConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ReferenceHandle<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("A ReferenceHandle is valid only while the game runs, so it is not stored as JSON. Store the reference's FormId instead.");
}
