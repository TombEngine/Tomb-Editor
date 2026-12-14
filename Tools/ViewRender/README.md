# ViewRender, the per-view A/B render

Draws the views of the WPF applications of the suite to PNG files, off-screen, and compares two such renders pixel by pixel. The question it answers: "did this
change move a pixel, or the size, of any view?" It is the proof for a change that has to leave the layout alone (a panel swap, a style move) and the picture of
a change that has to alter it (before, after, and the marks).

```powershell
# Baseline commit against this tree: builds both, draws both, compares. Run it from any folder.
./Tools/ViewRender/Compare-ViewRender.ps1 -Baseline 21a83a49d
./Tools/ViewRender/Compare-ViewRender.ps1 -Baseline HEAD~1 -Themes Dark,Light -Filter TombIDE.Wpf -States collapse

# Does the tool itself draw the same bytes twice? (it must)
./Tools/ViewRender/Compare-ViewRender.ps1 -Determinism
```

The result is in `artifacts\viewrender` (git ignored): `baseline\<Theme>\*.png`, `changed\<Theme>\*.png`, `diff\<Theme>\<view>.cmp.png` (baseline, change and the changed
pixels in red, side by side), `report.txt`, and a `manifest-*.tsv` per host and theme. The script exits with 1 when anything differs.

The script builds `Tools/ViewRender` in a detached worktree of the baseline (the baseline gets the tool of this tree, so both sides draw the same views the same way)
and in this tree, with `-c Debug -p:Platform=x64`. `-BaselinePath` names a checkout that exists already, `-SkipBuild` reuses the builds, `-Keep` keeps the worktree.
The tool is not part of the solution; it names no type of the layout code that it checks (it finds spaced panels by their name), so it builds on both sides of a change
to DarkUI.WPF or to the panels.

## Commands

```text
ViewRender render --output <folder> [--themes Dark,Light] [--filter text,text] [--host Suite|Ide] [--states none|collapse|toggle] [--size 800x600]
ViewRender compare <baseline folder> <changed folder> [--diff <folder>] [--report <file>]
ViewRender list [--filter text]
```

`render` starts one process per host (a process holds one WPF application): `Suite` is Tomb Editor, Wad Tool, Sound Tool and TombLib.WPF, started with
`WPFInitializer`; `Ide` is the TombIDE shell and the Scripting Studio, started with `ShellApplication`, the shell templates and the shell localizer. Set the environment
variable `VIEWRENDER_TRACE=1` to see why a view failed.

A picture has a status in the manifest: `ok`; `failed` (the view threw while it was made, or threw on the dispatcher while it was drawn; the note says what); `unsettled` (the picture
still changed in all six re-takes, so it is one frame of a view that changes by itself); `skipped` (the tool cannot create the view: the not-covered list below). `render` exits with 1
when any picture is `failed` or `unsettled`, and a view whose panels cannot be listed for `--states collapse` is a `failed` picture (`<view>~probe`). Running animations are stopped at
their base value before the picture; the re-take is the fallback for timers and delayed bindings.

`compare` reads the manifests. Two pictures with the same size and the same hash of the pixels are identical (the PNG files are read only when the hashes differ). It
reports, per picture: the changed pixel count and the bounding box of the change, a change of the size of the picture, and a change of the size that the view asks for
(`desired`) even when the picture is identical, because a view that is drawn at a fixed size can hide a layout change. A picture that one side could not draw, or drew
and the other did not, is reported too (a picture that the other render has no row for at all, such as the state of a panel that the change adds, is listed on its own line, "only in the baseline"
or "only in the change", counted next to the rest and not as different, and does not change the exit code), and a picture that failed or never settled on both sides is listed by name on its own line (nothing was compared, and the exit code is 1).
The last line splits the result: compared and identical, compared and different, failed, unsettled, volatile, not covered, pairs of states that match crosswise, only in the baseline, only in the change. Two toggled states of one view
whose pictures are each other's in the other render (same size, same pixels, not the same picture) are children of one type that changed places in the document; they are listed as a pair
and not counted as different. Stale pictures, manifests and side-by-side pictures of an
earlier run are deleted when a run starts.

## What a picture is

* Each view is created fresh, given the data context of its view model when the tool can make that (a view model of the same name with a constructor that the host can
  satisfy: the services of the host, the editor, an empty instance of other types, an object in the selected room), laid out with `Measure` and `Arrange` and drawn with
  `RenderTargetBitmap` (the software rasterizer, 96 dpi, `Pbgra32`) on the background of the theme. Nothing is shown: no window, no focus, no input. The root DPI is 96
  whatever the display says.
* Size. A dialog view has the size that the window of the dialog service would give it: its natural size, or `WindowWidth` and `WindowHeight`, never below the options of the
  dialog (`EditorDialogs`, `WadToolDialogs`). A window has its stated size, or its content size when it sizes to content. Any other view (a docked panel, a control) is drawn at
  `--size`, 800x600 by default.
* Tomb Editor views run against an editor over the simple level of the tests, and each view gets an editor of its own, so nothing a view does reaches the next one.
* A picture is taken again, with the dispatcher running in between, until two pictures in a row are identical, so a timer or a delayed binding cannot make a picture
  depend on timing. The determinism check (`-Determinism`) draws the whole set twice and compares.
* Real user data is never read or written: `TOMBEDITOR_USERDATA_DIR` points at a folder of the process, and the theme store and the text rendering store are in memory.

### `--states toggle`

For every child of every panel that the XAML of the view declares (`Grid`, `StackPanel`, `DockPanel`, the spaced panels, any family), one more picture is drawn with the visibility of that child
flipped: a visible child collapsed, a collapsed child shown. The picture is named `<view>~t<key>`, and the key names the child, not its panel: the name of the element, or the name of its type and
its position among the elements of that type in the view (`Button3`, `#searchPanel0`), the families of panels counting as one type. An unnamed panel is a target when something sets its
`Visibility` (a binding, a setter, a trigger or a local value: a panel that collapses at run time), and its key is the key of the first element below it that has one (`PStackPanel(RadioButton0)`),
so a panel that is moved or wrapped keeps its key. So a change that moves a child from
a `StackPanel` to a `SpacedStackPanel`, or adds a panel around it, keeps the key, and the states of the two sides compare. This is the state set for a spacing lane: `collapse` below is numbered by
spaced panel, so it cannot compare a change that adds or removes spaced panels (every new panel is a picture of its own, and the numbers after it move). The panels that a content presenter instantiates
from a data template (the rows of a list, the content of a content control) are reached; the panels that a control template made are not. Use it with a filter: it draws a picture for every
child, which is a few hundred for the views of TombLib.WPF.

Known limits. Only one child is flipped at a time, so a state that needs two changes at once is not drawn unless a scenario makes it (the wad tree, below). Children of one type that change
places in the document swap their keys, and so their pictures; `compare` lists a pair of states of one view that match crosswise and does not count it.

### `--states collapse`

For every child of a spaced panel (`SpacedGrid`, `SpacedStack`, `SpacedStackPanel`) that is visible in the view, one more picture is drawn with that child collapsed, named
`<view>~c<panel>.<child>` (the panel in the order of the visual tree, the child in the order of its panel). The manifest names the panel and the child. This is how a panel
that leaves a gap for a collapsed child is told from one that does not, without a view model that can collapse anything. Panels inside templates that need items are not
reached.

## Coverage

Drawn (Dark and Light, 0 failures): every concrete XAML view of TombEditor, WadTool, SoundTool, TombLib.WPF, TombLib.Workbench.Wpf, TombIDE.Wpf and
TombIDE.ScriptingStudio that has a constructor without parameters: 86 in the Suite host and 39 in the IDE host. `ViewRender list` prints them with the ones below. Most
dialogs of Tomb Editor have their view model, so they show data; the other IDE views and the Wad Tool dialogs are drawn without data (their view models need a running shell
or a loaded wad).

Views whose constructor needs a value that the tool invents (`ViewFactories.cs`), with fixed values so that two renders of one build draw the same bytes: the About window (an artwork of
630 by 200 pixels drawn in code, and a fixed version text, because the real one carries the build), and the Workbench Options window (a registry of five settings of the kinds toggle, number
with a range, font and list, over a user file that changes one of them, so the page shows the group boxes, the marker of a modified setting and its reset button; the `Editor` page is selected).
A window that is not shown has no visual tree, so a window of these (About, Options) is drawn as its content, in a panel of the size of the window with its resources, without the frame and caption of the window style.
The wad tree shows an empty state over its content until a wad is loaded, so every render of it drew the content collapsed; it is also drawn as `TombLib.WPF.CustomControls.WadTreeView@content` (a scenario of `ViewFactories.Scenarios`: content shown, empty state hidden), and `--states toggle` flips the children of that state too.
The Material editor gets two textures with no file and a storage that has no sidecar, so it shows the seven map rows and the properties of the first material type.

Plus nine shell scenarios (`ShellScenarios.cs`): the TombIDE shell over the fakes and the fixture project of the shell tests (`ShellParts` of `Tests/TombIDE.Core.Tests`,
linked into the tool), as `TombIDE.Wpf.Views.ShellWindow@<scenario>`: `start-page`, `new-project`, and the pages `page-levels`, `page-levels-new`, `page-levels-publish`,
`page-update-engine`, `page-script`, `page-plugins` and `page-game` of an open project, each with the title bar, the sidebar and the status bar. A window that is not shown has no
visual tree, so the window is drawn as its title bar over its content (without the frame of the window style). The texts are the keys of the localizer of the shell tests.
The shell shows the path of the fixture project, so the tool compiles its own `FixtureWorkspace.cs` (a folder named by a number, not a GUID) in place of the one of the tests: two
renders of one build draw the same text. A picture that cannot be made repeatable is marked `volatile:` in its manifest note, and `compare` lists a difference there on its own line
without counting it as different or as identical; there is none today.

Not covered, with the reason (`ViewRender list` prints the same):

| View | Reason |
| --- | --- |
| `TombEditor.MainWindow`, `WadTool.MainWindow`, `SoundTool.MainWindow` | The windows of the applications need the editor, the tool or the view model of the application, which start renderers and files. |
| `TombEditor.Features.Dialogs.WadPreview.WadPreviewWindow`, `TombEditor.Features.Dialogs.EventSetEditor.FunctionListWindow` | Need a rendering device or a list of functions and a point. |
| `TombIDE.Wpf.Views.ShellWindow` | Needs the shell view model of a running IDE (the shell scenarios below draw it). |
| Scripting Studio: `ExplorerView`, `FindInFilesView`, `OutputView`, `ProblemsView`, `ReferencesView`, `ScriptCatalogView`, `StringTableEditorView`, `ThemeOptionsView`, `StatusBarView`, `CommandCenterBox`, `WorkbenchView`, `EditorViewSwitchHost`, `AgentChangeReviewWindow` | Constructed with the view model, the studio services or the editor of a running studio. |
| `TombIDE/TombIDE/Forms/EngineHelpWindow` (the WinForms TombIDE) | The old TombIDE is a WinForms program; the tool does not reference it. |
| `ShellWindow@page-levels-import` | The Import Level page needs the file that is imported. |
| Resource dictionaries (`ShellTemplates`, `ShellStyles`, the DarkUI styles) | Not views. The templates are drawn through the views that use them; a template that needs items is drawn when its view has a view model. |

Known limits: a view that fills itself on `Loaded` is drawn unfilled, because nothing is shown; a view that needs items (a list that a view model fills) is drawn empty;
a view that needs a GPU surface (the texture maps, the 3D panels) is drawn without the surface.

## The shell scenarios do not depend on the checkout

The status bar of the shell shows how many problems the Game page found in the pictures of the project, and the page finds them on the thread pool. Two renders of one commit once
differed there (2 problems, 3 problems) because the capture could come before that work finished; the scenarios now wait for the page (`GamePageViewModel.Loaded`). The files that the
fixture copies or reads from the repository (the launcher, the icons, the API description, the assets) must be tracked: a scratch or ignored file in those folders makes the scenario
list `@fixture-sources` as failed and names the file. Everything else of the project is generated in the numbered folder under the temp folder. A working tree with untracked files,
artifacts and notes renders the same pictures as a clean worktree of the same commit.

## Using it in a parity lane

1. `Compare-ViewRender.ps1 -Baseline <the commit you started from>` after each step. A change that is meant to leave the layout alone must report `0 different`.
2. A change that is meant to alter a view shows up as that view's `.cmp.png`: look at it, and say in the commit what moved and why.
3. `-States toggle` (with a filter) when you move children between panels or add panels: the pictures are named by the child, so the states compare. `-States collapse` when you touch spacing in a panel that has children that can be collapsed.
4. To give a view data, extend `ViewModels.TryResolve` (a type that the tool can make) in `ViewModels.cs`; to add a host-specific setup, `RenderHost.StartApplication`.
