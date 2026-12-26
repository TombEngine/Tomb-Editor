using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>
/// The changes of the list of animations are undo steps like the edits of one animation: they put back the animations, all links to them by number and the selection, and the steps
/// before and after them stay right.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationListUndoTests
{
    [TestMethod]
    public void EveryChangeOfTheList_IsOneStep()
    {
        AnimationEditorInWindow.Run((editor, view, _) => UndoSteps.Check(editor, DescribeWhatTheListShows,
            () => editor.ListTools.AddAnimationCommand.Execute(null),
            () => Paste(editor, 1),
            () => Split(editor, view, 0, 2),
            () => Delete(editor, view, 1),
            () => Delete(editor, view, 0, 2),
            () => Cut(editor, 1)));
    }

    [TestMethod]
    public void EditsBeforeAndAfterAChangeOfTheList_StayRight()
    {
        AnimationEditorInWindow.Run((editor, view, _) => UndoSteps.Check(editor, DescribeWhatTheListShows,
            () => Edit(editor, 2, "Before"),
            () => editor.Parameters.NextAnimation = 1,
            () => Delete(editor, view, 0),
            () => Edit(editor, 1, "After"),
            () => editor.Parameters.EndFrame = 1,
            () => Split(editor, view, 0, 3),
            () => Edit(editor, 0, "First half"),
            () => Delete(editor, view, 2),
            () => Edit(editor, 1, "Last")));
    }

    [TestMethod]
    public void DeletingAllAnimations_IsOneStep()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            UndoSteps.Check(editor, DescribeWhatTheListShows,
                () => editor.Parameters.EndFrame = 2,
                () => Delete(editor, view, 0, 1, 2),
                () => editor.ListTools.AddAnimationCommand.Execute(null));

            Assert.AreEqual(1, editor.AnimationList.Animations.Count);
        });
    }

    [TestMethod]
    public void TheSelection_ComesBackWithTheList()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            Paste(editor, 1);
            Assert.AreEqual("3", Selected(editor));
            Delete(editor, view, 2, 0);
            string afterDeletion = Selected(editor);

            editor.UndoCommand.Execute(null);
            Assert.AreEqual("0 2", Selected(editor));
            Assert.AreEqual(2, editor.AnimationList.SelectedAnim?.Node.Index);

            editor.UndoCommand.Execute(null);
            Assert.AreEqual("1", Selected(editor));

            editor.RedoCommand.Execute(null);
            Assert.AreEqual("0 2", Selected(editor), "As it was when the step was undone.");

            editor.RedoCommand.Execute(null);
            Assert.AreEqual(afterDeletion, Selected(editor));
        });
    }

    [TestMethod]
    public void AnUndoStepOfTheList_ShowsAnAnimationThatTheFilterHides()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            Delete(editor, view, 0);
            editor.AnimationList.FilterText = "Jump";
            editor.UndoCommand.Execute(null);

            Assert.AreEqual(string.Empty, editor.AnimationList.FilterText);
            Assert.AreEqual(3, editor.AnimationList.Animations.Count);
            Assert.AreEqual(0, editor.AnimationList.SelectedAnim?.Node.Index);
        });
    }

    [TestMethod]
    public void WhatIsCut_StaysAsItWasWhenTheDeletionIsUndone()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            Cut(editor, 1);
            editor.UndoCommand.Execute(null);
            Edit(editor, 1, "Later");
            editor.ListTools.PasteAnimationCommand.Execute(null);

            Assert.AreEqual("Walk - Copy", editor.Editor.Animations[^1].WadAnimation.Name);
        });
    }

    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    public void ABatchImportWithMissingSlots_IsOneStep(string fillsSlots)
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            using var files = new AnimationFiles(1, 4, 6);

            UndoSteps.Check(editor, DescribeWhatTheListShows,
                () => Edit(editor, 1, "Before"),
                () => Import(editor, files.Folder, fillsSlots),
                () => Edit(editor, 1, "After"),
                () => Delete(editor, view, 0));

            Assert.AreEqual(fillsSlots == "Yes" ? 6 : 2, editor.Editor.Animations.Count);
        });
    }

    [TestMethod]
    public void TwoFilesForOneAnimation_AreUndoneAtOnce()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            using var files = new AnimationFiles(1);
            files.Write(1, "Second");

            UndoSteps.Check(editor, DescribeWhatTheListShows, () => editor.Files.ImportFolder(files.Folder));
        });
    }

    [TestMethod]
    public void ABatchImportWithoutFiles_IsNoStepAndNoChange()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            using var files = new AnimationFiles();

            editor.Files.ImportFolder(files.Folder);

            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
            Assert.IsFalse(editor.SaveCommand.CanExecute(null), "Nothing changed, so nothing is to save.");
        });
    }

    [TestMethod]
    public void DeletingTheSelectedAnimations_IsOneStepAfterTheQuestion()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            SelectRows(editor, view, 0, 2);

            UndoSteps.Check(editor, DescribeWhatTheListShows, () =>
            {
                using var answer = new MessageBoxAnswer("Yes");
                editor.ListTools.DeleteSelectedAnimationsCommand.Execute(null);
            });

            Assert.AreEqual(1, editor.AnimationList.Animations.Count);
        });
    }

    [TestMethod]
    public void AnUndoOfTheListAfterASave_IsAChangeToSave()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            Delete(editor, view, 1);
            editor.SaveCommand.Execute(null);
            Assert.IsFalse(editor.SaveCommand.CanExecute(null));

            editor.UndoCommand.Execute(null);
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
        });
    }

    [TestMethod]
    public void MoreStepsThanTheOptionsKeep_DropTheFirstOnes()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            int depth = editor.Configuration.AnimationEditor_UndoDepth;
            List<string> states = [];

            for (int i = 0; i < depth + 4; i++)
            {
                if (i % 5 == 1)
                    Paste(editor, 1);
                else if (i % 5 == 3)
                    Delete(editor, view, 0);
                else
                    Edit(editor, i % 3, "Edit " + i);

                states.Add(editor.Editor.Describe());
            }

            for (int i = 1; i <= depth; i++)
            {
                editor.UndoCommand.Execute(null);

                if (i < depth)
                    Assert.AreEqual(states[^(i + 1)], editor.Editor.Describe());
            }

            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
            Assert.AreEqual(states[3], editor.Editor.Describe());
        });
    }

    [TestMethod]
    public void AStepOfTheList_HoldsOnlyWhatTheListLost()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationNode[] before = [.. editor.Editor.Animations];

            Delete(editor, view, 0);
            editor.UndoCommand.Execute(null);

            CollectionAssert.AreEqual(before, editor.Editor.Animations, "The animations are the same objects, none is a copy.");
        });
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void AnyEditsInAnyOrder_AreUndoneAndDoneAgain(int seed)
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            var random = new Random(seed);

            UndoSteps.Check(editor, DescribeWhatTheListShows, [.. Enumerable.Range(0, 30).Select(number => (Action)(() => EditAtRandom(editor, view, random, number)))]);
        });
    }

    private static void EditAtRandom(AnimationEditorWindowViewModel editor, AnimationEditorWindow view, Random random, int number)
    {
        int count = editor.Editor.Animations.Count;
        int index = random.Next(count);

        switch (random.Next(8))
        {
            case 0:
                editor.ListTools.AddAnimationCommand.Execute(null);
                break;

            case 1:
                Paste(editor, index);
                break;

            case 2 when count > 2:
                Delete(editor, view, index);
                break;

            case 3 when count > 3:
                Delete(editor, view, index, (index + 1 + random.Next(count - 1)) % count);
                break;

            case 4 when editor.Editor.Animations.Any(static node => node.DirectXAnimation.KeyFrames.Count > 3):
                AnimationNode node = editor.Editor.Animations.First(static node => node.DirectXAnimation.KeyFrames.Count > 3);
                Split(editor, view, node.Index, 1 + random.Next(node.DirectXAnimation.KeyFrames.Count - 2));
                break;

            case 5:
                editor.Select(index);
                editor.Parameters.NextAnimation = (editor.Parameters.NextAnimation + 1.0 + random.Next(20)) % 40.0;
                break;

            case 6:
                editor.Select(index);
                editor.FrameTools.AddFrameCommand.Execute(null);
                break;

            default:
                Edit(editor, index, "Edit " + number);
                break;
        }
    }

    private static string DescribeWhatTheListShows(AnimationEditorWindowViewModel editor)
    {
        CollectionAssert.AreEqual(editor.Editor.Animations, editor.AnimationList.Animations.Select(static item => item.Node).ToList());
        Assert.AreSame(editor.Editor.CurrentAnim, editor.AnimationList.SelectedAnim?.Node);
        CollectionAssert.AreEqual(editor.AnimationList.Animations.Select(static item => "(" + item.Node.Index + ") " + item.Node.WadAnimation.Name).ToArray(), editor.AnimationList.Animations.Select(static item => item.Label).ToArray());

        return editor.Editor.Describe();
    }

    private static string Selected(AnimationEditorWindowViewModel editor)
        => string.Join(" ", editor.AnimationList.Selection.Shown.Select(static node => node.Index).Order());

    private static void Edit(AnimationEditorWindowViewModel editor, int index, string name)
    {
        editor.Select(index);
        editor.Parameters.AnimName = name;
        editor.ResetUndoCoalescing();
    }

    private static void Paste(AnimationEditorWindowViewModel editor, int index)
    {
        editor.Select(index);
        editor.ListTools.CopyAnimationCommand.Execute(null);
        editor.ListTools.PasteAnimationCommand.Execute(null);
    }

    private static void Split(AnimationEditorWindowViewModel editor, AnimationEditorWindow view, int index, int keyFrame)
    {
        editor.Select(index);
        InputWindow.Find<AnimationTrackBar>(view).First().Value = keyFrame;
        editor.ListTools.SplitAnimationCommand.Execute(null);
    }

    private static void Delete(AnimationEditorWindowViewModel editor, AnimationEditorWindow view, params int[] indexes)
    {
        SelectRows(editor, view, indexes);
        editor.ListTools.Delete(editor.AnimationList.Selection.Shown);
    }

    private static void SelectRows(AnimationEditorWindowViewModel editor, AnimationEditorWindow view, params int[] indexes)
    {
        ListBox list = InputWindow.Find<ListBox>(view).First(list => ReferenceEquals(list.ItemsSource, editor.AnimationList.Animations));

        editor.Select(indexes[0]);

        foreach (AnimListItem item in editor.AnimationList.Animations.Where(item => indexes.Contains(item.Node.Index) && !list.SelectedItems.Contains(item)).ToList())
            list.SelectedItems.Add(item);
    }

    private static void Cut(AnimationEditorWindowViewModel editor, int index)
    {
        editor.Select(index);

        using var answer = new MessageBoxAnswer("Yes");
        editor.ListTools.CutAnimationCommand.Execute(null);
    }

    private static void Import(AnimationEditorWindowViewModel editor, string folder, string fillsSlots)
    {
        using var answer = new MessageBoxAnswer(fillsSlots);
        editor.Files.ImportFolder(folder);
    }

    // A folder with animation files, as a batch export writes them.
    private sealed class AnimationFiles : IDisposable
    {
        public AnimationFiles(params int[] numbers)
        {
            foreach (int number in numbers)
                Write(number, "Imported " + number);
        }

        public string Folder { get; } = Directory.CreateTempSubdirectory("wadtool-animations-").FullName;

        public void Write(int number, string name)
            => Assert.IsTrue(WadAnimationFiles.WriteXml(
                WadFixture.Animation(name, frameRate: 2, state: 3, keyFrames: 5, boneCount: 4, nextAnimation: 2, nextFrame: 1),
                Path.Combine(Folder, WadAnimationFiles.GetExportName(number, name))));

        public void Dispose() => Directory.Delete(Folder, recursive: true);
    }
}
