# NOTES for AG-41: SoundTool coverage

## What was built

Agent commands that read and edit the properties of a sound and of the catalog by id, without a dialog and
without moving the selection (except `sound.assignId`, which keeps a selected sound selected under its new id).
Each edit is one undo step named after the command title, and answers the state it made.

| Id | Kind | What it does | Answers |
|---|---|---|---|
| `sound.get` | Query | One sound in full: name, volume (percent), pitch offset (percent), range (sectors), chance (percent), randomize volume and pitch, disable panning, global, included for MAIN.SFX, mode, sample file names in order | `SoundDetails` |
| `sound.edit` | Action | Changes any of: name, volume (0..100 %), pitch (-100..100 %), range (0..255 sectors), chance (0..100 %), the flags, `included`, `mode` (`none`, `oneShotWait`, `oneShotRewound`, `looped`). Omitted properties keep their value; a value out of range refuses the whole run | `SoundDetails` |
| `sound.setSamples` | Action | Replaces the samples of a sound with a list of file names, in order (adds, removes and orders them in one step); `.wav` is added as Add sample does; names with a folder or invalid characters are refused | `SoundDetails` |
| `sound.assignId` | Action | Gives a sound a free id; it keeps its properties, samples and place in the list | `SoundDetails` |
| `sound.remove` | Action | Removes sounds by id without the confirmation of `sound.delete`; an unknown id refuses the whole run | `CatalogSummary` |
| `sound.setIncluded` | Action | Includes or excludes the given sounds for MAIN.SFX; the others keep their value | `CatalogSummary` |

Refusals (unknown id, taken id, out-of-range value, blank name, bad sample name, empty id list) are
`InvalidArguments` runs and change nothing.

Every `SoundDetails` and `CatalogSummary` answer carries a `Fingerprint`: sixteen hexadecimal digits of a SHA-256 over
the content of the sound (or of all sounds, in id order), computed by `SoundTool/Commands/SoundFingerprint.cs` from
`SoundState`. It changes whenever a property, a sample, an id or the set of sounds changes. No command takes a
fingerprint yet; refusing a stale one is the conflict check that builds on it.

Also:

- Every argument and answer field of the SoundTool agent commands has a `[Description]` (including the existing
  `sound.create`, `sound.select`, `catalog.list`), and the Actions that an agent can reach and had no description
  (`file.clearRecent`, `reference.unload`, `sound.reset`, `sound.play`, `sound.stop`, `sound.includeAll`,
  `sound.excludeAll`, `sample.delete`) got one in `SoundTool/Localization/SoundTool.json`. `Command(...)` in the
  contributor picks up a `<TitleKey>Description` text when it exists.
- `sound.create` and `sound.select` now share one helper (`AgentCommand`) with the new commands, which maps
  `ArgumentException` and `InvalidOperationException` of the view model to `InvalidArguments`.
- View model: `FindSound`, `ChangeSound`, `SetSamples`, `AssignId`, `RemoveSounds`, `SetIncluded`. Delete sounds and
  Include all / Exclude all share their code with the new operations; Add sample shares the `.wav` rule.
- The allow-list (`SoundToolAgentRules`) is by kind, so the new Query and Actions are in reach without a list change;
  only its remark was updated.

## Tests

Run on Linux at the wave 1 integration (`Tools/CloudSession/run-tests-linux.sh SoundTool.Tests`): `SoundFingerprintTests`
(three tests of the pure fingerprint logic, added at the integration when `SoundFingerprint` moved to
`SoundTool/Commands`) pass. The tests below start the view model on a WPF thread and fail on Linux for want of
`WindowsBase`; they need Windows and are listed in `Tools/CloudSession/linux-test-baseline.txt`.


`Tests/SoundTool.Tests`:

- `SoundToolCommandTests`: the command table has the six new ids; new tests
  `TheCommandsThatEditSoundsChangeOnlyWhatTheyAreGiven_AndAnswerTheNewState`,
  `TheCommandsThatEditSoundsRefuseAValueTheyCannotUse_AndChangeNothing`,
  `EveryCommandThatAnAgentCanReachSaysWhatItDoes`.
- The edit test also checks that the fingerprints of the sound and of the catalog change after `sound.edit` and that
  `sound.get` gives the same fingerprint as the last edit when nothing changed since.
- `SoundToolUndoTests.EveryCommandThatChangesTheCatalogUndoesAndRedoesThroughTheHost`: the five new Actions are in
  its table (apply, undo, redo, one step each).
- `SoundToolAgentBridgeTests`: the rule test checks the new ids are in reach.

## Not verified (Linux session)

- Apart from `SoundFingerprintTests`, the tests need the Windows Desktop runtime. Run on Windows:
  `dotnet test Tests/SoundTool.Tests -c Debug -p:Platform=x64`.
- The JSON schema the MCP client sees for the new records (descriptions, enum names, required `id`) was not looked at.
- `sound.assignId` replaces the item in `Sounds`; with the real window the DataGrid selection should follow the
  renumbered sound.

## Check by hand on Windows

- Open SoundTool, turn the agent bridge on, connect an MCP client, `list_commands`: the six commands appear with
  their descriptions and argument descriptions.
- Run `sound.edit` on the selected sound: the details pane updates, the title gets `*`, Edit > Undo is named
  "Undo Edit sound properties" and restores it.
- Run `sound.setSamples` on the selected sound with a reference project loaded: the samples list and the "Found in
  directory" column update.
- Run `sound.assignId` on the selected sound: the list shows the new id and the sound stays selected; undo brings the
  old id back.
- Run `sound.remove` on the selected sound: the selection moves to the first sound; undo restores it.

## Left out

- Saving and opening a catalog by path, and building or unpacking MAIN.SFX, stay Interactive (file dialogs and
  confirmations), so an agent cannot save its work. A file-writing agent form of them (for example `file.saveTo`
  with a path) is a separate decision about destructive commands and the permission defaults.
- No `sample.move`: `sound.setSamples` sets the order in one step.
- The approval prompt, settings, options UI and agent switch were not touched.
- `SoundSummary` (the answer of `sound.create` and `sound.select`) has no fingerprint of its own; `sound.get` gives one.

## Review fixes

- Added the fingerprint above to `SoundDetails` and `CatalogSummary` (the "Read back what changed" rule).
- `sound.setIncluded` is titled "Set MAIN.SFX inclusion of sounds", so the undo step reads right when it excludes.
- The contributor comment says that `sound.remove` moves the selection to the first sound when it removes the
  selected one.
- The SoundTool row of "Where it stands" in `docs/agents.md` lists the new commands.
