# Cleanup scout: other tools, shared UI

1. **Unreachable text sections, Tomb Editor.** LOC/TombEditor.json:74 `MainWindow`, :450 `BumpMapsWindow`, :902 `FootStepSoundsWindow`, :929 `ImportedGeometryWindow`, :935 `ImportedGeometryManager`, :963 `ImportPrjWindow`: delete them; `AppLocalization.ResolveKey` drops the `Window` suffix, and `ImportedGeometryManager` has no user.
   Gain ~220 keys (~450 lines). Risk none (live twins are `Main`, `BumpMaps`, `FootStepSounds`, `ImportedGeometry`, `ImportPrj`; keep `OperationDialog`, which is reachable). Effort small.
2. **Orphan text sections, TombIDE.** LOC/TombIDE.json:439 and :444 `DocumentOutlineView(Model)`, :502 and :514 `FileExplorerView(Model)`, :1270 and :1275 `ReferenceBrowserView(Model)`: no code or XAML names them; delete.
   Gain ~54 keys. Risk none. Effort small.
3. **Single unused texts.** LOC/TombEditor.json:13, 493, 528, 577, 840, 1172, 1179-1182; TombLib.json:124; WadTool.json:99, 118; TombIDE.json:1207; SoundTool/Localization/SoundTool.json:4 (`SoundParameters`). Delete.
   Gain 15 keys. Risk none (neither the name nor a composed form of it occurs). Effort small.
4. **The two settings stores are one class twice.** WadTool/Settings/WadToolSettingsStore.cs:149-431, SoundTool/Settings/SoundToolSettingsStore.cs:151-352 (load outcomes, commit, write, set aside, backup name, `IsCritical`). Make a generic base in TombLib.Workbench/Settings; each tool keeps normalize and migration.
   Gain ~200 lines. Risk low: log texts differ by program name; the store tests cover it. Effort medium.
5. **Command plumbing twice.** WadTool/Commands/WadToolCommandContributor.cs:~100-135 and :~385 vs SoundTool/Commands/SoundToolCommandContributor.cs:100-118 and :532 (weak notifier list, `Command(...)`); Composition/{WadToolKeys,SoundToolKeys}.cs are identical; `CreateAgentSettings`/`CreateHostOptions` in WadToolServiceCollectionExtensions.cs:261-278, SoundToolServiceCollectionExtensions.cs:174-190 (and TombEditorAgentServiceCollectionExtensions.cs:153). Move to Workbench.
   Gain ~110 lines. Risk low (same code; keep SoundTool's optional description). Effort medium.
6. **WadTool viewport panels repeat their base behavior.** WadTool/Controls/PanelRendering{Mesh,Skeleton,StaticEditor,AnimationEditor}.cs (init with try/catch, dispose, antialias, clear color, hover, wheel, navigate, gizmo drag end). Add a WadTool base panel.
   Gain ~120 lines. Risk medium: small differences (Mesh wheel is /4) and the views cannot be run on Linux. Effort medium.
7. **Option dialog shell twice.** WadTool and TombEditor `Features/Dialogs/Options/`: OptionTemplateSelector.cs, the group/tab models in OptionsModels.cs, OptionsWindow.xaml (templates, buttons, tabs, e.g. TombEditor :264-295). Share them in TombLib.WPF; docs/open-work.md only notes TombEditor's own schema.
   Gain ~200 lines. Risk medium: the XAML differs in wrap, margins and width. Effort medium.
8. **TombIDE setup page footers copied.** TombIDE/TombIDE/Views/{NewLevelView,ImportLevelView,ImportProjectView}.xaml (~lines 27-75): same heading, summary, Cancel, progress and submit. One template in SetupPageResources.xaml.
   Gain ~80 lines. Risk low-medium: needs a common `SubmitCommand` name and the same AutomationIds. Effort medium.
9. **Dead DarkUI converters.** DarkUI/DarkUI.WPF/Converters/{AddValueConverter,HtmlToUIColorConverter,VectorToUIColorConverter}.cs: the only occurrence of each name is its declaration. Delete.
   Gain 72 lines. Risk none inside the repository. Effort small.
10. **Win32 interop declared over and over in DarkUI.** AvalonDock/FloatingWindowRescuer.cs:92-140, AvalonDock/FloatingWindowChrome.cs:~125-140, Extensions/OwnerCentering.cs:275-305, Extensions/WindowWorkArea.cs:31-60. One internal `NativeMethods`.
   Gain ~60 lines. Risk low (same layouts and signatures). Effort small.
11. **"Scroll the selection into view" written three times.** WadTool SelectSlotWindow.xaml.cs and SpriteSequenceEditorWindow.xaml.cs, TombEditor SoundSourceWindow.xaml.cs (also SoundTool/MainWindow.xaml.cs:60). A behavior in DarkUI.WPF/Behaviors.
    Gain ~70 lines. Risk low: keep the load-time scroll and the sprite grid's focus. Effort small.
12. **Agent command list typed twice.** TombIDE/TombIDE/Agent/ProjectAgentDefinition.cs:39-83 and :88-125: `CommandIds` = reads, OpenProject, CloseProject, then exactly `OffByDefault`. Spread `.. OffByDefault`.
    Gain ~35 lines. Risk none if `OffByDefault` is declared first (static init order). Effort small.
13. **Two Levenshtein copies.** TombLib/TombLib.Data/Utils/Levenshtein.cs and DarkUI/DarkUI.WPF/Levenshtein.cs, same algorithm; all users of the first (TombEditor x3, WadTreeView) can reference DarkUI. Delete the Data one and its line in Tests/TombLib.Tests/Architecture/TombLibLayerExceptions.cs:76.
    Gain 46 lines. Risk none for behavior. Effort small.
14. **Notice action button twice.** TombIDE/TombIDE/Views/ShellTemplates.xaml:44-66 and :~150-172 (same outline button with icon and label). One `DataTemplate` or button content.
    Gain ~25 lines. Risk low: margin and `IsDefault` differ and must stay. Effort small.
15. **Level and plugin lists share row title and empty state.** TombIDE/TombIDE/Views/LevelListView.xaml:39-75, :450-478 vs PluginListView.xaml:59-90, :345-370. Move the styles to ShellStyles.xaml.
    Gain ~35 lines. Risk low. Effort small.
16. **SelectionActionCommand repeats HostCommand.** WadTool/Commands/SelectionActionCommand.cs:32-90 vs TombLib.Workbench.Wpf.Hosting/Commands/HostCommand.cs:37-80 (TombEditor/Commands/SurfaceCommand.cs is a third). Let `HostCommand` take optional can-execute and request callbacks.
    Gain ~80 lines. Risk low: keep the source-tree guard. Effort small.
17. **`ToSound` repeats `ToSoundInfo`.** SoundTool/ViewModels/SoundInfoViewModel.cs:57-72 vs Undo/SoundState.cs:66-82: `ToSound() => ToState().ToSoundInfo()`.
    Gain 15 lines. Risk none (same fields). Effort small.
18. **Dead members.** TombLib.WPF: WPFUtils.cs:57-73 `AllSubControls`, ViewModels/LuaPropertyGridViewModel.cs:153 `ToContainer`, CustomControls/AnimationTrackBar.cs:304 `SelectCurrentValue`, Input/PointerState.cs:17 `CurrentCursor`, Controls/Rendering/RenderingPanel.Compatibility.cs:59 `RectangleToScreen`. WadTool/Controls/PanelRenderingMesh.cs:295-296 two hair index lists.
    Gain ~50 lines. Risk none. Effort small.
19. **Dead TombIDE members.** TombIDE.Core/Game/ImageCandidate.cs:106, ImageInspector.cs:18; Presentation/ProjectSetup/NewProjectOptionsViewModel.cs:228, Shell/Studio/StudioMount.cs:51; Shell/Commands/ShellCommandIds.cs:50-63 (`GoToLevels`, `GoToScript`, `GoToPlugins`, `OpenInCodeEditor`, `LaunchFlep`).
    Gain ~20 lines. Risk none. Effort small.
20. **Members only tests use.** TombIDE.Core/LevelManager/LevelFiles.cs:~95 `SelectionWithoutBackups`, Engines/ImageSlot.cs:103 `IsScriptReferenced`, Engines/UpdateRules.cs:28 `AddsMissingResources`. Delete with their asserts (AGENTS.md rule).
    Gain ~20 lines. Risk none for the programs. Effort small.
21. **Dead XAML resources.** TombIDE/TombIDE/Views/GameResources.xaml:33-46 `GameActionContent`; DarkUI.WPF/Dictionaries/MarginsPaddingsAndSizes.xaml (only `ButtonIcon`, unused) and its merge in Generic.xaml:4; Styles/Icon.xaml:9-12 `ImageIcon`.
    Gain ~25 lines, one file. Risk low: check the DarkUI goldens (darkui-tokens.json lists Icon.xaml). Effort small.
22. **Gizmo boilerplate.** WadTool/GizmoStaticEditor.cs, GizmoStaticEditorLight.cs, GizmoMeshEditor.cs: same five sizes, empty overrides and flags. One static-gizmo base class.
    Gain ~35 lines. Risk low: the mesh one computes its own scale. Effort small.
23. **WinForms-era names and hooks.** TombLib.WPF/WindowExtensions.cs:13-21 `Win32WindowWrapper` duplicates the record at WPFUtils.cs:75 (share one; `GetWin32Window` returns an `IWindowOwner`, so rename it); RenderingPanel.Compatibility.cs:82 `OnDragLeave(EventArgs)` has no override.
    Gain ~15 lines and a clearer name. Risk none to low. Effort small.
24. **`Defaults` size constants are read only by tests (owner decision).** DarkUI/DarkUI.WPF/Defaults.cs (176 lines): production reads `CurrentTheme` and `ToolBar_GripperSize`; the rest mirrors Dictionaries/Metrics.xaml. docs/darkui-wpf.md:15 keeps it as a facade on purpose.
    Gain ~140 lines plus parity tests. Risk none for the look; public API of DarkUI. Effort medium.

Not looked at: duplication inside the DarkUI style XAML and the demo app, TombLib.Theming.Wpf and most Workbench internals, the Scripting Studio XAML in detail; the dead-code search went by name, so dead members with common names can be missed. I found no new bug that I can prove.
