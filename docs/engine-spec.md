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

- **One section for each topic:** rooms, sectors, lights, cameras, textures (with the kinds of animated textures), options, objects and
  limits. Triggers, sounds, wads and enemy zones follow; until then their code compares versions as before.
- **One file for each engine.** The file of TR4 reads as a list of what TR4 can do. An engine that builds on another one names only its
  differences: TR1X from TR1, TRNG from TR4, TRNG CE from TRNG.
- **Only questions that somebody asks.** An answer comes in with its first caller.
- **Every answer is required.** TR1 to TR5 and TombEngine set each property (`required`), so a new question does not compile until it is
  answered for all of them. A new engine, such as a TR4X, is one new file.
- **An answer is a value, a list or a small rule.** Lists hold what a panel offers, such as the room types. Rules cover the few questions
  that need more, such as the slope that Lara slides on.

## Three kinds of answers

| Kind | Example | Where it lives |
| --- | --- | --- |
| The engine alone decides | A room can be quicksand | A property of the spec |
| The engine and the level decide | The highest flip group of TRX depends on `TrxUseAlternateGroups` | A property that is a function of the level settings |
| A number of the catalog | Rooms, objects, boxes | `Limits.xml`, read through the spec: `Limits` with an empty value for no limit, `LimitOf` for the number as the file has it |

TRX mixes the first engines, and many of its features are options. The player can change them, and a level builder can fix them in the
game flow file (`enforced_config`). Such a feature gets two answers, whether the engine has it and whether it is on by default. The
first version holds today's answers only. Reading `enforced_config`, or a list of TRX features in the level settings, is a feature of its own and
fits in without changing a caller, because such questions take the level settings from the start.

For TRX the spec also tells "the engine has it" from "the classic level file can hold it". Climbing in TR1X exists, but travels in the
file beside the level.

## What stays where it is

- The layout of a file stays in the reader, the writer or the compiler of that engine. It is no rule.
- The choice of a compiler, a launcher or a script profile stays one `switch` at one place each.
- The engines of TombIDE are data already.
- Names and messages for the user stay with the window, or beside their topic when the agent commands give them too (`LightNotes`,
  `FlybyFlagNames`). The spec holds the facts they are chosen by.

## Where two places disagree

Both answers are in the spec, and the name says who asks:

- The commands and the room panel offer different flip groups: `Rooms.MaxFlipGroup` and `Rooms.MaxFlipGroupInRoomPanel`.
- The room panel hides the sky and outside flags for TR1, and the commands set them for every engine: `Rooms.HasSkyAndOutsideInRoomPanel`.
- The original TR1 level file has no 16 bit texture pages, but TR1X uses the option to dither them: `Textures.LevelFileHas16BitPages`, and
  `Dither16BitTextures` in the list of used options.

## How it is moved without a change of behavior

1. **The golden tables come first.** They hold what the code answers today, for each engine, faults included. They were written by
   running the code. No line of them changes during the move.
2. **The spec is filled from the tables,** and the tests compare them: `EngineRulesGoldenTests` asks the spec itself, and
   `EngineAnswersTests` the commands and windows of each program.
3. **The callers move topic by topic,** first the data, then the compilers, then the programs. Where two places disagree today, both answers
   stay: the compiler that asks nothing goes on asking nothing.
4. **The old helpers go** when nobody calls them. The `Supports...` methods of `TRVersion` and the helper classes for rooms, cameras, lights,
   options, object properties, flip groups and animated textures are gone.
5. **A guard test** counts the comparisons of versions outside the spec and the file formats. The count can only go down
   (`EngineComparisonRatchetTests`).

Wrong answers are corrected afterward, each in a commit of its own that changes the golden table on purpose. The list is in
[engine-corrections.md](engine-corrections.md).

## Alternatives that were not taken

- **JSON or XML for all rules.** The compiler would no longer find a missing or misspelled answer. The limits stay in XML, because
  builders and other tools know that file.
- **A class for each engine that overrides methods.** The answers of one question would be spread over eleven classes with code in them.
- **Better helper methods beside the old ones.** Everybody can still compare versions, which is how the copies came about.
