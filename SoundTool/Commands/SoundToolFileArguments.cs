#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace SoundTool.Commands;

/// <summary>The arguments of <c>catalog.new</c>.</summary>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the catalog.</param>
public sealed record NewCatalogArguments(
    [property: Description("Whether to drop the unsaved changes of the catalog. Without it the command is refused while the catalog has unsaved changes. Ask the user first: save the catalog with catalog.save or catalog.saveAs, or give this only after the user agreed to lose the changes.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>catalog.open</c>.</summary>
/// <param name="Path">The catalog to open.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the catalog that the file replaces.</param>
public sealed record OpenCatalogFileArguments(
    [property: Description("The full path of the catalog to open: an XML sound catalog (.xml), which becomes the file that catalog.save writes, or a legacy catalog (.txt) or compiled TRLE sound file (.sfx), which are imported as a catalog without a file until catalog.saveAs.")] string Path,
    [property: Description("Whether to drop the unsaved changes of the catalog that the file replaces. Without it the command is refused while the catalog has unsaved changes. Ask the user first: save the catalog, or give this only after the user agreed to lose the changes.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>catalog.saveAs</c>.</summary>
/// <param name="Path">The XML file to write.</param>
/// <param name="Overwrite">Whether to replace an existing file other than the file of the catalog.</param>
public sealed record SaveCatalogAsArguments(
    [property: Description("The full path of the XML sound catalog (.xml) to write, in a folder that exists. The catalog takes it as its file, so catalog.save writes it afterwards.")] string Path,
    [property: Description("Whether to replace an existing file that is not the file of the catalog. Without it such a file refuses the command.")] bool Overwrite = false);

/// <summary>The arguments of <c>reference.open</c>.</summary>
/// <param name="Path">The Tomb Editor project to load.</param>
public sealed record OpenReferenceArguments(
    [property: Description("The full path of the Tomb Editor project (.prj2) whose sound folders the preview of a sound and the check of the samples use. It replaces the reference project, and SoundTool loads it again at its next start.")] string Path);

/// <summary>What <c>reference.open</c> answers.</summary>
/// <param name="Path">The reference project.</param>
/// <param name="SampleFolderCount">The number of folders where the samples are found.</param>
/// <param name="SampleFolders">The first of those folders.</param>
public sealed record ReferenceResult(
    [property: Description("The full path of the reference project that is loaded.")] string Path,
    [property: Description("The number of folders, the subfolders included, where the reference project finds the samples of the sounds.")] int SampleFolderCount,
    [property: Description("The full paths of the first 50 of those folders, in the order they are searched; a sample is the file of that name in the first folder that has it. sampleFolderCount tells how many there are in all.")] IReadOnlyList<string> SampleFolders);

/// <summary>The arguments of <c>sfx.build</c>.</summary>
/// <param name="GameVersion">The game version of the file.</param>
/// <param name="SampleFolder">The folder of the samples.</param>
/// <param name="Path">The MAIN.SFX file to write.</param>
/// <param name="Overwrite">Whether to replace an existing file.</param>
public sealed record BuildSfxArguments(
    [property: Description("The game version that reads the file, which sets the format of the samples: TR2 or TR3.")] string GameVersion,
    [property: Description("The full path of the folder, with its subfolders, where the samples of the sounds are found.")] string SampleFolder,
    [property: Description("The full path of the MAIN.SFX file (.sfx) to write, in a folder that exists.")] string Path,
    [property: Description("Whether to replace an existing file. Without it an existing file refuses the command.")] bool Overwrite = false);

/// <summary>What <c>sfx.build</c> answers.</summary>
/// <param name="Path">The file that was written.</param>
/// <param name="GameVersion">The game version of the file.</param>
/// <param name="Sounds">The number of included sounds.</param>
/// <param name="Samples">The number of samples in the file.</param>
/// <param name="MissingSampleCount">The number of samples that were not found.</param>
/// <param name="MissingSamples">The first of the samples that were not found.</param>
public sealed record SfxBuildResult(
    [property: Description("The full path of the MAIN.SFX file that was written.")] string Path,
    [property: Description("The game version of the file: TR2 or TR3.")] string GameVersion,
    [property: Description("The number of sounds of the catalog that are included in MAIN.SFX (sound.setIncluded); the other sounds are not in the file.")] int Sounds,
    [property: Description("The number of samples in the file: every sample of every included sound, in the order of the ids of the sounds.")] int Samples,
    [property: Description("The number of samples that were not found in the sample folder; the file holds a silent sample for each. 0 when every sample was found.")] int MissingSampleCount,
    [property: Description("The file names of the first 50 samples that were not found, in the order of the file. Many of them usually mean a wrong sample folder.")] IReadOnlyList<string> MissingSamples);

/// <summary>The arguments of <c>sfx.extract</c>.</summary>
/// <param name="Path">The MAIN.SFX file to unpack.</param>
/// <param name="Folder">The folder that gets the samples.</param>
/// <param name="Overwrite">Whether to replace existing sample files.</param>
public sealed record ExtractSfxArguments(
    [property: Description("The full path of the MAIN.SFX file (.sfx) to unpack. It names no sample, so it must have been built from the open catalog: the included sounds and their samples, in the order of the ids, give the name of each sample.")] string Path,
    [property: Description("The full path of the folder, which must exist, that gets one .wav file for each sample of the included sounds.")] string Folder,
    [property: Description("Whether to replace sample files that the folder has already. Without it the command is refused when one of them exists, and nothing is written.")] bool Overwrite = false);

/// <summary>What <c>sfx.extract</c> answers.</summary>
/// <param name="Folder">The folder that got the samples.</param>
/// <param name="Sounds">The number of sounds whose samples were read.</param>
/// <param name="Samples">The number of sample files that were written.</param>
public sealed record SfxExtractResult(
    [property: Description("The full path of the folder that got the samples.")] string Folder,
    [property: Description("The number of included sounds whose samples were read from the file.")] int Sounds,
    [property: Description("The number of sample files that were written; a sample that the build did not find comes back as a silent sample.")] int Samples);
