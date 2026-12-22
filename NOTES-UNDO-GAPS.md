# UNDO-GAPS: undo steps for the portal, Texture sounds and Bump maps windows; the `useFloor` text of `rooms.crop`

Branch `agents/UNDO-GAPS`, built and tested on Linux only. It closes the three undo gaps and the description gap that
`NOTES-AG-GAPS-2.md` left. No new agent command; the reference changes only in the description of one argument.

## What was built

### The portal window (Tomb Engine)

- OK with a change of the effect or of one of the four reflections of the window is one undo step: the
  `PortalPropertyUndoInstance` that the Toggle opacity commands, the mirror toggle and `objects.edit` push
  (`EditorUndoManager.PushPortalPropertiesChanged`), so the window and the agent command share one path. OK without a
  change and Cancel (or closing the window) make no step. The step is pushed by `PortalWindowViewModel.Confirm`, as
  the moveable and static windows push theirs, before the values change.
- `EditorActions.EditPortal` (the portal branch of `EditObject`) changed in one line only: it passes
  `_editor.UndoManager` to the view model. The ratchet of `EditorActions.cs` (lines and methods) is unchanged.
- The side effect that `NOTES-AG-GAPS-2.md` described is gone: the Toggle opacity step captures the reflections too, and
  before, undoing an older toggle put back reflections that the window had changed later without a step. Now the
  window's own step is newer and is undone first, so each undo takes back only its own change (tested).

### The Texture sounds and Bump maps windows

- The changes of one opening of a window are one undo step of the level settings, the `LevelSettingsUndoInstance`
  that `textures.set-footstep` and `textures.set-bump` make (`EditorUndoManager.PushLevelSettingsChanged`). It
  restores the footstep sounds, the bump levels and the custom bump file of every texture the window touched.
- `TombEditor/Texturing/TextureTileMapsUndoStep.cs` holds that for both windows: before the first change it captures
  the settings (`LevelSettingsSnapshot.Capture`), and before the first change of each texture it gives the live
  texture copies of its squares (`LevelTexture.DetachTileMaps`), because a copy of the settings shares the squares
  with the live texture (the capture, and the older steps of the history, would change with it otherwise). When the
  window closes, whatever the way (`DialogViewModel.OnClosed`), it pushes the step if the settings differ from the
  capture, and nothing otherwise.
- The windows keep changing the live textures, so the level shows each change at once, as before. They have no
  Cancel today (the only button is OK, and Esc presses it); closing the window keeps the changes, as before, and now
  pushes the step too. Nothing is reverted on close.
- The agent commands keep their own path (an edited copy of the settings applied with `UpdateLevelSettingsWithUndo`):
  the undo instance is the same, and an agent command never changes the live textures in place, so it does not need
  the detach of the windows.

### The names of the steps

- `EditorUndoManager.BeginNamedStep(title)` opens a step named after a window that no command opened: the pushes
  until it is disposed are one step with that name (`LegacyUndoBridge.BeginRun`, author of the flow). Inside a command
  run the pushes join the run and are named after its command, as every push is.
- The three windows name their steps with their own titles from the localization JSON (`Portal.Title` "Edit portal",
  `FootStepSounds.Title` "Texture sounds", `BumpMaps.Title` "Bumpmaps"), which `DialogViewModel.Title` reads, so no
  new text was added. A portal window opened from a double-click or a list makes a step "Edit portal"; opened by the
  Edit object command it joins that command's step.

### Small fixes the steps needed

- `LevelTexture.Equals` threw a `NullReferenceException` when one texture had no custom bump file (`BumpPath` null, as
  `new LevelTexture()` and a PRJ2 texture without the chunk have it) and the other had one. The undo step compares the
  captured textures with the live ones, so removing or adding a custom file crashed there. It now compares the two
  paths with `string.Equals` (same result wherever it did not throw); `LevelTextureTests` in TombLib.Data.Tests.
- The Bump maps window writes an empty path instead of null when it removes a custom file (the file format writes
  both as an empty string), and changes nothing when the file picker of a texture without a file is cancelled, so
  that case makes no step.

### `rooms.crop`

- The description of `useFloor` said that the vertical extent follows the floor. `Room.Resize` uses it to make border
  wall sectors that end up inside the room floor sectors (true) or walls (false), as `useFloor` of `rooms.resize` fills
  new sectors. The new description says so, and that a crop area lies within the room, so only border wall sectors
  inside the area change. `docs/agents/tombeditor-commands.md` regenerated with `Tools/AgentReference` (`--check`
  passes); the line of `rooms.crop` in `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` was edited on
  Linux to the same text, JSON-escaped as the catalog writes it (the test that writes the golden needs WPF).

## Tests

- Linux, run and passing: `LevelTextureTests` (TombLib.Data.Tests, new), `GodFileRatchetTests` (TombEditor.Core.Tests),
  `RepositoryHygieneTests` (TombLib.Tests), the Linux-capable tests of `TombEditorAgentReferenceTests` and
  `LocalizationKeyTests`. The full runs of TombEditor.Tests, TombEditor.Core.Tests, TombLib.Data.Tests and TombLib.Tests
  show no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- The capture, detach, change, restore and redo sequence of the window step was checked on Linux with a throwaway test
  against `LevelSettingsSnapshot` and `Level.ApplyNewLevelSettings` (two openings in a row included); it is not
  committed, because the committed tests below cover it through the view models.
- Windows only (an editor needs WPF; added to the baseline): `PortalWindowViewModelTests` (the round trip and its name,
  the order against an older Toggle opacity step, no step for OK without a change and for Cancel),
  `FootStepSoundsWindowViewModelTests` (two assignments are one step named after the window, undo and redo; a second
  opening is a step of its own and leaves the squares of the first step alone; no step without a change) and
  `BumpMapsWindowViewModelTests` (removing the custom file and assigning levels are one step, undo and redo; no step
  without a change). `PortalPropertyUndoTests` now takes its portal from `UndoTestSupport.CreateSelectedPortal`, which
  the window tests share; `TextureSquares` (test Infrastructure) makes the textures and selections of the two texture
  windows.

## Not verified

- Nothing ran on Windows: the three new test classes, the windows themselves and the undo of their steps in the
  running editor are unchecked.
- The `AgentCommands.txt` line was edited by hand on Linux (see above).

## Check on Windows

- Run `PortalWindowViewModelTests`, `FootStepSoundsWindowViewModelTests`, `BumpMapsWindowViewModelTests`,
  `PortalPropertyUndoTests`, `LevelSettingsUndoTests`, `TexturingCommandTests`, `TombEditorAgentRulesTests` and
  `TombEditorAgentReferenceTests`.
- By hand, the steps in the UNDO-GAPS section of `docs/windows-checks.md`: each window, change, OK, Ctrl+Z restores,
  Ctrl+Y redoes; OK without a change and Cancel make no step; the name of each step in the Edit menu.

## Left out

- Nothing of the item. The agent commands `textures.set-footstep` and `textures.set-bump` were not moved onto
  `TextureTileMapsUndoStep`: they already share its undo instance, and they change an edited copy of the settings, not
  the live textures, so they need no detach.
- `LevelTexture.cs` (TombLib.Data, nullable off) did not get a `#nullable enable` for the one-line `Equals` fix: the
  file is older code with many reference fields, and enabling it is a cleanup of its own.
