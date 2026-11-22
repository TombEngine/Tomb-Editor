using System.Text.Json;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Names a source of Script Catalog data for an engine: mnemonics, command lists, sound and slot indices.
/// </summary>
/// <remarks>
/// <para>
/// The catalog component is generic and data-driven; a source says which reader produces one catalog of the engine.
/// Engine data such as slot and sound indices belongs to the engine, not to a language.
/// </para>
/// <para>
/// The source reader owns and validates its <paramref name="Options"/>, as a language owns the options of a binding. A
/// reader that loads files names the folder there (for example a <c>dataFolder</c> option, relative to the
/// <see cref="Resources.ScriptResourceArea.Resources"/> area); a reader that needs no files, such as the one over the
/// public reference catalog of the ClassicScript language service, has no options at all.
/// </para>
/// </remarks>
/// <param name="SourceId">The identifier of the source reader that turns the data into catalog rows.</param>
/// <param name="Language">The language the catalog belongs to, which groups it in the catalog list, or <see langword="null"/> for none.</param>
/// <param name="Options">The options of the source reader, or <see langword="null"/> when it has none.</param>
public sealed record CatalogSource(CatalogSourceId SourceId, ScriptLanguageId? Language = null, JsonElement? Options = null);
