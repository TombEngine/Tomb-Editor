#nullable enable

using SoundTool.Sfx;
using TombLib.LevelData;

namespace SoundTool.ViewModels;

public partial class MainViewModel
{
    private const string SfxFilter = "Tomb Raider 2/3 MAIN.SFX|*.sfx";

    public void BuildTr2() => BuildSfx(TRVersion.Game.TR2);

    public void BuildTr3() => BuildSfx(TRVersion.Game.TR3);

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
}
