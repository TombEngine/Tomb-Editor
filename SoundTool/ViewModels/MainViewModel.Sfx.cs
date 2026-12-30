#nullable enable

using SoundTool.Sfx;
using TombLib.LevelData;
using TombLib.Workbench.Commands;

namespace SoundTool.ViewModels;

public partial class MainViewModel
{
    private const string SfxFilter = "Tomb Raider 2/3 MAIN.SFX|*.sfx";

    public CommandEnd BuildTr2() => BuildSfx(TRVersion.Game.TR2);

    public CommandEnd BuildTr3() => BuildSfx(TRVersion.Game.TR3);

    private CommandEnd BuildSfx(TRVersion.Game version)
    {
        if (Sounds.Count == 0)
            return Refuse("No sounds present. Nothing to compile.");

        var samplePath = _dialogs.SelectFolder("Choose the folder containing all samples", _settings.Current.LastMainSfxSamplePath);
        if (samplePath is null)
            return CommandEnd.Cancelled;

        var filename = _dialogs.SaveFile("Save MAIN.SFX", SfxFilter, _settings.Current.LastMainSfxPath);
        if (filename is null)
            return CommandEnd.Cancelled;

        return Run(() => {
            var result = MainSfxFile.Write(CreateArchive().SoundInfos, version, samplePath, filename);

            _settings.Update(current => current with { LastMainSfxSamplePath = samplePath, LastMainSfxPath = filename });
            _messages.ShowInformation("MAIN.SFX compiled successfully." + (result.MissingSamples.Count > 0 ? "\nSome samples were not found or could not be read and will not play in game." : string.Empty));
        });
    }

    public CommandEnd Unpack()
    {
        if (Sounds.Count == 0)
            return Refuse("No sounds present. Nothing to unpack.");

        var filename = _dialogs.OpenFile("Choose MAIN.SFX", SfxFilter, _settings.Current.LastMainSfxPath);
        if (filename is null)
            return CommandEnd.Cancelled;

        var directory = _dialogs.SelectFolder("Choose the destination sample folder", _settings.Current.LastMainSfxSamplePath);
        if (directory is null)
            return CommandEnd.Cancelled;

        return Run(() => {
            var result = MainSfxFile.Extract(CreateArchive().SoundInfos, filename, directory);
            _settings.Update(current => current with { LastMainSfxPath = filename, LastMainSfxSamplePath = directory });
            _messages.ShowInformation($"MAIN.SFX unpacked successfully.\nExtracted {result.Samples} samples in {result.Sounds} sound infos.");
        });
    }
}
