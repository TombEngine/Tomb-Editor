using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TRNGScriptCompiler.LanguageService;
using NgDialect = TRNGScriptCompiler.LanguageService.ClassicScriptDialect;

namespace TombLib.Scripting.ClassicScript.Mnemonics;

/// <summary>
/// Serves the ClassicScript mnemonic constants (the constants of <c>scripter_constants.txt</c> and those of the plugin scripts)
/// from the environment of NG_Scripter.NET, as an immutable snapshot of the environment that was current at the call.
/// </summary>
/// <remarks>
/// The values, the hexadecimal form and the descriptions are those of the Script Catalog of the language service, so the providers
/// and the catalog never disagree. A catalog instance created without a source serves the default source of the application, which
/// <see cref="Reload()"/> and <see cref="Reload(string)"/> refresh after the plugin scripts changed.
/// </remarks>
public sealed class ClassicScriptMnemonicCatalogService
{
	private const string MnemonicCatalog = "mnemonicConstants";

	private static readonly ConditionalWeakTable<ClassicScriptEnvironment, ClassicScriptMnemonicCatalogSnapshot> s_trngSnapshots = new();
	private static readonly ConditionalWeakTable<ClassicScriptEnvironment, ClassicScriptMnemonicCatalogSnapshot> s_tr4Snapshots = new();

	private readonly ClassicScriptReferenceSource _source;
	private readonly NgDialect _dialect;

	private Regex? _cachedMnemonicRegex;
	private ClassicScriptMnemonicCatalogSnapshot? _cachedSnapshot;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptMnemonicCatalogService"/> class over the default reference source.
	/// </summary>
	public ClassicScriptMnemonicCatalogService()
		: this(ClassicScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptMnemonicCatalogService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	/// <param name="dialect">The dialect of the binding: plain TR4 script has the constants of its own language service, not the TRNG ones.</param>
	public ClassicScriptMnemonicCatalogService(ClassicScriptReferenceSource source, ClassicScriptDialect dialect = ClassicScriptDialect.Trng)
	{
		_source = source;
		_dialect = dialect == ClassicScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng;
	}

	/// <summary>
	/// Gets the version of the default reference source. Callers that cache derived data (for example highlighting rule sets) can
	/// invalidate that cache when the version changes.
	/// </summary>
	internal static int CurrentSnapshotVersion
	{
		get
		{
			// The environment is read on first use, which is the first version.
			_ = ClassicScriptReferenceSource.Default.Environment;

			return ClassicScriptReferenceSource.Default.Version;
		}
	}

	// A static callback for each dialect: the snapshot is read on completion and highlighting paths, where a closure would allocate on every access.
	private ClassicScriptMnemonicCatalogSnapshot Snapshot
	{
		get
		{
			if (_dialect == NgDialect.Tr4)
				return s_tr4Snapshots.GetValue(_source.Environment, static environment => CreateSnapshot(environment, NgDialect.Tr4));

			return s_trngSnapshots.GetValue(_source.Environment, static environment => CreateSnapshot(environment, NgDialect.Trng));
		}
	}

	/// <summary>
	/// Gets all known mnemonic flags.
	/// </summary>
	public IReadOnlyList<string> GetAllFlags() => Snapshot.AllFlags;

	/// <summary>
	/// Builds a word-boundary regex that matches any known mnemonic flag, with every flag name
	/// regex-escaped and the pattern compiled. The compiled pattern is cached and rebuilt only
	/// when the environment changes.
	/// </summary>
	internal Regex GetMnemonicRegex()
	{
		ClassicScriptMnemonicCatalogSnapshot snapshot = Snapshot;

		if (_cachedMnemonicRegex is null || !ReferenceEquals(_cachedSnapshot, snapshot))
		{
			_cachedMnemonicRegex = new Regex(@"\b(" + string.Join("|", snapshot.AllFlags.Select(Regex.Escape)) + @")\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
			_cachedSnapshot = snapshot;
		}

		return _cachedMnemonicRegex;
	}

	/// <summary>
	/// Returns whether the given name is a known mnemonic flag.
	/// </summary>
	public bool ContainsFlag(string? flag)
		=> !string.IsNullOrWhiteSpace(flag) && Snapshot.EntriesByFlag.ContainsKey(flag);

	/// <summary>
	/// Attempts to resolve a flag to its decimal value.
	/// </summary>
	public bool TryGetDecimalValue(string flag, out int decimalValue)
	{
		decimalValue = 0;

		if (!Snapshot.EntriesByFlag.TryGetValue(flag, out ClassicScriptMnemonicEntry entry))
			return false;

		return int.TryParse(entry.DecimalValue, out decimalValue);
	}

	/// <summary>
	/// Attempts to resolve a value to its flag name, optionally constraining the match to flags
	/// that start with the given prefix.
	/// </summary>
	public bool TryResolveFlagByValue(string value, bool isHexValue, string? prefix, out string flagName)
	{
		flagName = string.Empty;

		if (string.IsNullOrWhiteSpace(value))
			return false;

		foreach (ClassicScriptMnemonicEntry entry in Snapshot.Entries)
		{
			string candidateValue = isHexValue ? entry.HexValue : entry.DecimalValue;

			if (!candidateValue.Equals(value, StringComparison.OrdinalIgnoreCase))
				continue;

			if (!string.IsNullOrWhiteSpace(prefix)
				&& !entry.FlagName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			flagName = entry.FlagName;
			return true;
		}

		return false;
	}

	/// <summary>
	/// Attempts to get the description for a flag.
	/// </summary>
	public bool TryGetDescription(string flag, out string description)
	{
		description = string.Empty;

		if (!Snapshot.EntriesByFlag.TryGetValue(flag, out ClassicScriptMnemonicEntry entry))
			return false;

		description = entry.Description;
		return !string.IsNullOrWhiteSpace(description);
	}

	internal bool TryGetEntry(string flag, out ClassicScriptMnemonicEntry entry)
		=> Snapshot.EntriesByFlag.TryGetValue(flag, out entry);

	/// <summary>
	/// Attempts to extract the plugin syntax for a plugin-defined flag.
	/// </summary>
	public bool TryGetPluginSyntax(string key, out string syntax)
	{
		syntax = string.Empty;

		if (!Snapshot.EntriesByFlag.TryGetValue(key, out ClassicScriptMnemonicEntry entry) || !entry.IsPlugin)
			return false;

		string? extractedSyntax = ExtractSyntax(entry.Description);

		if (string.IsNullOrWhiteSpace(extractedSyntax))
			return false;

		syntax = extractedSyntax;
		return true;
	}

	/// <summary>
	/// Reads the environment of the source again.
	/// </summary>
	public void Reload()
		=> _source.Reload();

	/// <summary>
	/// Reads the environment again from the given plugin scripts directory, which only the default source takes: a service over the
	/// source of a binding reads the plugin folder of its binding, so it only reads its environment again.
	/// </summary>
	/// <param name="pluginScriptsDirectoryPath">The directory that contains the plugin scripts.</param>
	public void Reload(string pluginScriptsDirectoryPath)
	{
		if (ReferenceEquals(_source, ClassicScriptReferenceSource.Default))
			ClassicScriptReferenceSource.SetDefaultPluginDirectory(pluginScriptsDirectoryPath);
		else
			_source.Reload();
	}

	// The rows of the mnemonic catalog list the constants file, then the plugin constants, with the values as the catalog writes them.
	private static ClassicScriptMnemonicCatalogSnapshot CreateSnapshot(ClassicScriptEnvironment environment, NgDialect dialect)
	{
		ReferenceCatalog? catalog = new ClassicScriptLanguageService(dialect)
			.GetCatalogs(environment)
			.FirstOrDefault(candidate => candidate.Id == MnemonicCatalog);

		// A dialect whose language service has no mnemonic catalog has no mnemonic constants.
		if (catalog is null)
			return new ClassicScriptMnemonicCatalogSnapshot([], [], new Dictionary<string, ClassicScriptMnemonicEntry>(StringComparer.OrdinalIgnoreCase));

		int decimalColumn = GetColumnIndex(catalog, "decimal");
		int hexColumn = GetColumnIndex(catalog, "hex");
		int macroColumn = GetColumnIndex(catalog, "macro");
		int standardCount = environment.Reference.Constants.Count;

		var entries = new List<ClassicScriptMnemonicEntry>(catalog.Rows.Count);

		for (int i = 0; i < catalog.Rows.Count; i++)
		{
			ReferenceCatalogRow row = catalog.Rows[i];

			entries.Add(new ClassicScriptMnemonicEntry(
				row.Values[decimalColumn],
				row.Values[hexColumn],
				row.Values[macroColumn],
				row.Description ?? string.Empty,
				IsPlugin: i >= standardCount));
		}

		var entriesByFlag = new Dictionary<string, ClassicScriptMnemonicEntry>(StringComparer.OrdinalIgnoreCase);

		foreach (ClassicScriptMnemonicEntry entry in entries)
			entriesByFlag[entry.FlagName] = entry;

		return new ClassicScriptMnemonicCatalogSnapshot(entries, [.. entries.Select(entry => entry.FlagName)], entriesByFlag);
	}

	private static int GetColumnIndex(ReferenceCatalog catalog, string columnId)
	{
		for (int i = 0; i < catalog.Columns.Count; i++)
		{
			if (catalog.Columns[i].Id == columnId)
				return i;
		}

		throw new InvalidOperationException($"The catalog '{catalog.Id}' has no column '{columnId}'.");
	}

	private static string? ExtractSyntax(string description)
	{
		if (string.IsNullOrWhiteSpace(description))
			return null;

		string[] parts = Regex.Split(description, "syntax:", RegexOptions.IgnoreCase);

		if (parts.Length <= 1)
			return null;

		return parts[1].Replace("\r", string.Empty).Split('\n')[0].Trim();
	}
}

internal sealed class ClassicScriptMnemonicCatalogSnapshot(
	IReadOnlyList<ClassicScriptMnemonicEntry> entries,
	IReadOnlyList<string> allFlags,
	IReadOnlyDictionary<string, ClassicScriptMnemonicEntry> entriesByFlag)
{
	public IReadOnlyList<ClassicScriptMnemonicEntry> Entries { get; } = entries;

	public IReadOnlyList<string> AllFlags { get; } = allFlags;

	public IReadOnlyDictionary<string, ClassicScriptMnemonicEntry> EntriesByFlag { get; } = entriesByFlag;
}

internal readonly record struct ClassicScriptMnemonicEntry(
	string DecimalValue,
	string HexValue,
	string FlagName,
	string Description,
	bool IsPlugin);
