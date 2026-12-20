# AG-19: what can be placed

Branch `agents/AG-19`, cut from `9ca71faa`. Built and compiled on Linux only.

## What was built

One Query, on the allow-list in `TombEditor/Agent/TombEditorAgentRules.cs` (right after `objects.get`):

| Id | Group | Arguments | What it answers |
|---|---|---|---|
| `placeables.list` | Placeables (new, category "Wads") | `kind?` (moveable, static, spriteSequence), `category?`, `name?` (substring of the name or the Tomb Engine slot, ignoring case), `includeInternal` (false), `offset` (0), `limit` (50, from 1 to 200) | the engine; one page of the moveables, static meshes and sprite sequences of the loaded wads, each with kind, `itemId` (what `objects.add` takes), catalog name, category, the catalog's own category text, the Tomb Engine slot (classic levels), the index of the wad the level takes it from (as `level.summary` lists the wads) and how many wads have it, and the sprite count of a sequence; `total` matches, `offset`, `remaining` after the page; counts by category over the whole wads; a fingerprint |

No dialog, no selection, no undo step (it changes nothing). A bad page (`limit` outside 1 to 200, negative `offset`) ends as invalid arguments.

### Where the categories come from

Categories: lara, enemy, pickup, keyItem, puzzleItem, keyHole, puzzleHole, switch, door, trap, vehicle, aiObject, shatterable, internal, other. They are read from catalog data the editor already loads, never from a per-object list:

1. the `category` attribute of the engine catalog (`TrCatalog.GetMoveableCategory`/`GetStaticCategory`, which the content browser shows), when its text names one of the categories ("Enemy", "Key item", "Shatterable"). No catalog entry has a `category` attribute today, so this path is dormant until the catalog team adds them;
2. the `ai` and `hidden` flags of the engine catalog (aiObject, internal), and slot 0 (lara);
3. the property catalog of Tomb Engine (`LuaPropertyCatalog`, `Catalogs/TEN Property Catalogs`): a slot with properties of the category "Enemy Parameters" is an enemy, "Trap parameters" a trap, a "Vehicle..." category a vehicle;
4. the naming families of the slots that every engine shares: KEY_ITEM, PUZZLE_ITEM, KEY_HOLE, PUZZLE_HOLE/PUZZLE_DONE, any SWITCH, any DOOR/DOORS/TRAPDOOR, any other ITEM (pickup);
5. other.

A classic moveable is read through the Tomb Engine slot that its catalog maps it to (the `ten` attribute), so TR1's "Wolf" is an enemy (WOLF has enemy parameters) and "Small medipack" a pickup (SMALLMEDI_ITEM). Statics: the catalog category, else shatterable (catalog `shatter`, or a Tomb Engine wad's `Shatter` flag, as the content browser does), else other. Sprite sequences are other.

Count of catalog moveables per category with the current catalogs (a survey run, not a test):

- TR1: lara 1, enemy 23, pickup 11, keyItem 6, keyHole 4, switch 2, door 11, trap 1, internal 21, other 60
- TR2: enemy 35, pickup 18, keyItem 4, puzzleItem 4, keyHole 4, puzzleHole 8, switch 5, door 12, trap 8, vehicle 2, internal 31, other 77
- TR4: enemy 32, pickup 45, keyItem 28, puzzleItem 28, keyHole 12, puzzleHole 24, switch 18, door 24, vehicle 5, aiObject 9, internal 72, other 218
- TombEngine: enemy 124, pickup 87, keyItem 48, puzzleItem 48, keyHole 16, puzzleHole 32, switch 36, door 59, trap 15, vehicle 9, aiObject 8, internal 85, other 427

The weak spot is traps: only the 15 slots that the Tomb Engine property catalog gives trap parameters are traps (none in TR4). Spikes, boulders, blades and darts are "other". The descriptions tell the agent so. The clean fix is data: `category="Trap"` (or "Enemy", ...) on the catalog entries, which this query already reads first.

### Files

- `TombLib/TombLib/LevelData/Analysis/Placeables/` (namespace `TombLib.LevelData.Analysis.Placeables`, pure, no UI, no NLog): `PlaceableCategory`, `PlaceableKind`, `Placeable` (record), `PlaceableCategories` (the rules above), `PlaceableObjects.Of(LevelSettings)` (the list: each object once, from the first loaded wad that has it, as `LevelSettings.WadGetAll*` do; unloaded wads offer nothing and keep their index).
- `TombEditor/Commands/Placeables/`: ids, arguments, answer records (every field described), `IPlaceablesServices`/`PlaceablesServices` (filters, page, fingerprint), `PlaceablesCommandContributor` (claims no legacy command). Registered in `TombEditorServiceCollectionExtensions`.
- English texts: new `Placeables` block in `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`.
- Shared files touched with only the needed lines: `TombEditorAgentRules.cs` (id plus a mention in the remarks), `TombEditorServiceCollectionExtensions.cs`, `TombEditorAgentRulesTests.cs` (query set, one strict run), `Goldens/AgentCommands.txt` (one new block), `Tests/TombLib.Tests/TombLib.Tests.csproj` (links `Tests/Shared/InMemoryWad.cs`), `Tools/CloudSession/linux-test-baseline.txt` (the four new WPF-bound tests).

## Tests

Run on Linux:

- `Tests/TombLib.Tests/LevelData/Analysis/Placeables/PlaceableObjectsTests.cs` (new, 3 tests): categories of a Tomb Engine wad from each source; a TR1 wad read through the Tomb Engine slots; one entry per object from the first loaded wad, an unloaded wad keeping its index, shatter flag of a Tomb Engine static, sprite counts. All pass.
- The whole of `TombLib.Tests`: no failure outside `linux-test-baseline.txt` (the layering tests, which check `LevelData/Analysis/`, pass).

Need Windows (WPF), not run:

- `Tests/TombEditor.Tests/Composition/PlaceablesQueryTests.cs` (new): the group row and English texts, pages of key items (`total`, `offset`, `remaining`), internal objects left out unless asked, the name filter, the kind filter, the category counts, and refusals of a bad page.
- `TombEditorAgentRulesTests` (all of it, including the strict run of `placeables.list` and the golden).
- The golden block of `placeables.list` in `Composition/Goldens/AgentCommands.txt` was generated on Linux with a scratch tool calling `CommandDescriptor.Create` for the id (the same call the contributor makes); the same tool reproduced the existing `eventSets.list` block byte for byte. `TE_UPDATE_GOLDENS=1` could not run here.

## Check on Windows

1. Run `Tests/TombEditor.Tests` (`PlaceablesQueryTests`, `TombEditorAgentRulesTests`, `LocalizationKeyTests`, `CommandGroupSeamTests`). If the agent golden differs, regenerate it with `TE_UPDATE_GOLDENS=1` and check that only the `placeables.list` block changed.
2. Open Tomb Editor with a level that has wads and the command palette: "List placeable objects" appears under "Wads". Nothing else in the UI changes.

## Left out

- Room sprites: `objects.add` with kind sprite cannot choose the sequence or frame, so the list gives sprite sequences for information only (the description says room sprites are TR1 and TR2 only). Choosing the sprite belongs with the object commands.
- No catalog file was edited (they are curated outside). Catalog findings for that team: no entry has a `category` attribute, so classic traps cannot be told from other objects; the TR1 catalog maps its puzzle items and holes to `PUZZLE_ITEM_1`, `PUZZLE_HOLE_1`, `PUZZLE_DONE_1` and so on, which the Tomb Engine catalog does not know (it names them `PUZZLE_ITEM1`), so those TR1 slots have no Tomb Engine slot and come out as other.
- The status table in `docs/agents.md` was not updated; that file belongs to the coordinator.

## Library candidates (IDEKit)

- **Paged answers in `Nickelony.Toolkit.Commands`.** A small shared shape for bounded lists: an arguments part (`offset`, `limit` with a per-command maximum, validated by the runner as invalid arguments) and an answer part (`total`, `offset`, `remaining`), with the schema descriptions written once. It is general: any app that serves a growing list to an agent needs it, and the MCP layer already tells the agent to "ask for less data, for example with a filter or a page" when an answer is too large (`CommandMcpToolResultFactory`), but offers no page type. The suite side would switch in `PlaceableListArguments`/`PlaceableListResult` and the checks at the top of `PlaceablesServices.List`. As IDEKit has not shipped, the proposal could also let `CommandMcpServerOptions` name the page arguments so the bridge can say how to ask for the next page.
