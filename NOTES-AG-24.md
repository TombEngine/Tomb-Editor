# NOTES: AG-24, level-building guide

Branch `agents/AG-24`, cut from `38d2da52e`. Built and tested on Linux only.

## What was built

### The guide (`docs/level-building-guide.md`)

A compact guide for agents (about 16 KB, read once per session): how to work (orient, shape, join, check, place,
light), a table of the movement limits of the level with the engine value and source of each, then corridors,
doorways and crawlspaces; steps, ledges and drops; jumps; slopes that slide; ladders (climbable walls); monkey
swings; water; doors with their triggers; and lighting craft. Each part names the agent commands that make it
(`build.*`, `rooms.*`, `sectors.set-flag`, `triggers.add`, `lights.*`, ...) and the queries that check it
(`space.sector`, `space.route`, `space.jump`, `rooms.map`, `view.look`, `lights.check`).

The movement limits are written as placeholders (`{{stepHeight}}`, `{{headroom:clicksUp}}`, ...) under the names
`rules.get` answers them with, and are filled from the level's movement setting (AG-23) when the guide is served,
so the guide follows a builder who changed the limits. Engine facts that no setting changes are written plainly with
the file and function they were read from.

### The command

| Id | Kind | What it does |
| --- | --- | --- |
| `rules.guide` | Query | Answers the guide in Markdown with the movement limits of the level filled in (`MovementProfile.ForGame` of the level's game version), the list of sections (id and title), the game version, whether the limits are the defaults, and a fingerprint. `section` (optional) answers one section; an unknown id is an invalid argument that lists the ids. |

On the allow-list as recommended (`TombEditorAgentRules`, a query). The bridge instructions
(`TombEditorAgentDefinition.Instructions`) tell the agent to read `rules.guide` once before it builds or lights.

Files:

- `TombEditor/Commands/LevelGuide/`: `LevelBuildingGuide` (pure: sections by `## ` heading, placeholder fill;
  formats: default `384 units (1.5 clicks)`, `clicksUp`, `clicksDown`, gaps in sectors, a crawl height of TR1/TR2
  reads as none; an unknown placeholder or format throws `FormatException`), `LevelGuideSection`,
  `LevelGuideCommandIds`, `LevelGuideArguments`, `LevelGuideAnswer`, `ILevelGuideServices`, `LevelGuideServices`
  (reads the level through `ILevelContext` from the `EditorAccessor`, one place), `LevelGuideCommandContributor`
  (category Rules, claims nothing).
- `TombEditor/TombEditor.csproj`: the docs file is an `EmbeddedResource` (logical name
  `TombEditor.Commands.LevelGuide.level-building-guide.md`), so the text lives only in `docs/`.
- Shared files, only the lines needed: `TombEditorServiceCollectionExtensions` (a using and three lines),
  `TombEditorAgentRules` (a using, one id, a few words in the remarks), `TombEditorAgentDefinition` (two lines of
  instructions), `TombEditor.json` (a `LevelGuide` block), the golden `AgentCommands.txt` (one block after
  `rules.reset-movement`), `TombEditorAgentRulesTests` (a using, the id among the queries, one run).

### Engine facts checked for the guide

Read in TRX (`/home/user/lostartefacts/trx`, `src/trx/game/...`) and TombEngine (`TombEngine/...`, v2.0.2):

- **Sun lights per room: no engine limits them.** What differs is how a moveable takes them:
  - TR3: one sun only, the last sun in the room's light list (`M_CalculateLightSmoothed`, TRX
    `game/output/lights/tr3.c`; the loop keeps overwriting `sun_light`).
  - TR4: the first 21 lights of the room, suns included (`M_CreateLightList`, `M_MAX_ITEM_LIGHTS` 21 in TRX
    `game/output/lights/tr4.c`, a port of the original `CreateLightList`), staged up to 48
    (`OUTPUT_TR4_MAX_STAGED_LIGHTS`, `game/output/lights/priv.h`).
  - TombEngine: the 8 brightest lights (`CollectLights`, `Renderer/RendererFrame.cpp`; `MAX_LIGHTS_PER_ITEM`,
    `Renderer/RendererEnums.h`); a sun only from the item's own room (or the room it just left), with no distance
    test, at `Intensity * Luma(Color)`.
  - TR1/TR2: no sun type in the item lighting (`game/output/lights/tr12.c`); the compiler drops sun lights from the
    lights it writes for moveables (`ConvertLights`, `TombLib/TombLib/LevelData/Compilers/Rooms.cs`), while the
    baking puts them in the room colors.
  - The guide therefore says: use one sun per room (`lights.set-room-sun` refuses a room with more than one).
- Slides: `MAX_SLOPE` 2 (`game/rooms/const.h`, `Lara_Col_TestSlide` in `game/lara/col/land.c`); TombEngine
  `DEFAULT_STEEP_FLOOR_SLOPE_ANGLE` 36 degrees (`Game/collision/collide_room.h`); swamp rooms do not slide.
- Ledges: `M_IsLowVault` 2-3 clicks, `M_IsHighVault` 4-7 clicks, `M_MIN_CLEARANCE` 730 above, `M_IsLadderVault`
  (TRX `game/lara/col/vault.c`); TombEngine vault into a crawlspace `TestLaraVault1StepToCrouch` and the 2 and 3
  step tests (`Game/Lara/lara_tests.cpp`, the latter only with `CrawlExtended`).
- Crawl floor: `M_CRAWL_BAD_POS` 255 (`game/lara/col/crouch.c`), TombEngine `CRAWL_STEPUP_HEIGHT` (`lara.h`).
- Climbable walls: the flag of the sector Lara is in for the way she faces (`M_TestSectorTrigger`,
  `game/rooms/floor_data.c`).
- Monkey swings: `M_MONKEY_CEILING_SHIFT` 50 and `M_MONKEY_HEIGHT` 600 (`game/lara/col/monkey.c`),
  `M_TryMonkeyGrab` (`game/lara/col/jump.c`); TombEngine `CanGrabMonkeySwing` with `LARA_HEIGHT_MONKEY` 850
  (`Game/Lara/PlayerContext.cpp`).
- Water: `LARA_SWIM_DEPTH` 730 (`game/lara/const.h`), `M_WADE_DEPTH` 1 click from TR3, 1.5 before
  (`game/lara/control.c`), TR1 has no wading (TRX option `enable_wading`); TombEngine `SWIM_WATER_DEPTH` 704 and
  `WADE_WATER_DEPTH` 384 (`Game/Lara/lara.h`); air 1800 frames at `LOGIC_FPS` 30.
- Grab needs a wall below the edge: `M_TestHangJump` (`game/lara/col/jump.c`, `COLL_FRONT`).
- Doors: the rotation rules cited by AG-22 (`Door_Initialise`, `InitializeDoor`).
- The movement defaults are those of `MovementProfile.Default` (AG-12/AG-23) with their sources.
- Jumps: the owner's rules of thumb (1 sector easy, 2 lands, 3 grabs) are the defaults; the animation-derived reach
  (slightly over 3 with a grab) is stated next to them. Nothing in the editor measures it from the wad.

## Tests

Run on Linux (`Tools/CloudSession/run-tests-linux.sh TombEditor.Tests -- --filter "FullyQualifiedName~LevelGuide"`),
all pass: `Tests/TombEditor.Tests/Commands/LevelGuide/LevelBuildingGuideTests.cs` (6 tests: every placeholder of
the shipped text is filled for every game version; a changed profile changes the text; TR2 reads no crawl height;
every command the guide names, in a family of agent commands, is on the agent lists; every section reads alone and
starts with its heading; an unknown placeholder or format throws).

Also on Linux: `TombLib.Tests` with `RepositoryHygiene|Architecture` (15, pass). A full `TombEditor.Tests` run had
1270 failures, all of them platform failures (WPF, System.Xaml, COM, System.Drawing); none is in the new tests and
none comes from the change. Many are newer than `linux-test-baseline.txt`, which predates waves 2 and 3.

Need Windows (WPF):

- `TombEditorAgentRulesTests`: the golden `AgentCommands.txt` (the new block was generated on Linux with
  `CommandDescriptor.Create<LevelGuideArguments, LevelGuideAnswer>`, and the same code reproduces the `rules.get`
  block byte for byte), the run of `rules.guide` with `{"section": "jumps"}`, the recommended list.
- `LocalizationKeyTests` (the `LevelGuide.Read` keys).

## Check by hand on Windows

- Run `TombEditor.Tests`. If `TheListOfTheCommandsOfAnAgentIsPinned...` fails on the new block, regenerate with
  `TE_UPDATE_GOLDENS=1`.
- Command palette: "Level-building guide" in the Rules category.
- Through the bridge: `rules.guide` (whole text, the limits filled), `rules.guide {"section": "water"}`,
  `rules.set-movement {"grabGap": 3.2}` then `rules.guide {"section": "jumps"}` shows 3.2 sectors; a TR2 level shows
  no crawl height.
- Read the guide once as a builder: the rules of thumb and engine facts it states.

## Not verified

- Nothing ran in the editor or over the pipe.
- The reach of a monkey swing ceiling: Lara grabs when her head meets the ceiling in a jump, so the highest
  ceiling she reaches depends on the animations. The guide gives only the room she needs (more than 850 units) and
  says to check a new height in the game.
- TR5: no TR5 engine source was available; the guide says so for sun lights. TR4 facts come from the TR4 port in
  TRX, not from the original TR4 code.
- Which of the TRX constants hold for TRNG and TR5 beyond what the owner states (same movement rules).

## Gaps found (not built, out of this item)

- **No agent command sets the room type** (water, quicksand, rain, snow): `rooms.get` reads `water`, but nothing
  writes it. The guide tells the agent to ask the user to set Water in the room options. A `rooms.set-type`
  (type and strength, one undo step) would close it; AG-52's walkthrough will need it for any pool.
- **No agent command sets room tags**: the lighting assistant reads the tag `dark`; the guide uses `darkRooms` and
  `meantToBeDark` instead.

## Left out

- `docs/agents.md` ("Where it stands") was not changed: it is the coordinator's merge.
- Texturing craft: not part of the item.

## Library candidates (IDEKit)

**MCP resources and prompts in `Nickelony.Toolkit.Commands.Mcp`.** The server answers tools only
(`CommandMcpServer` sets the tools capability; there is no `resources/*` or `prompts/*`), so the guide is served as
the query `rules.guide`. This extends the resource proposal of AG-32's notes with prompts:

- API: `CommandMcpServerOptions.Resources` (fixed resources: URI, name, title, description, MIME type, and an async
  read callback `Func<Uri, CancellationToken, Task<CommandMcpResourceContents>>` that runs on the handler thread of
  the runner, as the commands do), `ResourceTemplates` (a URI template with a list callback), and `Prompts` (name,
  title, description, arguments with descriptions, and `Func<IReadOnlyDictionary<string, string>, CancellationToken,
  Task<CommandMcpPromptResult>>` answering messages), with the `resources` and `prompts` capabilities and
  `listChanged`, and an exposure predicate like the command rule. Resources and prompts only read, so no approval.
  `TombLib.Workbench`'s `AgentBridgeOptions` passes them through.
- General purpose: any app that serves reference text or a how-to to an agent (help pages, an API reference, a style
  guide) wants every MCP client to see it in the client's own resource or prompt UI rather than as a tool.
- This adds members to the options record and capabilities to the server; nothing existing breaks.
- Where the suite would switch: `LevelGuideCommandContributor` would also register the resource
  `tombeditor://guide/level-building` (and a template `.../{section}`) and a prompt `build-level` whose message is
  the rendered guide, all reading `LevelGuideServices.Read`; `rules.guide` can stay for clients without resources,
  or go.
