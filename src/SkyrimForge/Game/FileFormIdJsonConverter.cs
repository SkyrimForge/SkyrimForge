using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkyrimForge.Game;

internal sealed class FileFormIdJsonConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(FileFormId<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert.GetGenericArguments()))!;

    private sealed class Converter<TForm> : JsonConverter<FileFormId<TForm>> where TForm : struct, IForm
    {
        public override FileFormId<TForm> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => Parse(reader.GetString());

        public override void Write(Utf8JsonWriter writer, FileFormId<TForm> value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());

        public override FileFormId<TForm> ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => Parse(reader.GetString());

        public override void WriteAsPropertyName(Utf8JsonWriter writer, FileFormId<TForm> value, JsonSerializerOptions options) => writer.WritePropertyName(value.ToString());

        private static FileFormId<TForm> Parse(string? text) =>
            FileFormId<TForm>.TryParse(text, out FileFormId<TForm> id) ? id : throw new JsonException(FileFormId<TForm>.CreateParseErrorMessage(text));
    }
}
