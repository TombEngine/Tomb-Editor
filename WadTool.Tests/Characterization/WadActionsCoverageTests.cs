using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Guards the list of wad operations: every public static method of <see cref="WadActions"/> and every public method of
/// <see cref="AnimationEditor"/> is in exactly one list: it runs in a characterization case, a case runs only the Wad2 call that sits
/// under it (the method itself needs a dialog), or it is skipped with its reason. A method that is added, removed or renamed fails
/// the guard until the lists are reviewed, so a rewrite of the commands or of the undo handling cannot drop an operation unnoticed.
/// </summary>
/// <remarks>
/// Known out of scope: the editor forms (the windows and view models of the animation, skeleton, static, sprite sequence, mesh, Lua
/// properties and slot dialogs, and the main window). They need a window or a rendering device, and nothing guards their members.
/// </remarks>
[TestClass]
public class WadActionsCoverageTests
{
    /// <summary>The operations whose real method a characterization case runs, with the test methods that run it.</summary>
    private static readonly Dictionary<string, string[]> s_runsTheAction = new()
    {
        [nameof(WadActions.CopyObject)] =
        [
            nameof(WadOperationCharacterizationTests.CopyObject_BetweenWads_NoCollision),
            nameof(WadOperationCharacterizationTests.CopyObject_BetweenWads_WithAutoConsolidate),
            nameof(WadOperationCharacterizationTests.CopyObject_LeavesTheSourceUntouched)
        ],
        [nameof(WadActions.CreateFakeMesh)] = [nameof(WadOperationCharacterizationTests.CreateObject_Moveable)],
        [nameof(WadActions.ConvertSelectedObjectLighting)] =
        [
            nameof(WadOperationCharacterizationTests.ConvertLighting_ToVertexColors),
            nameof(WadOperationCharacterizationTests.ConvertLighting_ToNormals)
        ],
        [nameof(WadActions.ConvertSelectedObjectUVMapping)] =
        [
            nameof(WadOperationCharacterizationTests.ConvertUvMapping_ToUvMapped),
            nameof(WadOperationCharacterizationTests.ConvertUvMapping_ToTiled)
        ],
        [nameof(WadActions.ConsolidateSelectedObjectTextures)] =
        [
            nameof(WadOperationCharacterizationTests.ConsolidateTextures_SelectedObjects),
            nameof(WadOperationCharacterizationTests.ConsolidateTextures_WithNothingSelectedChangesNothing)
        ],
        [nameof(WadActions.ConvertWad2ToTombEngine)] =
        [
            nameof(WadOperationCharacterizationTests.ConvertToTombEngine),
            nameof(WadOperationCharacterizationTests.ConvertToTombEngine_SourceWadAfterwards)
        ],
        [nameof(WadActions.ExportAnimationToXml)] = [nameof(WadOperationCharacterizationTests.AnimationXml_ExportAndImport)],
        [nameof(WadActions.ImportAnimationFromXml)] = [nameof(WadOperationCharacterizationTests.AnimationXml_ExportAndImport)]
    };

    /// <summary>The operations that need a dialog: a case runs only the Wad2 call that does the work after the dialog.</summary>
    private static readonly Dictionary<string, (string Reason, string[] Tests)> s_runsOnlyTheWad2Call = new()
    {
        [nameof(WadActions.ChangeSlot)] =
        (
            "Asks for the new slot in a dialog (SelectSlotWindowViewModel, shown through DialogHost) and has no seam for a test. Case: Wad2.AssignNewId",
            [
                nameof(WadOperationCharacterizationTests.ChangeSlot_Moveable),
                nameof(WadOperationCharacterizationTests.ChangeSlot_Static),
                nameof(WadOperationCharacterizationTests.ChangeSlot_SpriteSequence),
                nameof(WadOperationCharacterizationTests.ChangeSlot_ToAnOccupiedSlotThrowsAndChangesNothing)
            ]
        ),
        [nameof(WadActions.CreateObject)] =
        (
            "Asks for the slot in a dialog (SelectSlotWindowViewModel) and has no seam for a test. Case: Wad2.Add of a moveable with a Root bone, a static, a sprite sequence",
            [
                nameof(WadOperationCharacterizationTests.CreateObject_Moveable),
                nameof(WadOperationCharacterizationTests.CreateObject_StaticAndSpriteSequence)
            ]
        ),
        [nameof(WadActions.DeleteObjects)] =
        (
            "Asks for a confirmation with UserDialogs.Show (a message box) and has no seam for a test. Case: Wad2.Remove",
            [
                nameof(WadOperationCharacterizationTests.Delete_Moveable),
                nameof(WadOperationCharacterizationTests.Delete_OneOfEveryKind)
            ]
        ),
        [nameof(WadActions.ImportModelAsStaticMesh)] =
        (
            "File picker and the import settings dialog. Case: WadMesh.ImportFromExternalModel and the static that the operation builds from the mesh",
            [nameof(WadOperationCharacterizationTests.ImportMesh_ObjFileAsStatic)]
        ),
        [nameof(WadActions.ImportMesh)] =
        (
            "File picker and the import settings dialog. Case: WadMesh.ImportFromExternalModel",
            [nameof(WadOperationCharacterizationTests.ImportMesh_ObjFileAsStatic)]
        ),
        [nameof(WadActions.SaveWad)] =
        (
            "Stamps the time, can open a file picker and records the file in the recent list of the user settings (Properties.Settings.Default.Save). Case: Wad2Writer.SaveToFile",
            [nameof(WadSaveReloadCharacterizationTests.Fixture_RoundTripIsLossless)]
        ),
        [nameof(WadActions.LoadWad)] =
        (
            "Records the file in the recent list of the user settings (Properties.Settings.Default.Save) and reports through message boxes. Case: Wad2Loader.LoadFromFile",
            [nameof(WadSaveReloadCharacterizationTests.Fixture_RoundTripIsLossless)]
        )
    };

    /// <summary>The operations without a characterization case, with the reason.</summary>
    private static readonly Dictionary<string, string> s_skipped = new()
    {
        [nameof(WadActions.LoadWadOpenFileDialog)] = "File picker",
        [nameof(WadActions.CreateNewWad)] = "Dialog (game version); the result is an empty Wad2 of that game version, with nothing to characterize",
        [nameof(WadActions.LoadReferenceLevel)] = "Loads a level project (prj2) as a reference for the preview and writes the configuration; it does not change wad data",
        [nameof(WadActions.UnloadReferenceLevel)] = "Clears the reference level and the configuration; it does not change wad data",
        [nameof(WadActions.EditObject)] = "Opens the static, animation or sprite sequence editor window",
        [nameof(WadActions.EditLuaProperties)] = "Opens the Lua properties window",
        [nameof(WadActions.EditSkeleton)] = "Opens the skeleton editor window (needs a rendering device)",
        [nameof(WadActions.ImportAnimationFromTrw)] = "Needs a TRW file written by Tomb Raider tools; there is no in-code way to build one that means anything",
        [nameof(WadActions.ImportAnimationFromModel)] = "Import settings dialog and an animation picker; the animation comes from an external 3D model",
        [nameof(WadActions.ExportMesh)] = "File picker and the export settings dialog; writes a 3D model file, not wad data"
    };

    /// <summary>The public methods of the animation editor model that a case runs.</summary>
    private static readonly Dictionary<string, string[]> s_animationEditorCovered = new()
    {
        [nameof(AnimationEditor.GetRealNumberOfFrames)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_FrameCountsAndIntegrityCheck)],
        [nameof(AnimationEditor.GetRealFrameNumber)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_FrameCountsAndIntegrityCheck)],
        [nameof(AnimationEditor.GetSavedAnimation)] =
        [
            nameof(WadOperationCharacterizationTests.AnimationEditor_OpenAndSaveWithoutAnEdit),
            nameof(WadOperationCharacterizationTests.AnimationEditor_TransformOneFrame)
        ],
        [nameof(AnimationEditor.CheckAnimationIntegrity)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_FrameCountsAndIntegrityCheck)],
        [nameof(AnimationEditor.SaveChanges)] =
        [
            nameof(WadOperationCharacterizationTests.AnimationEditor_OpenAndSaveWithoutAnEdit),
            nameof(WadSaveReloadCharacterizationTests.AfterAnimationEditorSave_RoundTripIsLossless)
        ],
        [nameof(AnimationEditor.UpdateTransform)] =
        [
            nameof(WadOperationCharacterizationTests.AnimationEditor_TransformOneFrame),
            nameof(WadOperationCharacterizationTests.AnimationEditor_TransformSelectionSmooth),
            nameof(WadOperationCharacterizationTests.AnimationEditor_TransformSelectionWithAQuaternion)
        ],
        [nameof(AnimationEditor.ReplaceAnimCommands)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_ReplaceAnimCommandsChangesNothing)]
    };

    /// <summary>The public methods of the animation editor model without a case, with the reason. None at the moment.</summary>
    private static readonly Dictionary<string, string> s_animationEditorSkipped = [];

    [TestMethod]
    public void EveryPublicWadActionIsInExactlyOneList()
    {
        AssertEveryMethodIsListed(
            PublicMethodNames(typeof(WadActions), BindingFlags.Static),
            s_runsTheAction.Keys,
            s_runsOnlyTheWad2Call.Keys,
            s_skipped.Keys);
    }

    [TestMethod]
    public void EveryPublicAnimationEditorMethodIsInExactlyOneList()
    {
        AssertEveryMethodIsListed(
            PublicMethodNames(typeof(AnimationEditor), BindingFlags.Instance | BindingFlags.Static),
            s_animationEditorCovered.Keys,
            s_animationEditorSkipped.Keys);
    }


    [TestMethod]
    public void ThereAreNoGoldensOfCasesThatDoNotExist()
    {
        // The golden of a case is named like its test method.
        var cases = new[] { typeof(WadOperationCharacterizationTests), typeof(WadSaveReloadCharacterizationTests), typeof(WadTextDumpTests) }
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<TestMethodAttribute>() is not null)
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);

        List<string> orphans = Directory.Exists(WadGoldens.Folder)
            ? Directory.GetFiles(WadGoldens.Folder, "*.txt").Select(path => Path.GetFileNameWithoutExtension(path)).Where(name => !cases.Contains(name)).OrderBy(name => name, StringComparer.Ordinal).ToList()
            : [];

        CollectionAssert.AreEqual(Array.Empty<string>(), orphans, "These golden files belong to no case. Delete them.");
    }
    [TestMethod]
    public void EveryNamedCaseExists()
    {
        // nameof() already fails the build for a renamed or removed test; this keeps the lists honest about empty cases and reasons.
        foreach (var (name, tests) in s_runsTheAction.Concat(s_animationEditorCovered))
            Assert.IsTrue(tests.Length > 0, name + " has no case.");

        foreach (var (name, entry) in s_runsOnlyTheWad2Call)
        {
            Assert.IsTrue(entry.Tests.Length > 0, name + " has no case.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Reason), name + " has no reason.");
        }

        foreach (var (name, reason) in s_skipped.Concat(s_animationEditorSkipped))
            Assert.IsFalse(string.IsNullOrWhiteSpace(reason), name + " has no reason.");
    }

    private static List<string> PublicMethodNames(Type type, BindingFlags kind)
        => type
            .GetMethods(BindingFlags.Public | kind | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name)
            .Distinct()
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

    private static void AssertEveryMethodIsListed(List<string> actual, params IEnumerable<string>[] lists)
    {
        var listed = lists.SelectMany(l => l).OrderBy(n => n, StringComparer.Ordinal).ToList();

        CollectionAssert.AreEqual(actual, listed,
            "The public methods and the lists of this test differ (a method that is in two lists shows twice). New or renamed operations need a characterization case or an entry with a reason.");
    }
}
