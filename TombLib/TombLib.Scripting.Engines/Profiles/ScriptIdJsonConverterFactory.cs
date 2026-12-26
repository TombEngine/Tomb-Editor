using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using TombLib.Scripting.Building;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// The one JSON converter of the identifier types (<see cref="ScriptLanguageId"/>, <see cref="ScriptBuilderId"/>,
/// <see cref="ScriptEngineProfileId"/>, <see cref="ScriptIntegrationId"/> and <see cref="CatalogSourceId"/>): each is a JSON string.
/// </summary>
/// <remarks>
/// An empty or white-space string is not an identifier, so reading it throws a <see cref="JsonException"/> that names the type, which the
/// profile reader reports as an issue.
/// </remarks>
public sealed class ScriptIdJsonConverterFactory : JsonConverterFactory
{
	/// <inheritdoc/>
	public override bool CanConvert(Type typeToConvert)
	{
		return typeToConvert == typeof(ScriptLanguageId)
			|| typeToConvert == typeof(ScriptBuilderId)
			|| typeToConvert == typeof(ScriptEngineProfileId)
			|| typeToConvert == typeof(ScriptIntegrationId)
			|| typeToConvert == typeof(CatalogSourceId);
	}

	/// <inheritdoc/>
	public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
	{
		if (typeToConvert == typeof(ScriptLanguageId))
			return new IdConverter<ScriptLanguageId>(value => new(value), id => id.Value);

		if (typeToConvert == typeof(ScriptBuilderId))
			return new IdConverter<ScriptBuilderId>(value => new(value), id => id.Value);

		if (typeToConvert == typeof(ScriptEngineProfileId))
			return new IdConverter<ScriptEngineProfileId>(value => new(value), id => id.Value);

		if (typeToConvert == typeof(ScriptIntegrationId))
			return new IdConverter<ScriptIntegrationId>(value => new(value), id => id.Value);

		if (typeToConvert == typeof(CatalogSourceId))
			return new IdConverter<CatalogSourceId>(value => new(value), id => id.Value);

		return null;
	}

	private sealed class IdConverter<TId>(Func<string, TId> create, Func<TId, string> getValue) : JsonConverter<TId>
		where TId : class
	{
		public override TId? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
		{
			if (reader.TokenType != JsonTokenType.String)
				throw new JsonException($"A {typeof(TId).Name} must be a string.");

			try
			{
				return create(reader.GetString() ?? string.Empty);
			}
			catch (ArgumentException)
			{
				throw new JsonException($"A {typeof(TId).Name} must not be empty.");
			}
		}

		public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
			=> writer.WriteStringValue(getValue(value));
	}
}
