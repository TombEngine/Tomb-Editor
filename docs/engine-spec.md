# One spec for each engine

What an engine can do is answered in one place, by a name that says what is asked. Before the spec about 550 places in the suite
depended on the engine version, and they asked about 100 different questions. Some questions had up to 12 copies, and some copies disagreed.

## The model

`EngineSpec` describes one engine. It is in `TombLib.Data`, in `LevelData/Engines/`, and the engines are in `Specs/` below it. The code
asks it and does not compare versions:

```csharp
EngineSpec engine = level.Settings.Engine;

if (engine.Rooms.HasLensFlareSwitch) ...
int groups = engine.Rooms.MaxFlipGroup(level.Settings);
```

- **One section for each topic:** rooms, sectors, Lara, lights, cameras, textures (with the kinds of animated textures), options, objects, sounds
  (where the samples are, and how many numbers a sound can have), enemies (what joins the pathfinding boxes, and which zones are searched),
  triggers (their types and targets, and which of their values the game reads), wads (what their objects can have, and the slots that are known by number),
  files (the extension of a level file, its scripts, and the sound catalog and the samples that a level starts with) and limits.
- **One file for each engine.** The file of TR4 reads as a list of what TR4 can do. An engine that builds on another one names only its
  differences: TR1X from TR1, TRNG from TR4, TRNG CE from TRNG.
- **Only questions that somebody asks.** An answer comes in with its first caller.
- **Every answer is required.** TR1 to TR5 and TombEngine set each property (`required`), so a new question does not compile until it is
  answered for all of them.
- **A new engine, such as a TR4X, gets a file of its own** that says what it does differently. It also needs its number in `TRVersion.Game`, an
  arm in `EngineSpec.Of` (`EngineSpecTests` fails without it), a place in `TRVersion.Native` and the groups (`IsNG`, `IsTRX`), the engine
  catalogs, a compiler, and a look at the few comparisons that `EngineComparisonRatchetTests` names.
- **A number that names no engine** is an error of the code that asks (`EngineSpec.Of` throws). Only a file can hold one, from damage or from a
  newer version of the suite. Code that reads such a number asks `EngineSpec.OfOrUnknown`, as `LevelSettings.Engine` does: the file opens
  and can be given an engine (`UnknownEngine`). A `.prj2` with an unknown number of 1 or higher is refused with a message.
- **An answer is a value, a list or a small rule.** Lists hold what a panel offers, such as the room types. Rules cover the few questions
  that need more, such as the slope that Lara slides on.

## Three kinds of answers

| Kind | Example | Where it lives |
| --- | --- | --- |
| The engine alone decides | A room can be quicksand | A property of the spec |
| The engine and the level decide | The highest flip group of TRX depends on `TrxUseAlternateGroups` | A property that is a function of the level settings |
| A number of the catalog | Rooms, objects, boxes | `Limits.xml`, read through the spec: `Limits` with an empty value for no limit, `LimitOf` for the number |

A spec can name a limit itself (`OwnLimits`), which then counts before the catalog. The catalogs are curated outside this repository, and
`TrCatalog` gives a TRX game the limits of its classic game where its own catalog has none. The specs of TRX name all of them (`TrxLimits`), so a new limit of a
classic game does not reach TRX.

TRX mixes the first engines, and many of its features are options. The player can change them, and a level builder can fix them in the
game flow file (`enforced_config`). Such a feature gets two answers, whether the engine has it and whether it is on by default. The
first version holds today's answers only. Reading `enforced_config`, or a list of TRX features in the level settings, is a feature of its own and
fits in without changing a caller, because such questions take the level settings from the start.

The spec says what an engine can do, not what its level file holds. Climbing in TR1X exists, but the level file is that of TR1, and the climbable
walls travel in the file beside it. So the code that writes a level file asks the engine whose file it writes (`EngineSpec.LevelFileEngine`),
not the engine of the level. The code that writes the data of TRX asks the same engine: it adds what the file cannot hold.

## What stays where it is

- The layout of a file stays in the reader, the writer or the compiler of that engine. It is no rule. Where the classic compilers share a
  method, the differences between their files are in `ClassicFileFormat` in `TombLib.Compilers`, one entry for each file.
- The choice of a compiler, a launcher or a script profile stays one `switch` at one place each. The classic compiler chooses the writer of the
  level file in `LevelCompilerClassicTR.WriteLevel`.
- The groups of the engines (`Native`, `IsNG`, `IsTRX`) stay with the enumeration, and so does the choice of the engine that a level gets from its wads.
- A file in a library below the specs, such as `TrCatalog` or `LuaPropertyCatalog`, cannot ask them. The guard test names the comparisons that stay there.
- The engines of TombIDE are data already.
- The spec has the name of an engine for a text (`Name`), and a message that says which engines can do something lists them from the specs
  (`EngineNames`): the refusals of dynamic shadows, of the scale of a static mesh, of the mirror of a portal and of the glide out of a camera. Other names and
  messages for the user stay with the window, or beside their topic when the agent commands give them too (`LightNotes`, `FlybyFlagNames`). The spec holds the
  facts they are chosen by.

## Where two places disagree

Both answers are in the spec, and the name says who asks:

- The commands and the room panel offer different flip groups: `Rooms.MaxFlipGroup` and `Rooms.MaxFlipGroupInRoomPanel`.
- The room panel hides the sky and outside flags for TR1, and the commands set them for every engine: `Rooms.HasSkyAndOutsideInRoomPanel`.
- Script IDs are shown, given to placed objects, given to pasted rooms and given on request in different engines: `Objects.ShowsScriptIds`,
  `GivesNewObjectsScriptIds`, `GivesPastedRoomsScriptIds` and `GivesScriptIdsOnRequest`.

## How it is moved without a change of behavior

1. **The golden tables come first.** They hold what the code answers today, for each engine, faults included. They were written by
   running the code. No line of them changes during the move.
2. **The spec is filled from the tables,** and the tests compare them: `EngineRulesGoldenTests` asks the spec itself,
   `EngineAnswersTests` the commands and windows of each program, and `EngineLevelGoldenTests` compiles one level for each engine and compares
   its file part by part.
3. **The callers move topic by topic,** first the data, then the compilers, then the programs. Where two places disagree today, both answers
   stay: the compiler that asks nothing goes on asking nothing.
4. **The old helpers go** when nobody calls them. The `Supports...` methods of `TRVersion` and the helper classes for rooms, cameras, lights,
   options, object properties, flip groups and animated textures are gone.
5. **A guard test** finds the comparisons of versions outside the spec and the file formats. Only the places that it names, each with
   its reason, may have one (`EngineComparisonRatchetTests`).

Wrong answers are corrected afterward in a pull request of their own, each in a commit that changes the golden table on purpose. The list, and
what must be checked before an entry is corrected, is in
[engine-corrections.md](engine-corrections.md).

## Alternatives that were not taken

- **JSON or XML for all rules.** The compiler would no longer find a missing or misspelled answer. The limits stay in XML, because
  builders and other tools know that file.
- **A class for each engine that overrides methods.** The answers of one question would be spread over eleven classes with code in them.
- **Better helper methods beside the old ones.** Everybody can still compare versions, which is how the copies came about.
