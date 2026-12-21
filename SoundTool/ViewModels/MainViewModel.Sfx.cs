#nullable enable

using SoundTool.Sfx;
using System;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;
using TombLib.Wad;

namespace SoundTool.ViewModels;

public partial class MainViewModel
{
    private const string SfxFilter = "Tomb Raider 2/3 MAIN.SFX|*.sfx";

    public void BuildTr2() => BuildSfx(TRVersion.Game.TR2);

    public void BuildTr3() => BuildSfx(TRVersion.Game.TR3);

    /// <summary>Builds a MAIN.SFX file from the included sounds of the catalog, without asking the user: the work of Build MAIN.SFX after its dialogs.</summary>
    /// <param name="version">The game version: TR2 or TR3.</param>
    /// <param name="sampleFolder">The full path of the folder, with its subfolders, where the samples are found.</param>
    /// <param name="path">The full path of the file to write; an existing file is replaced.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentException">The game version does not read a MAIN.SFX file.</exception>
    /// <exception cref="InvalidOperationException">The catalog has no sounds.</exception>
    internal MainSfxBuild WriteSfx(TRVersion.Game version, string sampleFolder, string path)
    {
        RequireSounds("compile");

        return MainSfxFile.Write(CreateArchive().SoundInfos, version, sampleFolder, path);
    }

    /// <summary>Lists the sample files that an unpack of a MAIN.SFX file built from the catalog writes into a folder.</summary>
    /// <param name="folder">The full path of the folder.</param>
    /// <returns>The full paths of the sample files.</returns>
    /// <exception cref="InvalidDataException">The name of a sample points outside the folder.</exception>
    internal IReadOnlyList<string> GetSfxTargets(string folder)
        => MainSfxFile.ExtractionTargets(CreateArchive().SoundInfos, folder);

    /// <summary>Unpacks a MAIN.SFX file built from the catalog into sample files, without asking the user: the work of Unpack MAIN.SFX after its dialogs.</summary>
    /// <param name="sfxFile">The full path of the MAIN.SFX file.</param>
    /// <param name="folder">The full path of the folder that gets the samples; an existing sample file is replaced.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="InvalidOperationException">The catalog has no sounds.</exception>
    /// <exception cref="InvalidDataException">The file does not match the catalog, or the name of a sample points outside the folder.</exception>
    internal MainSfxExtraction ExtractSfx(string sfxFile, string folder)
    {
        RequireSounds("unpack");

        return MainSfxFile.Extract(CreateArchive().SoundInfos, sfxFile, folder);
    }

    private void BuildSfx(TRVersion.Game version)
    {
        if (Sounds.Count == 0)
        {
            Warn("No sounds present. Nothing to compile.");
            return;
        }

        var samplePath = _dialogs.SelectFolder("Choose the folder containing all samples", _settings.Current.LastMainSfxSamplePath);
        if (samplePath is null)
            return;

        var filename = _dialogs.SaveFile("Save MAIN.SFX", SfxFilter, _settings.Current.LastMainSfxPath);
        if (filename is null)
            return;

        Run(() => {
            var result = MainSfxFile.Write(CreateArchive().SoundInfos, version, samplePath, filename);

            _settings.Update(current => current with { LastMainSfxSamplePath = samplePath, LastMainSfxPath = filename });
            _messages.ShowInformation("MAIN.SFX compiled successfully." + (result.MissingSamples.Count > 0 ? "\nSome samples were not found and will not play in game." : string.Empty));
        });
    }

    public void Unpack()
    {
        if (Sounds.Count == 0)
        {
            Warn("No sounds present. Nothing to unpack.");
            return;
        }

        var filename = _dialogs.OpenFile("Choose MAIN.SFX", SfxFilter, _settings.Current.LastMainSfxPath);
        if (filename is null)
            return;

        var directory = _dialogs.SelectFolder("Choose the destination sample folder", _settings.Current.LastMainSfxSamplePath);
        if (directory is null)
            return;

        Run(() => {
            var result = MainSfxFile.Extract(CreateArchive().SoundInfos, filename, directory);
            _settings.Update(current => current with { LastMainSfxPath = filename, LastMainSfxSamplePath = directory });
            _messages.ShowInformation($"MAIN.SFX unpacked successfully.\nExtracted {result.Samples} samples in {result.Sounds} sound infos.");
        });
    }

    private void RequireSounds(string what)
    {
        if (Sounds.Count == 0)
            throw new InvalidOperationException("The catalog has no sounds, so there is nothing to " + what + ".");
    }
}
