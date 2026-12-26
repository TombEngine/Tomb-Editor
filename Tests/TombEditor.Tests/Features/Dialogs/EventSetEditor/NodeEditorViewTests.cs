using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>
/// The node editor has no frame of its own when it has the focus, all its controls fit whatever the list beside it wants, and the wheel over a node is for the control under the mouse.
/// </summary>
[TestClass]
[DoNotParallelize]
public class NodeEditorViewTests
{
    [TestMethod]
    public void TheViewWithTheFocus_DrawsNoFrameAroundItsControls()
        => Run(930.0, 500.0, 250, (_, _, view) =>
        {
            // As after a key, or always when Windows underlines the access keys.
            PropertyInfo always = typeof(KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new MissingMemberException(nameof(KeyboardNavigation), "AlwaysShowFocusVisual");
            object? before = always.GetValue(null);

            always.SetValue(null, true);

            try
            {
                Keyboard.ClearFocus();
                ShownView.Focus(view);

                Assert.IsNull(AdornerLayer.GetAdornerLayer(view)?.GetAdorners(view));
            }
            finally
            {
                always.SetValue(null, before);
            }
        });

    [TestMethod]
    [DataRow(180)]
    [DataRow(250)]
    [DataRow(400)]
    [DataRow(900)]
    public void EveryControlFitsInTheSmallestWindow_WhateverWidthTheListHadBefore(int listWidth)
        => Run(930.0, 460.0, listWidth, (window, _, view) =>
        {
            List<string> problems = LayoutFit.Problems(window);

            Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
            Assert.IsTrue(view.ActualWidth >= 590.0, $"The editor has {view.ActualWidth}.");
        });

    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    public void NoControlLosesAPixelAtItsEnd_AtAnyScaleOfTheScreen(double scale)
        => WithModel((model, set, workspace) =>
        {
            var view = new EventSetEditorWindow { DataContext = model };
            var screen = new Border { Child = view, UseLayoutRounding = true };

            VisualTreeHelper.SetRootDpi(screen, new DpiScale(scale, scale));
            model.SelectedSet = set;

            foreach (int listWidth in new[] { 180, 250, 253 })
            {
                view.listColumn.Width = new GridLength(listWidth);

                foreach (EventSetMode mode in new[] { EventSetMode.NodeEditor, EventSetMode.LevelScript })
                {
                    model.IsNodeEditorMode = mode is EventSetMode.NodeEditor;
                    ShownView.Pump();

                    // The rounding differs from pixel to pixel of the width.
                    for (int pixels = 0; pixels < 4; pixels++)
                    {
                        LayoutFit.Lay(screen, (Math.Ceiling(930.0 * scale) + pixels) / scale, 500.0);

                        foreach (FrameworkElement part in LayoutFit.Parts(view.editorPanel))
                            Assert.AreEqual(0.0, GetLostWidth(part, screen) * scale, 0.1, $"{part} \"{(part as TextBlock)?.Text}\", {mode}, list {listWidth}, {pixels} pixels more");
                    }
                }
            }
        });

    [TestMethod]
    public void TheListHasItsWidthAgain_OnceTheWindowIsLargeEnough()
        => Run(930.0, 460.0, 380, (window, _, _) =>
        {
            Assert.IsTrue(window.listColumn.ActualWidth < 380.0);

            Window.GetWindow(window)!.Width = 1020.0;
            ShownView.Pump();

            Assert.AreEqual(380.0, window.listColumn.ActualWidth);
        });

    [TestMethod]
    public void TheWheelOverAListOfANode_StepsTheListAndLeavesTheGraph()
        => RunWithNode(ArgumentEditorKind.List, view =>
        {
            SearchableComboBox list = ShownView.Find<SearchableComboBox>(view).First(static list => list.Name == "listCombo" && list.Items.Count > 1);

            list.SelectedIndex = 0;
            ShownView.Pump();

            WheelStays(view, list, -120);
            Assert.AreEqual(1, list.SelectedIndex);

            WheelStays(view, list, 120);
            Assert.AreEqual(0, list.SelectedIndex);

            WheelStays(view, list, 120);
            Assert.AreEqual(0, list.SelectedIndex, "The list is at its end.");
        });

    [TestMethod]
    public void TheWheelOverANumberOfANode_ChangesTheNumberAndLeavesTheGraph()
        => RunWithNode(ArgumentEditorKind.Numerical, view =>
        {
            NumericUpDown number = ShownView.Find<NumericUpDown>(view).First(static box => box.DataContext is ArgumentViewModel);
            double before = number.Value;

            WheelStays(view, number, 120);
            Assert.AreNotEqual(before, number.Value);

            number.Value = number.Maximum;
            WheelStays(view, number, 120);
        });

    [TestMethod]
    public void TheWheelOverTheFunctionOfANode_ChangesNothing()
        => RunWithNode(ArgumentEditorKind.List, view =>
        {
            var nodes = (NodeEditorViewModel)view.DataContext;
            SearchableComboBox functions = ShownView.Find<SearchableComboBox>(view).First(static list => list.Name == "functionCombo");
            int before = functions.SelectedIndex;

            WheelStays(view, functions, -120);
            Assert.AreEqual(before, functions.SelectedIndex);

            // A locked node takes no input, and the wheel over it does not scroll either.
            nodes.SelectAll();
            nodes.LockSelectedCommand.Execute(null);
            ShownView.Pump();
            functions = ShownView.Find<SearchableComboBox>(view).First(static list => list.Name == "functionCombo");
            Assert.IsFalse(functions.IsEnabled);

            WheelStays(view, functions, -120);
        });

    [TestMethod]
    public void TheWheelOverTheEmptyCanvas_ScrollsTheGraph()
        => RunWithNode(ArgumentEditorKind.List, view =>
        {
            double before = view.canvasScroll.VerticalOffset;

            WindowMouse.Wheel(view.canvasScroll, new Point(view.canvasScroll.ActualWidth - 10.0, view.canvasScroll.ActualHeight - 10.0), -120);
            ShownView.Pump();

            Assert.AreNotEqual(before, view.canvasScroll.VerticalOffset);
        });

    [TestMethod]
    public void CtrlAndTheSmallTurnsOfATouchpad_ZoomByOneStepOnceTheyAreANotch()
        => RunWithNode(ArgumentEditorKind.List, view =>
        {
            using var keys = new PostedKeys();

            keys.Hold(control: true);

            var corner = new Point(view.canvasScroll.ActualWidth - 10.0, view.canvasScroll.ActualHeight - 10.0);

            for (int i = 0; i < 7; i++)
                WindowMouse.Wheel(view.canvasScroll, corner, 15);

            Assert.AreEqual(1.0, view.zoomTransform.ScaleX);

            WindowMouse.Wheel(view.canvasScroll, corner, 15);
            Assert.AreEqual(1.1, view.zoomTransform.ScaleX, 0.0001);

            WindowMouse.Wheel(view.canvasScroll, corner, -120);
            Assert.AreEqual(1.0, view.zoomTransform.ScaleX, 0.0001);
        });

    // What the clips of the panels around an element take from its right end.
    private static double GetLostWidth(FrameworkElement element, FrameworkElement root)
    {
        double right = element.TranslatePoint(new Point(element.ActualWidth, 0.0), root).X;
        double end = right;

        for (DependencyObject node = element; node != root; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement panel && LayoutInformation.GetLayoutClip(panel) is { } clip)
                end = Math.Min(end, panel.TranslatePoint(clip.Bounds.TopRight, root).X);
        }

        return right - end;
    }

    private static void WheelStays(NodeEditorView view, FrameworkElement control, int delta)
    {
        ScrollViewer scroll = view.canvasScroll;
        Point before = new(scroll.HorizontalOffset, scroll.VerticalOffset);

        WindowMouse.Wheel(control, new Point(12.0, control.ActualHeight / 2.0), delta);
        ShownView.Pump();

        Assert.AreEqual(before, new Point(scroll.HorizontalOffset, scroll.VerticalOffset), "The graph stays where it is.");
    }

    // Shows a node whose function has an argument of a kind, in the upper left of the canvas.
    private static void RunWithNode(ArgumentEditorKind kind, Action<NodeEditorView> body)
        => Run(1000.0, 700.0, 250, (_, nodes, view) =>
        {
            bool requiresFocus = WheelBehavior.RequireFocus;

            WheelBehavior.RequireFocus = false;

            try
            {
                nodes.AddNodeOfKind(false, true, false);

                ArgumentType type = kind is ArgumentEditorKind.List ? ArgumentType.SoundEffects : ArgumentType.Numerical;
                NodeFunction function = nodes.Nodes[0].AvailableFunctions.First(function => function.Arguments.Any(argument => argument.Type == type));

                nodes.SelectAll();
                nodes.DeleteSelectedNodeCommand.Execute(null);

                ScrollViewer scroll = view.canvasScroll;

                nodes.AddNodeAtPositionCommand.Execute(new NodeEditorViewModel.AddNodeRequest(function, scroll.HorizontalOffset + 20.0, scroll.VerticalOffset + 20.0));
                ShownView.Pump();
                Assert.IsTrue(nodes.Nodes[0].Arguments.Any(argument => argument.Kind == kind));

                body(view);
            }
            finally
            {
                WheelBehavior.RequireFocus = requiresFocus;
            }
        });

    private static void Run(double width, double height, int listWidth, Action<EventSetEditorWindow, NodeEditorViewModel, NodeEditorView> body)
        => WithModel((model, set, workspace) =>
        {
            _ = workspace.Settings.SetAsync(UiStateSettings.EventSetEditorSplitterDistance, listWidth);

            var window = new EventSetEditorWindow();

            using (new ShownView(window, model, width, height))
            {
                // The view restores the kept size of its window when it is shown.
                Window host = Window.GetWindow(window)!;
                (host.Width, host.Height) = (width, height);

                model.SelectedSet = set;
                ShownView.Pump();
                body(window, model.NodeEditor!, ShownView.Find<NodeEditorView>(window).Single());
            }
        });

    private static void WithModel(Action<EventSetEditorWindowViewModel, VolumeEventSet, Workspace> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var set = new VolumeEventSet { Name = "Nodes" };

            foreach (Event entry in set.Events.Values)
                entry.Mode = EventSetMode.NodeEditor;

            rig.Workspace.Level.Settings.VolumeEventSets.Clear();
            rig.Workspace.Level.Settings.VolumeEventSets.Add(set);
            rig.Workspace.Selection.SelectObject(null);

            var model = rig.Workspace.MakeTool<EventSetEditorWindowViewModel>(false);

            body(model, set, rig.Workspace);
            model.OnWindowClosed();
        });
}
