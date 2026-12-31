using System.Text.Json.Serialization;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// The source-generated JSON serialization of <see cref="TrprojFile"/>: camel case names, indented, no <see langword="null"/> values, and a file with a member that the
/// format does not have is rejected instead of read with the member ignored.
/// </summary>
[JsonSourceGenerationOptions(
	WriteIndented = true,
	PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
	DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(TrprojFile))]
internal sealed partial class TrprojJsonContext : JsonSerializerContext
{ }
