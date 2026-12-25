#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.IO;

/// <summary>Converts a TR4 or TRNG project with its wads to new files for TombEngine beside it.</summary>
public static class TombEngineConverter
{
    /// <summary>The wad of TombEngine that comes with the editor, with the objects that a converted project gets from there.</summary>
    public static readonly string ReferenceWadPath = Path.Combine(DefaultPaths.ProgramDirectory, "Assets", "Wads", "TombEngine.wad2");

    /// <summary>Converts a project.</summary>
    /// <param name="fileName">The path of the project, a .prj or a .prj2 file.</param>
    /// <param name="progressReporter">Is told each step, and what could not be converted.</param>
    /// <param name="cancelToken">Stops the conversion.</param>
    /// <returns>The path of the new project, or an empty string if there is no such file.</returns>
    /// <exception cref="Exception">The project could not be converted; the reason has been reported.</exception>
    public static string Start(string fileName, IProgressReporter progressReporter, CancellationToken cancelToken)
    {
        if (!File.Exists(fileName))
        {
            progressReporter.ReportWarn("The specified project doesn't exist.");
            return string.Empty;
        }

        progressReporter.ReportInfo("TombEngine Project Converter");
        progressReporter.ReportInfo(" ");

        string newProject = ConvertProject(fileName, progressReporter, cancelToken);

        if (string.IsNullOrEmpty(newProject))
            throw new Exception("There was an error while converting your project.");

        progressReporter.ReportInfo(" ");
        progressReporter.ReportInfo("Project was converted successfully!");
        progressReporter.ReportInfo("Notes about the conversion:");
        progressReporter.ReportInfo(" ");
        progressReporter.ReportInfo("   - Enemies now have MESHSWAP slots (e.g., BADDY2 -> MESHSWAP_BADDY2), use WadTool for remapping these slots.");
        progressReporter.ReportInfo("   - Some slots are not supported and were added as ANIMATING above 16.");
        progressReporter.ReportInfo("   - TEN uses different slots for every sprite (fire, smoke). They were added from a reference Wad2.");
        progressReporter.ReportInfo("   - Soundmap has been updated to the TombEngine map. Sounds are converted from their legacy counterparts automatically");
        progressReporter.ReportInfo("   - TRNG triggers are not supported and won't be compiled.");
        progressReporter.ReportInfo("   - TEN requires new LARA object which was copied from reference Wad2.");
        progressReporter.ReportInfo("   - Weapon anims and holsters objects have changed and were also converted.");

        return newProject;
    }

    private static string ConvertProject(string source, IProgressReporter progressReporter, CancellationToken cancelToken)
    {
        try
        {
            Wad2 referenceWad = Wad2Loader.LoadFromFile(ReferenceWadPath, true);

            if (LoadLevel(source, progressReporter, cancelToken) is not { } level)
                return string.Empty;

            var slots = new TombEngineSlotMap();

            ConvertWads(level, source, new TombEngineWadConversion(level.Settings.GameVersion, referenceWad, slots, progressReporter, cancelToken), progressReporter);

            // The new Lua names of the objects come from the names of their slots in the new engine.
            level.Settings.GameVersion = TRVersion.Game.TombEngine;
            new TombEngineObjectConversion(level, slots, progressReporter, cancelToken).Convert();

            level.Settings.ConvertLevelExtension();

            string newPath = PathBeside(source, source, ".prj2");
            Prj2Writer.SaveToPrj2(newPath, level);

            return newPath;
        }
        catch (Exception ex)
        {
            progressReporter.ReportWarn(ex.Message);
            return string.Empty;
        }
    }

    private static Level? LoadLevel(string source, IProgressReporter progressReporter, CancellationToken cancelToken)
    {
        Level? level = Path.GetExtension(source).ToLower() == ".prj"
            ? PrjLoader.LoadFromPrj(source, string.Empty, true, false, null, cancelToken)
            : Prj2Loader.LoadFromPrj2(source, null!, cancelToken, new Prj2Loader.Settings());

        if (level is null)
        {
            progressReporter.ReportWarn("Error while loading level.");
            return null;
        }

        if (level.Settings.GameVersion.Native() is not TRVersion.Game.TR4)
        {
            if (level.Settings.GameVersion == TRVersion.Game.TombEngine)
                progressReporter.ReportWarn("You are trying to convert a project which is already TEN project.");
            else
                progressReporter.ReportWarn("Only TR4, TRNG and TRNG Community Edition projects can be converted to TEN at this time.");

            return null;
        }

        // The new files hold only what was read, so they open without a warning of their own.
        if (level.HasDamagedData)
            progressReporter.ReportWarn("Parts of this project are damaged and could not be read. They will be missing from the converted project.");

        if (level.RepairMessage is not null)
            progressReporter.ReportWarn(level.RepairMessage);

        return level;
    }

    private static void ConvertWads(Level level, string source, TombEngineWadConversion conversion, IProgressReporter progressReporter)
    {
        var newWads = new List<ReferencedWad>();

        foreach (ReferencedWad wadRef in level.Settings.Wads)
        {
            Wad2 newWad = conversion.Convert(wadRef.Wad);
            newWad.UserNotes = "Autoconverted from " + Path.GetFileName(source);

            string newPath = PathBeside(source, wadRef.Path, ".wad2");
            progressReporter.ReportInfo("Saving " + wadRef.Path + " to " + newPath);
            Wad2Writer.SaveToFile(newWad, newPath);

            newWads.Add(new ReferencedWad(level.Settings, level.Settings.MakeRelative(newPath, VariableType.LevelDirectory)));
        }

        level.Settings.Wads.Clear();
        level.Settings.Wads.AddRange(newWads);
    }

    // All new files go into the folder of the project.
    private static string PathBeside(string source, string file, string extension)
        => Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, Path.GetFileNameWithoutExtension(file) + "_TombEngine" + extension);
}
