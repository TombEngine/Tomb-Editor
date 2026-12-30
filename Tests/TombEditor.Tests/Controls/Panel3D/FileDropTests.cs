#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.WPF.Input;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The files that are dropped on the 3D view: which ones extensions get, and with which place.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FileDropTests
{
    [TestMethod]
    [Timeout(Patience)]
    public void EachFileGoesToTheFirstThatTakesIt_WithThePlaceUnderTheMouse() => WithDrops((view, drops) =>
    {
        List<string> calls = [];
        ToolPoint? place = null;

        drops.Add([".heights", ".table"], drop => Note("first", drop));
        drops.Add([".table", ".list"], drop => Note("second", drop));

        Assert.AreEqual(TransferEffects.Copy, Drop(view, [@"C:\a.HEIGHTS", @"C:\b.list", @"C:\c.table", @"C:\d.txt"], 2, 3, () => Assert.AreEqual(0, calls.Count, "The program that the files come from does not wait.")));
        CollectionAssert.AreEqual(new[] { @"first C:\a.HEIGHTS C:\c.table", @"second C:\b.list" }, calls);
        Assert.AreEqual((view.IdOf(view.Room), 2, 3, LevelFace.Floor), (place!.Room, place.SectorX, place.SectorZ, place.Face));

        calls.Clear();
        Assert.AreEqual(TransferEffects.None, Drop(view, [@"C:\d.txt"], 2, 3));
        Assert.AreEqual(0, calls.Count);
        Assert.IsFalse(view.Workspace.Document.HasUnsavedChanges);

        Task Note(string name, FileDrop drop)
        {
            place = drop.Point;
            calls.Add(name + " " + string.Join(" ", drop.Files));

            return Task.CompletedTask;
        }
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AnExtensionThatFails_IsNamed_AndOneThatEdits_MakesItsOwnStep() => WithDrops((view, drops) =>
    {
        Task<LevelEditOutcome>? edit = null;

        drops.Add([".bad"], static _ => throw new InvalidDataException("No heights."));
        drops.Add([".good"], drop => edit = view.AddMemoAsync(drop.Point!.PositionInRoom));

        string before = view.Save();

        Drop(view, [@"C:\a.bad", @"C:\b.good"], 2, 2);
        view.WaitUntil(() => edit is { IsCompleted: true }, "The edit.");
        Assert.AreEqual(OutcomeKind.Done, edit!.Result.Kind, edit.Result.Reason);
        StringAssert.Contains(view.Errors.Single(), "No heights.");
        Assert.AreEqual(1, view.Room.Objects.OfType<MemoInstance>().Count());
        view.Workspace.Undo.Undo();
        Assert.IsFalse(view.Workspace.Undo.UndoPossible);
        Assert.AreEqual(before, view.Save());
    });

    [TestMethod]
    [Timeout(Patience)]
    public void WhatTheEditorOpensItself_CannotBeTaken() => WithDrops((view, drops) =>
    {
        foreach (string kind in new[] { ".prj2", ".PRJ", ".wad2", ".png", ".obj", "csv", ".", "" })
            Assert.ThrowsException<ArgumentException>(() => drops.Add([".csv", kind], static _ => Task.CompletedTask), kind);

        Assert.ThrowsException<ArgumentException>(() => drops.Add([], static _ => Task.CompletedTask));
        Assert.AreEqual(TransferEffects.None, Drop(view, [@"C:\a.csv"], 2, 2), "A refused call takes none of its kinds.");
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AKindThatOnlyEndsLikeOneOfTheEditor_CanBeTaken() => WithDrops((view, drops) =>
    {
        var taken = new List<string>();

        drops.Add([".xlsx", ".tmx", ".flac"], drop =>
        {
            taken.AddRange(drop.Files);
            return Task.CompletedTask;
        });

        Assert.AreNotEqual(TransferEffects.None, Drop(view, [@"C:\rooms.xlsx"], 2, 2));
        CollectionAssert.AreEqual(new[] { @"C:\rooms.xlsx" }, taken);
    });

    private static void WithDrops(Action<TestView, ILevelDrops> test)
        => WithTools([], view => test(view, view.Rig.Provider.GetForExtension<ILevelDrops>()));

    private static TransferEffects Drop(TestView view, string[] files, int x, int z, Action? atOnce = null)
    {
        var transfer = new WpfDataTransfer();
        nint position = ViewportStage.At(view.Panel, view.Room, x, z);

        transfer.SetData(DataFormats.FileDrop, files);

        System.Drawing.Point screen = view.Panel.PointToScreen(new System.Drawing.Point((short)position, (short)(position >> 16)));
        var drag = new PointerDragEventArgs(transfer, 0, screen.X, screen.Y, TransferEffects.All, TransferEffects.None);

        foreach (string handler in new[] { "OnDragEnter", "OnDragDrop" })
            typeof(TombEditor.Controls.Panel3D.Panel3D).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PointerDragEventArgs)])!.Invoke(view.Panel, [drag]);

        atOnce?.Invoke();
        SurfaceRig.Pump();

        return drag.Effect;
    }
}
