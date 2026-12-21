using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Guards the list of the operations of the animation editor model: every public method of <see cref="AnimationEditor"/> is in exactly one
/// list: it runs in a characterization case, or it is skipped with its reason. A method that is added, removed or renamed fails the guard
/// until the lists are reviewed. The operations of the main window run in the characterization cases through <c>WadToolShell</c> and the
/// services of <c>WadTool/Operations</c>, with the prompts of a test.
/// </summary>
/// <remarks>
/// Known out of scope: the editor forms (the windows and view models of the animation, skeleton, static, sprite sequence, mesh, Lua
/// properties and slot dialogs, and the main window). They need a window or a rendering device, and nothing guards their members.
/// </remarks>
[TestClass]
public class CharacterizationCoverageTests
{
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
        [nameof(AnimationEditor.ReplaceAnimCommands)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_ReplaceAnimCommands)],
        [nameof(AnimationEditor.AnimationChanged)] = [nameof(WadOperationCharacterizationTests.AnimationEditor_ReplaceAnimCommands)]
    };

    /// <summary>The public methods of the animation editor model without a case, with the reason.</summary>
    private static readonly Dictionary<string, string> s_animationEditorSkipped = new()
    {
        [nameof(AnimationEditor.PlaybackToggled)] = "Tells the parts of the editor that the playback started or stopped; it does not change wad data"
    };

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
        foreach (var (name, tests) in s_animationEditorCovered)
            Assert.IsTrue(tests.Length > 0, name + " has no case.");

        foreach (var (name, reason) in s_animationEditorSkipped)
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
