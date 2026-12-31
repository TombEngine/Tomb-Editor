using System;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// An engine package that a source offers: a zip file with the files of an engine (an <c>Engine</c> folder, and the folders that go beside it). The IDE does not look inside
/// the package for anything but the manifest (<see cref="PackageFiles.ManifestEntryName"/>).
/// </summary>
public sealed record EnginePackage
{
	/// <summary>The id of the engine that the package installs.</summary>
	public required string Engine { get; init; }

	/// <summary>The version of the engine in the package, or <see langword="null"/> when the source does not say (read it with <see cref="PackageVersionReader"/>).</summary>
	public Version? Version { get; init; }

	/// <summary>The SHA-256 hash of the package file as 64 lowercase hexadecimal digits, or <see langword="null"/> when the source has none to check against.</summary>
	public string? Sha256 { get; init; }

	/// <summary>The "About this engine" text in Markdown, or <see langword="null"/> when the package has none.</summary>
	public string? AboutMarkdown { get; init; }

	/// <summary>The size of the package file in bytes when the source says it (a remote source does, so that the page can show the size of the download), or <see langword="null"/>.</summary>
	public long? SizeBytes { get; init; }

	/// <summary>The zip file on this computer.</summary>
	public required string FilePath { get; init; }

	/// <summary>The name of the source that offered the package, for the user interface.</summary>
	public required string SourceName { get; init; }
}

/// <summary>
/// The names of the files that a package holds besides the files of the engine.
/// </summary>
public static class PackageFiles
{
	/// <summary>The manifest of a package, at the root of the zip file. It holds the id of the engine, its version and the "About this engine" text.</summary>
	public const string ManifestEntryName = "engine.json";

	/// <summary>The index of a folder of packages, which names the hash of each of them.</summary>
	public const string IndexFileName = "packages.json";
}
