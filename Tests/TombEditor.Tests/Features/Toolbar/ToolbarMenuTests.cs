using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TestSupport;
using TombEditor.Features.Toolbar;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;

namespace TombEditor.Tests.Features.Toolbar;

/// <summary>The buttons of the toolbar that open a menu: what stands in it, how it opens and closes, and which toolbar a saved list gives.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ToolbarMenuTests
{
    // The buttons of the toolbar before its effects got a menu.
    private static readonly string[] s_oldDefault =
    [
        "2D", "3D", "FaceEdit", "ObjectPlacement", "LightingMode", "DrawWhiteLighting", "|", "Undo", "Redo", "|", "CenterCamera", "ToggleFlyMode", "GizmoFollowsObject", "|",
        "DrawPortals", "DrawAllRooms", "DrawHorizon", "DrawRoomNames", "DrawCardinalDirections", "DrawExtraBlendingModes", "HideTransparentFaces", "BilinearFilter", "DrawStaticTint",
        "DrawIllegalSlopes", "DrawSeamCracks", "DrawSlideDirections", "AnimateTexturesAndEffects", "DisableHiddenRoomPicking", "DisableGeometryPicking", "DrawObjects", "|", "FlipMap", "|",
        "Copy", "Paste", "Stamp", "|", "OpacityNone", "OpacitySolidFaces", "OpacityTraversableFaces", "Mirror", "|",
        "AddCamera", "AddFlybyCamera", "AddSink", "AddSoundSource", "AddImportedGeometry", "AddGhostBlock", "AddMemo", "|", "CompileLevel", "CompileLevelAndPlay", "CompileAndPlayPreview"
    ];

    [TestMethod]
    public void TheMenuOfTheEffectsHasItsGroups()
        => Run(static toolbar =>
        {
            ContextMenu menu = Find(toolbar, ToolbarButtonRegistry.DrawEffectsToken);

            Assert.AreEqual("AnimateTexturesAndEffects DrawDirectionMarks DrawExtraBlendingModes HideTransparentFaces BilinearFilter | ShowRealTintForObjects ShowRoomLightsOnObjects | ShowFogBulbs ShowDistanceFog ShowParticleEffects",
                string.Join(' ', menu.Items.Cast<Control>().Select(static item => item is MenuItem entry ? EditorMenu.GetCommand(entry) : "|")));
        });

    [TestMethod]
    public void AMenuStaysOpenWhileItsEntriesAreTicked()
        => Run(static toolbar =>
        {
            foreach (string token in new[] { ToolbarButtonRegistry.DrawEffectsToken, ToolbarButtonRegistry.DrawObjectsToken })
            {
                ContextMenu menu = Open(toolbar, token);

                foreach (MenuItem item in menu.Items.OfType<MenuItem>().Take(2).ToArray())
                {
                    bool wasChecked = item.IsChecked;

                    ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.MenuItemAutomationPeer(item)).Toggle();
                    ShownView.Pump();

                    Assert.AreEqual(!wasChecked, item.IsChecked, EditorMenu.GetCommand(item));
                    Assert.IsTrue(menu.IsOpen, token);
                    Assert.AreSame(menu, toolbar.FindMenu(token), "The toolbar is not built again.");
                }

                Assert.IsTrue(menu.Items.OfType<MenuItem>().All(static item => item.StaysOpenOnClick));
                menu.IsOpen = false;
            }
        });

    [TestMethod]
    public void EscapeClosesAMenu()
        => Run(static toolbar =>
        {
            ContextMenu menu = Open(toolbar, ToolbarButtonRegistry.DrawEffectsToken);

            ShownView.Press(menu, Key.Escape);
            ShownView.Pump();

            Assert.IsFalse(menu.IsOpen);
        });

    [TestMethod]
    public void AClickOnTheButtonOfAnOpenMenuClosesIt_AndTheNextOneOpensItAgain()
        => Run(static toolbar =>
        {
            ContextMenu menu = Open(toolbar, ToolbarButtonRegistry.DrawEffectsToken);
            var button = (Button)menu.PlacementTarget;

            // The press closes the menu, because it is outside of it, and then goes on to the button.
            var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 1000, MouseButton.Left);
            press.RoutedEvent = Mouse.PreviewMouseDownOutsideCapturedElementEvent;
            menu.RaiseEvent(press);
            menu.IsOpen = false;
            Press(button, 1000);
            Assert.IsFalse(menu.IsOpen);

            Press(button, 2000);
            Assert.IsTrue(menu.IsOpen);
            menu.IsOpen = false;
        });

    [TestMethod]
    public void AMenuClosesWhenTheToolbarIsBuiltAgain()
        => Run(static toolbar =>
        {
            ContextMenu menu = Open(toolbar, ToolbarButtonRegistry.DrawObjectsToken);

            toolbar.BuildToolbar();
            ShownView.Pump();

            Assert.IsFalse(menu.IsOpen);
            Assert.AreNotSame(menu, Find(toolbar, ToolbarButtonRegistry.DrawObjectsToken));
            Assert.IsFalse(Find(toolbar, ToolbarButtonRegistry.DrawObjectsToken).IsOpen);
        });

    [TestMethod]
    public void WithoutASavedList_TheMenuStandsForItsButtons()
    {
        string[] buttons = [.. UiStateSettings.ToolbarButtons.Default];

        Assert.AreEqual(Array.IndexOf(buttons, "DrawObjects") - 1, Array.IndexOf(buttons, "DrawEffects"));
        CollectionAssert.AreEqual(s_oldDefault.Where(static token => token is not ("DrawExtraBlendingModes" or "HideTransparentFaces" or "BilinearFilter" or "DrawStaticTint" or "AnimateTexturesAndEffects")).ToArray(),
            buttons.Where(static token => token is not ("DrawEffects" or "DrawEnemyReach")).ToArray());

        // Each button of the menu can still be chosen.
        foreach (string token in s_oldDefault.Append("DrawRoomLightsOnObjects").Append("DrawFogBulbs").Append("DrawDistanceFog").Append("DrawParticleEffects").Where(static token => token != "|"))
            CollectionAssert.Contains(ToolbarButtonRegistry.AllTokens.ToArray(), token);
    }

    [TestMethod]
    public void ASavedListStaysAsItIs_AlsoWhenItIsTheOldDefault()
    {
        foreach (string[] saved in new[] { s_oldDefault, ["AnimateTexturesAndEffects", "|", "DrawObjects", "BilinearFilter"], [] })
        {
            Run(toolbar =>
            {
                string[] shown = [.. toolbar.ToolBarTray.ToolBars.Single().Items.Cast<FrameworkElement>().Select(static item => item is Separator ? "|" : GetToken((ButtonBase)item))];
                CollectionAssert.AreEqual(saved, shown);
            }, saved);
        }
    }

    [TestMethod]
    public void AButtonOfACommandThatTheEditorDoesNotHaveIsLeftOut()
        => Run(static toolbar => CollectionAssert.AreEqual(new[] { "Undo", "Redo" }, toolbar.ToolBarTray.ToolBars.Single().Items.Cast<ButtonBase>().Select(GetToken).ToArray()), ["Undo", "NoSuchCommand", "Redo"]);

    private static string GetToken(ButtonBase button)
        => EditorToolButton.GetCommand(button) is { } command
            ? ToolbarButtonRegistry.Specs.First(spec => spec.Command == command).Token
            : ToolbarButtonRegistry.Specs.First(spec => spec.Menu?.Title == button.ToolTip as string).Token;

    private static ContextMenu Find(EditorToolbarView toolbar, string token)
        => toolbar.FindMenu(token) ?? throw new AssertFailedException($"The toolbar has no menu for {token}.");

    private static ContextMenu Open(EditorToolbarView toolbar, string token)
    {
        ContextMenu menu = Find(toolbar, token);

        Press((Button)menu.PlacementTarget, 1);
        ShownView.Pump();
        Assert.IsTrue(menu.IsOpen, token);
        return menu;
    }

    private static void Press(Button button, int time)
    {
        button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, time, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        button.ReleaseMouseCapture();
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static void Run(Action<EditorToolbarView> body, string[]? saved = null)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            if (saved is null)
                _ = rig.Workspace.Settings.ResetAsync(UiStateSettings.ToolbarButtons).Result;
            else
                _ = rig.Workspace.Settings.SetAsync(UiStateSettings.ToolbarButtons, saved).Result;

            // The toolbar of the window that is never shown moves to one that is.
            EditorToolbarView toolbar = rig.Toolbar;
            ((Panel)toolbar.Parent).Children.Remove(toolbar);

            using (new ShownView(toolbar, null, 1400.0, 300.0))
                body(toolbar);
        });
}
