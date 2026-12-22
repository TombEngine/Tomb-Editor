using System;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>
/// Closing the skeleton editor: an unbalanced bone tree is saved when the user agrees to it, and the editor stays open, with the wad as it was, when the user cancels.
/// Closing it with an edit that is not saved asks what to do with it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SkeletonEditorWindowViewModelTests
{
    private static readonly WadMoveableId s_id = new(35);

    [TestMethod]
    public void AnUnbalancedTreeIsSavedWhenTheUserAgrees()
    {
        Run((host, editor) =>
        {
            SetRootOfItsOwn(editor);

            using var answer = new MessageBoxAnswer("OK");
            editor.SaveCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unbalanced");
            Assert.AreEqual(true, editor.DialogResult);
            Assert.AreEqual(WadLinkOpcode.Pop, host.Wads.Destination!.Moveables[s_id].Bones[1].OpCode, "The edit is in the wad.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void CancelingTheQuestionAboutAnUnbalancedTreeKeepsTheEditorOpenAndTheWadAsItWas()
    {
        Run((host, editor) =>
        {
            SetRootOfItsOwn(editor);

            using var answer = new MessageBoxAnswer("Cancel");
            editor.SaveCommand.Execute(null);

            Assert.IsNotNull(answer.Text);
            Assert.IsNull(editor.DialogResult);
            Assert.AreNotEqual(WadLinkOpcode.Pop, host.Wads.Destination!.Moveables[s_id].Bones[1].OpCode);
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    [DataRow("Cancel")]
    public void ClosingWithAnEditAsksWhetherToSaveIt(string button)
    {
        Run((host, editor) =>
        {
            var before = host.Wads.Destination!.Moveables[s_id].Bones[0].Translation;
            editor.TranslationX = before.X + 100.0;

            using var answer = new MessageBoxAnswer(button);
            editor.CancelCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(button switch { "Yes" => true, "No" => false, _ => (bool?)null }, editor.DialogResult);
            Assert.AreEqual(button == "Yes" ? before.X + 100.0f : before.X, host.Wads.Destination!.Moveables[s_id].Bones[0].Translation.X);
            Assert.AreEqual(button == "Yes", host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void ClosingWithoutAnEditAsksNothing()
    {
        Run((_, editor) =>
        {
            using var answer = new MessageBoxAnswer("Cancel");

            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text);
        });
    }

    // A pop with nothing remembered: the bone hangs on nothing.
    private static void SetRootOfItsOwn(SkeletonEditorWindowViewModel editor)
    {
        editor.SelectTreeNode(editor.RootNodes[0].Children[0]);
        editor.TogglePopCommand.Execute(null);
        Assert.AreEqual(2, editor.RootNodes.Count);
    }

    // The editor over a chain of bones, with a view that draws nothing: a design time view starts no rendering device.
    private static void Run(Action<WadToolTestHost, SkeletonEditorWindowViewModel> body)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            wad.Moveables[s_id].Bones.ForEach(static bone => bone.OpCode = WadLinkOpcode.NotUseStack);
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            LicenseContext previous = LicenseManager.CurrentContext;
            LicenseManager.CurrentContext = new DesigntimeLicenseContext();

            try
            {
                using var panel = new PanelRenderingSkeleton();
                var editor = new SkeletonEditorWindowViewModel(host.OpenEditor(s_id), host.Session.Configuration, host.Editors);
                editor.AttachPanel(panel);

                try
                {
                    body(host, editor);
                }
                finally
                {
                    editor.Detach();
                }
            }
            finally
            {
                LicenseManager.CurrentContext = previous;
            }
        });
    }
}
