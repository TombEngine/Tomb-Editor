# NOTES-UI-EMPTY: one empty state for the "click here to load" panels

Built and checked on Linux only (full solution build: 0 errors, no new warnings in the touched files). WPF cannot run
here, so no panel was looked at; the list under "Check on Windows" is for a by-hand look.

## What was built

The suite already had the shared control: `DarkUI.WPF.CustomControls.EmptyState` (a centered message in the muted
text color, wrapped, with a 16 px margin; themed through `Brush_Text_Muted`, so it follows Light, Dark, Black and the
other themes). It matches the owner's design (a simple, greyed-out, centered label, not a button), so no second control
was written: every "click here to load" panel now uses it.

- **Texts** (`TombLib.json`, new section `LoadHint`): `Wad`, `ImportedGeometry`, `Texture`, `SoundCatalog`,
  `FileNotFound`, `LoadFailed`, `ChooseReplacement`. They replace the three wordings of the same wad hint
  (`TombEditor.ResourcePreview.LoadWad`, `TombEditor.ContentBrowser.EmptyStateMessage`,
  `TombLib.WadTree.EmptyMessage`), the rest of `TombEditor.ResourcePreview` and the hard-coded English of the texture
  map, which are gone.
- **`TombLib.WPF.ResourceLoadHint.For(localization, type, failed, settings)`**: the text of a panel with no resource to
  show, shared by the resource preview and the texture map. With no failed resource it is the load hint of the kind;
  with one it is "File 'x' was not found." (or "Unable to load file 'x'."), "Click here to choose a replacement." and
  the absolute path. It reads absolute keys through `ILocalizationService`, so the view model keeps its injected
  service (the service-locator ratchet does not move).
- **`ResourcePreviewView`** (`TombEditor/Features/DockableViews/ResourcePreview`): the item browser and the imported
  geometry browser held the same block of XAML; it is one view now (own commit, look unchanged), then its full-size
  button became a transparent click area with the empty state.
- **`TextureMapBase`** draws itself in `OnRender` (WPF `DrawingContext`, not the Vulkan renderer). It now hosts an
  `EmptyState` as its one visual child instead of drawing the text: the same control, so the look matches by
  construction rather than by copied values. The child takes no hits, so a click on the hint still lands on the map;
  it is updated in `ArrangeOverride`, which every `InvalidateVisual` reaches, from the same `GetMissingTextureMessage`
  as before. The map still asks for no size of its own. `WpfTextureMapView` shows the hand cursor while it has no
  texture to show (`OnQueryCursor`).
- **Cursor**: the hand cursor marks every empty panel that loads on a click (the Content Browser had it; the resource
  preview, the wad tree and the texture map now have it too).
- `docs/wpf-apps.md` has a short "Empty panels" section on the pattern.

No agent commands were added (the item is UI only).

## Panels, before and after

| Panel | Before | After |
| --- | --- | --- |
| Texture panel and the texture maps of Footstep sounds, Bump maps, Texture remap, Texture preview and the Animated textures window (`WpfTextureMapView` and subclasses) | English text drawn in code in the map's foreground color and font, centered, unwrapped, no margin; failure text "Texture file 'x' was not found!" with a blank line and "Path:" | `EmptyState`: muted, wrapped, centered, localized; failure text in the shared format; hand cursor |
| Item browser and imported geometry browser preview | A full-size themed button (border, hover face) with a 10 px margin text in the normal text color | Transparent click area with `EmptyState`, hand cursor; click runs the same `ReloadCommand` |
| Content Browser | `EmptyState`, "Click here to load a new WAD file." | Same control, shared text "Click here to load a WAD file." |
| Wad tree (WadTool source and destination, Tomb Editor wad preview) | `EmptyState`, "Click here to load new wad file.", arrow cursor | Same control, shared text, hand cursor |

Click and drop behavior is unchanged on every panel: the same command, event or override runs as before (the texture
map opens the load or replace dialog on a mouse down, the browsers run `ReloadCommand`, the wad tree raises
`ClickOnEmpty`).

## Left alone, and why

- WadTool's `PanelTextureMap` draws "external texture missing" as an error band at the bottom of the mesh texture map:
  a status over a panel that shows something, not an empty-panel hint.
- TombIDE's projects and plugins empty screens are larger guided screens (icon, buttons, drop hint); the Scripting
  Studio panes already use `EmptyState`.
- `Panel2DMap` "2D Room Rendering: Not Available!" is a renderer failure, not a load hint; the "2D Grid" and "Palette"
  texts of `Panel2DGrid` and `PaletteGrid` are design-time placeholders.
- `EmptyState` got no `Command` option. The hosts own their clicks (their behavior stays as it is), and a click target
  must cover the whole panel while the empty state centers itself, so a command on the control would also need it to
  stretch and fill. Three hosts repeat the same five-line click area (`Border` with a transparent background, the hand
  cursor and a click): `ContentBrowserView`, `ResourcePreviewView` and `WadTreeView` (which raises an event from
  code-behind). If a fourth appears, a small shared piece is worth it.

## Tests

- Run on Linux (`newfail.sh` over TombLib.Tests, TombEditor.Core.Tests, TombEditor.Tests, WadTool.Tests,
  TombIDE.Core.Tests, DarkUI.WPF.Tests): no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- Need Windows (WPF; the class `TombLibWpfViewTests` is not even discovered on Linux):
  - `TombLibWpfViewTests.ATextureMapWithoutItsTexture_ShowsTheSharedEmptyState_AndAClickOnItReachesTheMap` (new): the
    map shows the `EmptyState` with its message, a hit at the hint lands on the map, and a texture that can be shown
    hides it.
  - `TombLibWpfViewTests.TheWadTreeViewWithoutAWad_ShowsAnEmptyState_AndAFailedSearchFlashesTheStatusError` (expects
    the new text).
  - `EditorViewsThemeTests` (Content Browser empty state), `TombLibWpfViewTests.EveryDialogViewAndControlOfTheLibraryLoadsItsXaml`,
    `LocalizationKeyTests` (the `~TombLib.LoadHint.Wad` keys in XAML resolve), and the DarkUI.WPF scans
    (`SpacingRatchetTests`, the host allow-lists): run them whole.

## Check on Windows

- Run the tests listed under "Need Windows" above.
- Open Tomb Editor with a new level and look at each empty panel in the Dark and Light themes: the texture panel, the
  item browser, the imported geometry browser and the Content Browser. Each shows a muted, centered, wrapped hint with
  no button face, the hand cursor over the whole panel, and a click opens the same dialog as before.
- Load a level whose texture, wad and imported geometry files are missing: the texture panel and the two browsers show
  "File 'x' was not found.", "Click here to choose a replacement." and the path; a click opens the replace dialog.
- Open the texture dialogs (Footstep sounds, Bump maps, Texture remap, Texture preview, Animated textures) with no
  texture: same hint; with a texture, the hint is gone and selection, panning and zooming work as before.
- WadTool: the source and destination wad trees with no wad show "Click here to load a WAD file." and the hand cursor;
  a click opens the file dialog. The mesh editor texture map (no hint) is unchanged.

## Not done

Nothing of the item is left out.
