# CMD-TEX: the Textures commands in the Texturing command group

Item: move the Textures family of `TombEditor/Command.cs` (`CommandType.Textures`, 28 commands) into the Texturing
command group, move the bodies into a `TexturingLegacyCommands` class (the `ObjectLegacyCommands` pattern) and the
texture logic that they call out of `EditorActions.cs`. Branch `agents/CMD-TEX`, cut from `768a00290`. No agent core
was added or changed and no agent-facing text changed, so the agent references were not regenerated.

`Command.cs` went from 2190 to 2103 lines and `EditorActions.cs` from 6378 to 5454 lines.

## What was built

- **The claim.** `TexturingCommandContributor` claims `CommandGroupClaim.OfTypes(CommandType.Textures)` minus the
  three portal opacity commands (below): 25 legacy ids, declared exactly as before (Interactive, the friendly name as
  the title, no availability, the same toggle states), so the menu, the toolbar, the keys, the command palette and
  `CommandCatalog.txt` do not change. The ids:
  `SwitchBlendMode`, `SetBlendModeNormal`, `SetBlendModeAdd`, `SetBlendModeSubtract`, `SetBlendModeExclude`,
  `SetBlendModeScreen`, `SetBlendModeLighten`, `SetTextureDoubleSided`, `SetTextureInvisible`,
  `ChangeTextureSelectionTileSize`, `RotateTexture`, `MirrorTexture`, `AddTexture`, `RemoveTextures`,
  `UnloadTextures`, `ReloadTextures`, `ConvertTexturesToPNG`, `RemapTexture`, `SearchTextures`, `TextureFloor`,
  `TextureCeiling`, `TextureWalls`, `ClearAllTexturesInRoom`, `ClearAllTexturesInLevel`, `EditAnimationRanges`.
- **Left out of the claim: `ToggleNoOpacity`, `ToggleOpacity`, `ToggleOpacity2`.** They are typed Textures but set a
  property of the selected portal, an object whose address belongs to the Objects group, exactly like
  `ToggleClassicPortalMirror`, which the Rooms group leaves to the legacy contributor for that reason; the toolbar shows
  the four as one group. They stay with `LegacyCommandContributor`, and their logic (`EditorActions.SetPortalOpacity`)
  stays where it is, beside the mirror toggle. A later portal or object lane can take all four together.
- **Bodies** (`TombEditor/Commands/Texturing/TexturingLegacyCommands.cs`): each Textures body in `Command.cs` is now
  one call. Both characterization drivers (the legacy table and the host) run these bodies. Two bodies stay in
  `Command.cs`: `RemapTexture` and `SearchTextures` open windows of feature slices
  (`Features/Dialogs/TextureRemap`, `Features/Dialogs/FindTextures`), and AGENTS.md does not let `Commands/` take new
  references to `Features`; their declaration still moved to the group.
- **Face texturing** (`TombEditor/Texturing/FaceTexturing.cs`, namespace `TombEditor.Texturing`): the texturing engine
  that the Fill, Group, Brush, Pencil and Grid paint tools, the Texture floor/ceiling/walls commands, the clearing of
  textures and the `textures.*` cores use, moved out of `EditorActions` without changing its logic: `ApplyTexture`,
  `ApplyTextureToFace`, `PushTextureUndo`, `TexturizeAll`, `TexturizeGroup`, `TexturizeWallSection`, `GetFaces`
  (static; the drag tool's `ToolHandler` uses it), and `ClearAll` (was `EditorActions.ClearAllTexturesInLevel`). It is
  an instance over the `Editor` that the caller already holds (Panel3D, the command bodies, `TexturingServices`), so it
  adds no `Editor.Instance` and no `EditorAccessor` use. The throttle of the double-sided toast stays static (it spans
  the many faces of a drag), so the "Mutable static state" count is unchanged.
- **Texture files of the level** (`TombEditor/Texturing/LevelTextureFiles.cs`): `Add` (was `EditorActions.AddTexture`,
  with its file dialog and retry prompts), `UnloadAll` and `UnloadAll(owner)` (was `UnloadAllTextures` /
  `UnloadTextures`), `RemoveAll` / `RemoveAll(owner)`, `Remove` / `Remove(owner, texture)`, and from `Command.cs`
  `ReloadAll` and `ConvertAllToPng`. Callers migrated: the drop of image files on the editor
  (`EditorActions` file drop), the texture map's click-to-load (`WpfTextureMapView`), the texture panel's delete button
  (`TexturePanelViewModel`), `TexturingServices.Remove` and the tests. No forwarders are left in `EditorActions`.
- **Pure edits in TombEditor.Core** (`TombEditor.Core/Texturing`, no WPF, no Editor): `SelectedTextureEdits` (the
  blend mode cycle of the Switch blending mode key, set blend mode, toggle double-sided, quarter turn, mirror) and
  `TileSelectionSize` (the key doubles the tile selection size, 256 wraps to 32; the texture panel's setter uses
  `Wrap`). `EditorActions.SetSelectionTileSize` is gone.
- **Two nullability fixes in moved code**, both on paths that crashed before: `TexturizeWallSection` throws
  `ArgumentOutOfRangeException` instead of a `NullReferenceException` for a sector outside the room, and the last
  geometry update of `ApplyTextureToFace` skips a room without geometry instead of throwing (the branch before it
  already checked for that). The drag tool's `ToolHandler` throws `InvalidOperationException` instead of a
  `NullReferenceException` for the same impossible case.
- **Tests.** `Tests/TombEditor.Core.Tests/Texturing/SelectedTextureEditsTests.cs` (the blend cycle visits its six
  modes once and returns, other modes stay, mirror twice and four quarter turns give the texture back, the attribute
  edits change only their attribute) and `TileSelectionSizeTests.cs` (32, 64, 128, 256, 32; wrap above 256).
  `Tests/TombEditor.Tests/Composition/TexturingCommandTests.cs`: the claim test (the group claims every Textures
  command but the three opacity commands, each once in the catalog, Interactive, titled by its friendly name, not
  declared by the legacy contributor; the opacity commands are). The undo tests that called the moved
  `EditorActions` methods call `FaceTexturing` and `LevelTextureFiles` now.

## Characterization: every Textures case, reasoned

The goldens were not regenerated and must stay byte-identical. The bodies run the same statements on the same editor
(`args.Editor`, which is the editor that `Editor.Instance` gave the old static code in every driver):
- `SwitchBlendMode`, `SetBlendMode*` (with `SetBlendModeNormal` from Additive), `SetTextureDoubleSided`,
  `SetTextureInvisible`, `RotateTexture`, `MirrorTexture`: read `SelectedTexture`, edit the copy, assign it once, as
  before (including the assignment of an unchanged texture for a mode outside the cycle). No undo step.
- `ChangeTextureSelectionTileSize`: configuration value `Wrap(size * 2)`, then `ConfigurationChange()`, as before.
- `TextureFloor`, `TextureCeiling`, `TextureWalls`: one `TexturizeAll` each, same arguments; one undo step.
- `ClearAllTexturesInRoom`: three `TexturizeAll` calls in the same order, three undo steps in the legacy run (the
  golden says undo depth 3), one through the host, as before.
- `ClearAllTexturesInLevel`: same code (`FaceTexturing.ClearAll`), one undo step.
- Skipped cases (`SkippedCommands`): `AddTexture` (file dialog), `RemoveTextures`, `UnloadTextures` (message box: the
  `DialogSkips.txt` reason is still the owner lookup of `UserDialogs.Show`), `ReloadTextures`, `ConvertTexturesToPNG`
  (file system), `RemapTexture`, `SearchTextures`, `EditAnimationRanges` (tool windows: still `DialogHost` through the
  service locator).
- Newly run through the host by `CommandEffectsThroughTheHostTests` (the cases of claimed ids): the 17 Textures cases
  that are not skipped. The descriptor and the body are the ones the legacy contributor used, so the host output is
  the legacy output with one undo notice, which the normalizer expects.

## What is not verified

- Nothing that needs WPF or Windows ran: the characterization drivers, the undo tests, the composition tests and the
  editor itself. The Linux runs are listed below.

## Linux test runs

- `TombEditor.Core.Tests`: all pass, including the new `Texturing/*` tests and the ratchets
  (`Architecture/AmbientAccessRatchetTests`: `Editor.Instance`, `EditorAccessor`, service locator and mutable static
  counts unchanged), with and without Lavapipe (`VK_DRIVER_FILES=.../lvp_icd.json TOMBEDITOR_VK_VALIDATION=1`).
- `TombEditor.Tests` (220 of 1565 pass on Linux) and `TombLib.Tests` (853 of 989): no failure outside
  `Tools/CloudSession/linux-test-baseline.txt` except the two tests of `TexturingCommandTests` that this change
  renamed or added (`TheCoresOfTheGroupHaveTheirKindsAndEnglishTexts`,
  `TheGroupClaimsTheTexturesCommands_AndLeavesThePortalOpacityToTheLegacyContributor`): they run on the WPF UI
  thread, like the test they replace (`..._AndTheGroupClaimsNoLegacyCommand`, in the baseline) and the Objects claim
  test, so they need Windows.

## Check on Windows

- Run `Tests/TombEditor.Tests`: `Composition/TexturingCommandTests` (the new claim test and the renamed cores test),
  `Composition/CommandGroupSeamTests`, `Composition/LegacyCommandContributorTests`,
  `Characterization/CommandCatalogTests` (`CommandCatalog.txt` unchanged), `Characterization/CommandEffectsTests` and
  `Characterization/CommandEffectsThroughTheHostTests` (the Textures goldens unchanged; 17 new host cases:
  `SwitchBlendMode`, `SetBlendMode*`, `SetTextureDoubleSided`, `SetTextureInvisible`, `ChangeTextureSelectionTileSize`,
  `RotateTexture`, `MirrorTexture`, `TextureFloor`, `TextureCeiling`, `TextureWalls`, `ClearAllTexturesInRoom`,
  `ClearAllTexturesInLevel`), `Characterization/UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests`,
  `Characterization/DialogSkippedCommandTests` (`DialogSkips.txt` unchanged), `Undo/ResourceUndoTests`,
  `Undo/ClearAllTexturesUndoTests`, `Undo/SilentRoomPropertyWriterUndoTests`, `Undo/LevelSettingsUndoTests`,
  `Undo/PortalPropertyUndoTests`, `Surfaces/*` and `KeyBindings/*`. A golden difference is a bug to report, not a
  golden to regenerate.
- By hand in Tomb Editor, Face Edit mode:
  - Keys: Shift+1 cycles the blend mode of the selected texture, Shift+2 toggles double-sided, Shift+3 selects the
    invisible texture, the rotate and mirror keys of the selected texture, Ctrl+Alt+T / Ctrl+Alt+V / Ctrl+Alt+W
    texture the floor, the ceiling and the walls of the selected sectors (and of the room with nothing selected), the
    tile selection size key cycles 32 to 256 and back.
  - Menu Textures: Add texture (pick two files, one broken: the retry dialog), Remove all textures and Unload all
    textures (confirmation, then one undo brings them back), Reload all textures, Convert all textures to PNG (with an
    existing PNG: the overwrite question), Remap texture, Search textures, Edit animation ranges, Clear all textures in
    room and in level (undo).
  - Texture panel: the tile size box, the delete button of a texture (confirmation, undo); a click on the empty texture
    map opens the load dialog; drop an image file on the editor window: it loads as a texture.
  - 3D view: Fill, Group (with Ctrl and Shift), Brush, Pencil and Grid paint on floors, ceilings, walls and diagonal
    halves, with the UV fixer on and off; a double-sided texture on a face that is not a portal shows the toast once
    and again after about twenty faces; with "switch room to outside" on, the invisible texture makes the room a skybox
    in the same undo step; the drag tool on a wall face (it reads the wall faces through `FaceTexturing.GetFaces`).
  - The toolbar's portal opacity buttons still work on a selected portal (they stayed with the legacy contributor).

## Left out

- The portal opacity commands, as above.
- The texture logic of `EditorActions` that no Textures command calls stays there: `RotateTexture`, `MirrorTexture`
  and `PickTexture` of a face (the Panel3D mouse), `FindTextures` (the search window) and `SetPortalOpacity`. They
  belong with `FaceTexturing` (the first three) and the search window, and can follow in a later change.
- `FaceTexturing` still takes the `Editor`: its uses are the undo manager, the toolbar's UV fixer, three configuration
  options, the toast, two change events and the selected room. The UV fitting (`ApplyTextureToFace`'s switch and
  `TexturizeWallSection`) and `GetFaces` are pure and could move to TombEditor.Core with Linux tests once the editor
  parts are behind narrow services.
- `docs/selection-mask.md` still cites `TexturizeAll` and `TexturizeGroup` by their old line numbers in
  `EditorActions.cs`; it is a design record of that time and was not rewritten.

## Library candidates (IDEKit)

None.
