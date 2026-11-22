using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Names a source of Script Catalog data for an engine: mnemonics, command lists, sound and slot indices.
/// </summary>
/// <remarks>
/// The catalog component is generic and data-driven; a source says where one catalog of the engine comes from. Engine
/// data such as slot and sound indices belongs to the engine, not to a language.
/// </remarks>
/// <param name="SourceId">The identifier of the source reader that turns the data into catalog rows.</param>
/// <param name="DataFolder">The folder that holds the data, relative to the <see cref="Resources.ScriptResourceArea.Resources"/> area.</param>
/// <param name="Language">The language the catalog belongs to, which groups it in the catalog list, or <see langword="null"/> for none.</param>
public sealed record CatalogSource(CatalogSourceId SourceId, string DataFolder, ScriptLanguageId? Language = null);
