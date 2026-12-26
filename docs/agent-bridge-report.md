# Agent bridge report: a level built through the MCP bridges

Blockers: none for the bridges. Item 1 is a real bug that every agent and probably every user meets on a new level.

On 2026-12-22 an agent built a small Tomb Engine level on the Windows laptop, almost all of it through the suite's own
MCP bridges: the project, the import, the build and the game script in TombIDE, and the rooms, textures, lights, objects
and triggers in Tomb Editor. The owner watched and played it. This lists what needs a look.

Build tested: the Debug x64 build of `f97f79760`. Nothing in the product code was changed. "Checked" means that it was
reproduced or read in the code for this report; "seen" means that it was only noticed during the work.

Since then 1 to 3 are fixed, and what is left of 4 to 8 is in [open-work.md](open-work.md).

## Summary

| # | What | Kind | State |
|---|---|---|---|
| 1 | Deleting room 0 creates a new empty `Room 0` | Bug | Reproduced, cause found by reading |
| 2 | A new Tomb Engine level compiles with no sounds and no warning | Bug or gap | Reproduced, cause found by reading |
| 3 | No command finds faces without a texture | Gap | Checked |
| 4 | The switches of TombIDE are only reachable with a project open | Usability | Seen |
| 5 | A new Tomb Engine project has no title level | Gap | Checked |
| 6 | A water portal is drawn without a surface | Usability | Seen |
| 7 | Small things in the commands | Usability | Seen |
| 8 | Compiler warnings and parallel batch builds | To look at | Partly checked |

Two things that looked like bugs and are not are at the end. Please do not spend time on them.

## 1. Deleting room 0 creates a new empty room

`rooms.delete` with `{"rooms": [0]}` answers `{"rooms":[0],"triggersRemoved":0}`, but slot 0 then holds a new, empty
`Room 0` of 20 x 20 sectors.

Reproduced on a copy of the level in a fresh Tomb Editor:

| Step | Slot after the delete |
|---|---|
| Delete the room in slot 0 (named "Unused", 4 x 4) | New `Room 0`, 20 x 20 |
| Delete slot 0 again | New `Room 0`, 20 x 20 |
| Add a room in slot 6 and delete it, twice (the second time after focusing room 1) | Empty, correct |
| Delete slot 5, then slot 3 | Empty, correct |

`edit.session-summary` shows the new room inside the same step: "Agent: Delete rooms", `roomsAdded` 1. Only slot 0 does it.

Cause, by reading; it was not stepped through in a debugger:

- `RoomOptionsView.xaml`: the room list (`RoomSearchComboBox`) has `IsSynchronizedWithCurrentItem="True"`, binds
  `ItemsSource` to `Rooms` and `SelectedIndex` to `SelectedRoom`.
- `RoomOptionsViewModel` replaces `Rooms` on every `RoomListChangedEvent`. A new collection view has its first item as the
  current item, so the box should write index 0 back to `SelectedRoom`.
- The setter of `SelectedRoom` makes a room (`NewRooms`) when the slot is empty. That is meant for a user
  who picks an empty slot. After a delete of room 0 the slot is empty, so the room is made.

Consequences to check:

- The delete from the menu, the hotkey and the 2D map run the same `RoomDeletion`, so they should do the same.
  Not tried.
- With any other delete the box probably selects room 0 for a moment before the view model restores the selection. That
  would be invisible but would raise extra events.
- `RoomGroupTests` deletes room 0 and passes. It looks at the answer of the command, and as far as was seen no Room Options
  panel is involved. A test needs the real view, or a view model whose setter is called with 0 after the list changed.

## 2. A new Tomb Engine level compiles without sounds, and nothing says so

The finished level is silent but for the music. The engine logs "No samples were found or loaded." and then "Missing sound
effect" for each sound that Lara makes.

Why, by reading:

- `BuildPreparation.FillIn` adds the default catalog (`TEN_ALL_SOUNDS.xml`) and selects the sounds.
- It should then add the stock samples. The specs of TR1, TR4 and TR5 name a folder of samples; the one of Tomb Engine names none. There was no `Assets/Samples` folder in this build at all; whether a release ships samples
  was not checked.
- `SoundSelection.Of` takes `LevelSettings.SelectedAndAvailableSounds`, so every sound without its samples drops out before
  the compiler sees it. With no samples at all the list is empty.
- `WadSample.CompileSamples` warns "All samples are missing" only when the game is not Tomb Engine
  (`samples.Count == 0 && settings.GameVersion != TRVersion.Game.TombEngine`). "Some samples are missing" needs a sample that
  got this far. So a Tomb Engine level that loses every sound gets neither warning.

`level.compile` in Tomb Editor and `levels.build` in TombIDE behave the same, since both call `BuildPreparation`. A
batch build of the level reports "Default sound catalog was preloaded automatically." and "Also sounds were auto-assigned
because none were selected.", then succeeds. No line says that the samples are missing, so both the agent and the owner took
the level for one with sounds.

Wanted, whichever fits:

- a compiler warning when selected sounds were left out for want of samples, with their number, in the answer of `level.compile` and
  `levels.build` too;
- stock samples for Tomb Engine, or a sentence in `docs/first-level-walkthrough.md` on where to get them and which command
  sets the folder.

## 3. No command finds faces without a texture

After reshaping rooms, new wall faces appeared that had no texture. In the game they are holes through which the sky shows.
Two of them reached the owner's play test, and only screenshots showed them.

- `sectors.get` with `faces: true` leaves out a face without a texture. This is documented, but it also lists faces that are
  not drawn, so the drawn and untextured ones cannot be worked out from it.
- `textures.check` leaves out untextured faces, also documented.
- `level.check` has no check for it.

A check in `level.check` or `textures.check` for faces that are drawn and have no texture would have caught both at once. It
should leave out faces that are invisible on purpose. This is the most useful addition for an agent.

## 4. The switches of TombIDE

- The AI agents page of TombIDE is in the options of the Scripting Studio, so it needs an open project.
  `docs/connect-an-agent.md` says that `tombide-projects` works "with or without an open project", but a user who has no
  project yet cannot turn it on. So an agent cannot make somebody's first project.
- "TombIDE" and "TombIDE projects" are two rows. The owner turned on the first and took it for both.

## 5. A new Tomb Engine project has no title level

`TEN.zip` brings `Gameflow.lua` and `Levels/Title.lua`, but no `title.ten`. The agent pointed the title at the new level to
get a game that starts. Fine if this is on purpose; then the walkthrough should say it.

## 6. A water portal is drawn without a surface

After `build.connect-rooms` between a room and the water room below it, the water had no visible surface until `objects.edit`
set the portal to `opacity: traversableFaces` and the faces got a texture. The answer of the command could say so when one of
the two rooms is water, or the command could take the opacity as an argument.

## 7. Small things in the commands

- `sectors.set-diagonal` takes no corner. It turns the diagonal one step per call, so setting a known corner took up to four
  calls with a read after each. A `corner` argument would help.
- `geometry.raise` on a diagonal wall with `arrow: entireFace` and no `halves` moved the half that is inside the wall, and
  answered success although nothing visible changed. The open half needs `halves` with its corner.
- After a `levels.build` in TombIDE, the relay of Tomb Editor lost its selected window and needed `select_instance` again.
  Seen once. Probably the Tomb Editor that runs the batch enters the list of instances for a moment.
- `rooms.get`, `rooms.build` and others take `room`, but `rooms.delete` takes `rooms`. The error message named the right
  argument at once, so this cost one call.

## 8. Compiler

- Every compile warned "Compiled TexInfo 905 is broken, coordinates are invalid." and the same for 906. The numbers did not
  change when hundreds of room faces changed, so they are probably textures of the default wad (`TombEngine.wad2`) and not of
  the level. The check is `BrokenTexInfos.Check`, in debug builds only. No visible damage was found.
- Two batch builds started at the same moment: one failed with `COMPILE_FAILED`, "A generic error occurred in GDI+.", exit
  code 3. The same level built alone succeeded. A likely cause is the debug output: both
  processes write the same `OutputDebug\*.png` files in the current folder (`Textures.cs`). Seen once in a Debug build; a
  Release build was not tried.
- `level.check` went from 20 to 183 seam warnings when the rooms got diagonals and sloped edges. No crack was seen in the
  pictures. With that many, the useful ones are hard to find; an order by the size of the gap would help.

## Not bugs

- **`PLAY.exe` that ends after two seconds without a game.** The launcher works. It writes a batch file that starts
  `TombEngine.lnk` from the current folder. The agent's shell sets `NoDefaultCurrentDirectoryInExePath=1`, with which `cmd`
  does not look in the current folder, and a TombIDE started from that shell hands it on. Without the variable the game
  starts. It can still meet anybody whose agent starts TombIDE; `.\TombEngine.lnk` in the batch file should avoid it, but
  that is in the separate Universal Tomb Launcher and was not tried.
- **"`levels.build` makes a silent level and `level.compile` does not."** Both are silent, see item 2.

## What worked well

- Nearly every edit was one named undo step, and `run_batch` kept large changes to a few steps.
- `view.look`, `space.route` and `level.playability` let the agent see and test its own work. They found a closed doorway and
  a dropped floor before the owner did.
- Error messages named the wrong argument and the right ones.
