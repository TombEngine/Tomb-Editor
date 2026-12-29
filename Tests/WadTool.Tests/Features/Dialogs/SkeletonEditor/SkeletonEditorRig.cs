using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>Opens the skeleton editor over a wad of the tests, without its window.</summary>
internal static class SkeletonEditorRig
{
    /// <summary>A moveable of four bones, each of which hangs on the one before it.</summary>
    public static readonly WadMoveableId ChainId = new(35);

    /// <summary>Runs a test over the editor of a chain of bones.</summary>
    /// <param name="body">The test.</param>
    public static void Run(Action<WadToolTestHost, SkeletonEditorWindowViewModel> body)
        => Run((host, editor, _) => body(host, editor));

    /// <summary>Runs a test over the editor with its view, which draws nothing: a design time view starts no rendering device.</summary>
    /// <param name="body">The test.</param>
    /// <param name="id">The moveable to edit, or <see langword="null"/> for the chain of bones.</param>
    /// <param name="change">Changes the wad before the editor opens.</param>
    public static void Run(Action<WadToolTestHost, SkeletonEditorWindowViewModel, PanelRenderingSkeleton> body, WadMoveableId? id = null, Action<Wad2>? change = null)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            wad.Moveables[ChainId].Bones.ForEach(static bone => bone.OpCode = WadLinkOpcode.NotUseStack);
            change?.Invoke(wad);
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            LicenseContext previous = LicenseManager.CurrentContext;
            LicenseManager.CurrentContext = new DesigntimeLicenseContext();

            try
            {
                using var panel = new PanelRenderingSkeleton();
                var editor = new SkeletonEditorWindowViewModel(host.OpenEditor(id ?? ChainId), host.Session.Configuration, host.Editors);
                editor.AttachPanel(panel);

                try
                {
                    body(host, editor, panel);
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

    /// <summary>Selects a bone in the tree.</summary>
    public static void Select(SkeletonEditorWindowViewModel editor, WadMeshBoneNode bone)
    {
        BoneTreeNode Find(IEnumerable<BoneTreeNode> nodes)
            => nodes.Select(node => node.BoneNode == bone ? node : Find(node.Children)).FirstOrDefault(static node => node is not null)!;

        editor.SelectTreeNode(Find(editor.RootNodes));
    }

    /// <summary>Deletes a bone and answers the question with Yes.</summary>
    public static void Delete(SkeletonEditorWindowViewModel editor, WadMeshBoneNode bone)
    {
        Select(editor, bone);

        using var answer = new MessageBoxAnswer("Yes");
        editor.DeleteBoneCommand.Execute(null);
    }
}
