#nullable enable

using System;
using System.IO;

namespace TombLib.LevelData.Compilers;

public sealed partial class LevelCompilerClassicTR
{
    // The one place that chooses the writer. TRX reads the level file of its game, with its own data behind it.
    private void WriteLevel(Stream stream, string? ngVersion)
    {
        switch (_level.Settings.GameVersion)
        {
            case TRVersion.Game.TR1 or TRVersion.Game.TR1X:
                WriteLevelTr1(stream);
                break;
            case TRVersion.Game.TR2 or TRVersion.Game.TR2X:
                WriteLevelTr2(stream);
                break;
            case TRVersion.Game.TR3 or TRVersion.Game.TR3X:
                WriteLevelTr3(stream);
                break;
            case TRVersion.Game.TR4:
                WriteLevelTr4(stream);
                break;
            case TRVersion.Game.TRNG or TRVersion.Game.TRNGCE:
                WriteLevelTr4(stream, ngVersion);
                break;
            case TRVersion.Game.TR5:
                WriteLevelTr5(stream);
                break;
            default:
                throw new NotImplementedException("The selected game engine is not supported yet");
        }

        if (_format.HasTrxData)
            WriteTrxData(stream);
    }
}
