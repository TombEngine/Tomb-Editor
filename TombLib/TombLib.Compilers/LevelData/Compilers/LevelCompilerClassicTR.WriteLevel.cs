#nullable enable

using System;

namespace TombLib.LevelData.Compilers;

public sealed partial class LevelCompilerClassicTR
{
    // The one place that chooses the writer. TRX reads the level file of its game, with its own data behind it.
    private void WriteLevel(string? ngVersion)
    {
        switch (_level.Settings.GameVersion)
        {
            case TRVersion.Game.TR1 or TRVersion.Game.TR1X:
                WriteLevelTr1();
                break;
            case TRVersion.Game.TR2 or TRVersion.Game.TR2X:
                WriteLevelTr2();
                break;
            case TRVersion.Game.TR3 or TRVersion.Game.TR3X:
                WriteLevelTr3();
                break;
            case TRVersion.Game.TR4:
                WriteLevelTr4();
                break;
            case TRVersion.Game.TRNG or TRVersion.Game.TRNGCE:
                WriteLevelTr4(ngVersion);
                break;
            case TRVersion.Game.TR5:
                WriteLevelTr5();
                break;
            default:
                throw new NotImplementedException("The selected game engine is not supported yet");
        }

        if (_format.HasTrxData)
            WriteTrxData();
    }
}
