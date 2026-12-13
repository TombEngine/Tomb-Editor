using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Guards the list of wad operations: every public static method of <see cref="WadActions"/> is either covered by a characterization
/// case or on an explicit skip list with its reason. A method that is added, removed or renamed fails this test until the lists are
/// reviewed, so a rewrite of the commands cannot drop an operation unnoticed.
/// </summary>
[TestClass]
public class WadActionsCoverageTests
{
    /// <summary>The operations with a characterization case, and the test methods that cover them.</summary>
    private static readonly Dictionary<string, string> s_covered = new()
    {
        [nameof(WadActions.ChangeSlot)] = "ChangeSlot_* (the dialog is skipped; Wad2.AssignNewId is the operation)",
        [nameof(WadActions.CopyObject)] = "CopyObject_BetweenWads_* and Add_CloneUnderANewId_WithinTheSameWad (no collision, so no dialog)",
        [nameof(WadActions.CreateFakeMesh)] = "CreateObject_Moveable",
        [nameof(WadActions.CreateObject)] = "CreateObject_* (the slot dialog is skipped; the object it adds is built the same way)",
        [nameof(WadActions.ConvertSelectedObjectLighting)] = "ConvertLighting_*",
        [nameof(WadActions.ConvertSelectedObjectUVMapping)] = "ConvertUvMapping_*",
        [nameof(WadActions.ConsolidateSelectedObjectTextures)] = "ConsolidateTextures_*",
        [nameof(WadActions.ConvertWad2ToTombEngine)] = "ConvertToTombEngine",
        [nameof(WadActions.DeleteObjects)] = "Delete_* (the confirmation is skipped; Wad2.Remove is the operation)",
        [nameof(WadActions.ExportAnimationToXml)] = "AnimationXml_ExportAndImport",
        [nameof(WadActions.ImportAnimationFromXml)] = "AnimationXml_ExportAndImport"
    };

    /// <summary>The operations without a characterization case, with the reason.</summary>
    private static readonly Dictionary<string, string> s_skipped = new()
    {
        [nameof(WadActions.LoadWad)] = "Reads the file through Wad2.ImportFromFile and then records the file in the recent list of the user settings (Properties.Settings.Default.Save); the load itself is covered by WadSaveReloadCharacterizationTests",
        [nameof(WadActions.LoadWadOpenFileDialog)] = "File picker",
        [nameof(WadActions.SaveWad)] = "Stamps the time, can open a file picker and records the file in the recent list of the user settings; the write itself is covered by WadSaveReloadCharacterizationTests",
        [nameof(WadActions.CreateNewWad)] = "Dialog (game version); the result is an empty Wad2 of that game version, with nothing to characterize",
        [nameof(WadActions.LoadReferenceLevel)] = "Loads a level project (prj2) as a reference for the preview and writes the configuration; it does not change wad data",
        [nameof(WadActions.UnloadReferenceLevel)] = "Clears the reference level and the configuration; it does not change wad data",
        [nameof(WadActions.ImportModelAsStaticMesh)] = "File picker and the import settings dialog; only the import step (WadMesh.ImportFromExternalModel) is covered, by ImportMesh_ObjFileAsStatic",
        [nameof(WadActions.EditObject)] = "Opens the static, animation or sprite sequence editor window",
        [nameof(WadActions.EditLuaProperties)] = "Opens the Lua properties window",
        [nameof(WadActions.EditSkeleton)] = "Opens the skeleton editor window (needs a rendering device)",
        [nameof(WadActions.ImportAnimationFromTrw)] = "Needs a TRW file written by Tomb Raider tools; there is no in-code way to build one that means anything",
        [nameof(WadActions.ImportAnimationFromModel)] = "Import settings dialog and an animation picker; the animation comes from an external 3D model",
        [nameof(WadActions.ExportMesh)] = "File picker and the export settings dialog; writes a 3D model file, not wad data",
        [nameof(WadActions.ImportMesh)] = "File picker and the import settings dialog; only the import step (WadMesh.ImportFromExternalModel) is covered, by ImportMesh_ObjFileAsStatic"
    };

    [TestMethod]
    public void EveryPublicWadActionIsCoveredOrSkippedWithAReason()
    {
        var actual = typeof(WadActions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name)
            .Distinct()
            .OrderBy(n => n, System.StringComparer.Ordinal)
            .ToList();

        var listed = s_covered.Keys.Concat(s_skipped.Keys).OrderBy(n => n, System.StringComparer.Ordinal).ToList();

        CollectionAssert.AreEqual(actual, listed,
            "The public methods of WadActions and the lists of this test differ. New or renamed operations need a characterization case or an entry with a reason.");
        Assert.AreEqual(0, s_covered.Keys.Intersect(s_skipped.Keys).Count(), "An operation is both covered and skipped.");
    }
}
