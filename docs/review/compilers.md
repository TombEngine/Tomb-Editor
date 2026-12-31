# Final review: compilers, TombLib, TombLib.Updates, NgXmlBuilder, LuaApiBuilder, SharedSources, Tools

## Verdict

- Can ship. No blocker. Four serious errors, all small to fix; all four were in the baseline already.
- Debt of the compilers: **medium**, and it sits in the old files: the two texture managers (1,241 and 1,725 lines), the two `Rooms.cs`, the writers and `Structs.cs`.
- The extracted parts (Objects, Geometry, Lighting, TexturePacking, WadConversion, Pathfinding, Collision) are good: small, rules objects per engine, documented.
- TombLib.Updates, UserData, SharedSources: **light**, in good shape. LuaApiBuilder: light. NgXmlBuilder and Tools were only looked at in part.
- `TombLib/TombLib` still has a reason (SkiaSharp, renderer support, input, application support), but it is a remainder of 33 files and not one subject. See 22.
- The weak spot of the compilers is limits: some values wrap silently, others stop the compile with a bare "Arithmetic operation resulted in an overflow".

`C/` stands for `TombLib/TombLib.Compilers/LevelData/Compilers/`. "Upstream" means that the baseline 9bb7f6987 did the same. All line numbers are of 393577b4e.
Everything here comes from reading; nothing was built or run.

## Findings

### 1. The size of the room geometry is cut to 16 bits
- Kind: error, upstream. Severity: serious. Proven. Effort S. When: before the merge.
- Where: `C/Structs.cs:319` (written at `:323`), `:407`, `:490`, `:590`.
- Wrong: the number of words of a room is cast to `ushort` and written over a placeholder of 4 bytes. A room with more than 65,535 words gets a wrong size without any message. Example: 2,800 quads of imported geometry that share no vertices are 11,200 vertices of 6 words and 2,800 faces of 5 words, together 81,200 words. TRX reads 32 bits and compares them with what it read (`trx/game/level/sections/rooms.c:118, 218-220`).
- Suggestion: write a `uint`.
- Risk: none for levels that fit, their bytes stay the same.

### 2. A cancelled classic compile can be reported as a success
- Kind: error, upstream. Severity: serious in the batch build and for agents, none in the compile window. Proven. Effort S. When: before the merge.
- Where: `C/LevelCompilerClassicTR.cs:118` (last check), `:160`; `TombEditor/BatchBuild/EditorLevelBuilder.cs:84-107`; `LevelBuildServices.Compile`.
- Wrong: after line 118 a cancel does not throw. Line 160 sets `_compiledSuccessfully` to false, the compiler still says "Output file" and returns statistics, and `Dispose` deletes the new file. The callers report success while the old level file stays in place. The compile window is safe because the dialog throws after the operation. TombEngine throws after its write (`C/TombEngine/LevelCompilerTombEngine.cs:146`).
- Suggestion: `cancelToken.ThrowIfCancellationRequested();` before line 160, then set the flag to `true`.
- Risk: very low.

### 3. Texture areas with equal pixels but another shape are merged
- Kind: error, upstream, both compilers. Severity: serious (wrong textures, no message). Proven by reading. Effort S. When: after.
- Where: `C/Util/TexInfoManager.cs:801-820` (key at `:807`), `C/TombEngine/TombEngineTexInfoManager.cs:1059` (key at `:1065`).
- Wrong: the key is a hash of the pixel bytes only, without width and height. Solid areas of 64x16, 16x64 and 32x32 pixels in one color have the same bytes, so they count as one. The faces keep their relative corners in a parent of another shape and show the neighbours on the page. Not in fast mode.
- Suggestion: key with (hash, width, height).
- Risk: levels with such areas get other bytes, on purpose; all others stay the same. A golden test may need an update.

### 4. Counts of dispatches and animation commands include entries that are left out
- Kind: error, upstream, classic only. Severity: serious, rare input. Proven. Effort S. When: after.
- Where: `C/Wad.cs:446` against the `continue` at about `:455`; `C/Wad.cs:388` against `:407-408`.
- Wrong: a dispatch to a nonexistent animation is skipped with the warning "It will be removed", but `NumAnimDispatches` still counts it; TombEngine-only commands are skipped, but `NumAnimCommands` still counts them. The engine then reads the entries of the next state change or animation. Input: a wad with a broken dispatch, or a wad with TombEngine commands in a classic level.
- Suggestion: count what was written.
- Risk: low; only affected levels change. The TombEngine compiler is not affected.

### 5. Every TombEngine compile warns that the engine is too old
- Kind: error. Severity: minor, but every tester sees it. Proven, unless an engine 2.1 is released together with the suite. Effort S. When: before the merge.
- Where: `C/TombEngine/LevelCompilerTombEngine.cs:572-590`; `Directory.Build.props` (`Version` 2.1); engine `TombEngine/version.h:3-6` (2.0.2).
- Wrong: the version of the engine is compared with the version of the editor assembly. The suite went from 2.0.1 to 2.1, the newest engine source is 2.0.2, so the user is told to update to an engine that does not exist. The engine logs "Level version is different" as well (`Specific/level.cpp:1573-1585`).
- Suggestion: compare with a constant "engine version this level format is for" and write that to the header.
- Risk: the header holds the version, so its bytes change; decide together with the engine team. Missing: the release plan of the engine.

### 6. Large TombEngine levels stop at 65,535 trigger words although the format allows more
- Kind: error, upstream. Severity: minor. Proven. Effort S. When: after.
- Where: `C/TombEngine/FloorData.cs:125`.
- Wrong: `checked((ushort)...)` for a field that is an `int` (`C/TombEngine/Structs.cs:76`, written `:453`) and is read as int32 (`level.cpp:1110`). The compile ends with a bare overflow message.
- Suggestion: remove the cast. Risk: none, bytes stay the same.

### 7. Floor data over the classic limit: silent wrap or a message nobody understands
- Kind: error. Severity: minor. Proven. Effort S. When: after.
- Where: `C/FloorData.cs:354`, `:357`, `:361`.
- Wrong: with aggressive packing the index is `(ushort)Sum(...)` and wraps silently above 65,535, so sectors get the triggers of others; the `checked(index)` at 357 does nothing. Without packing, line 361 throws "Arithmetic operation resulted in an overflow". The sum also runs over all entries for each new one (quadratic).
- Suggestion: a running offset, and one error that names the limit and says that packing may help.
- Risk: none for levels that fit.

### 8. Other limits end in a bare overflow message
- Kind: error, upstream. Severity: minor. Proven. Effort M. When: after.
- Where: `C/Wad.cs:334-401, 444-446`, `C/Ng.cs:82`, `C/Tr4.cs:138`, `C/Tr5.cs:144`.
- Wrong: the checks are right, but the user does not learn which object or limit is meant. `FrameSize` (byte, `:379`) is reached by an object with many meshes.
- Suggestion: one helper `LimitGuard.ToUInt16(value, "animation commands of X")` that throws a clear message.
- Risk: none.

### 9. A room with more than 65,536 vertices only gets a warning
- Kind: error, upstream. Severity: minor. Proven. Effort S. When: after.
- Where: `C/Rooms.cs:586-588`; the counts and indices are 16 bits.
- Wrong: the vertex count and the face indices wrap, the level is broken, the compile says success.
- Suggestion: throw above 65,535, keep the warning for the engine limit below.
- Risk: none for valid levels.

### 10. The new level file does not replace the old one in one step
- Kind: error, upstream. Severity: minor. Proven. Effort S. When: after.
- Where: `C/LevelCompiler.cs:23-34, 45-62`.
- Wrong: `File.Delete`, then `File.Move`. If the old level is open in the game, the exception leaves the `.tmp` behind; if the move fails, the old level is gone. The commit throws out of `Dispose`. `_backup` is the same path as `_finalDest`: there is no backup, though the name and two comments say so. An output name that ends in `.tmp` is its own temporary file.
- Suggestion: an explicit `Commit()` with `File.Move(source, target, overwrite: true)`; `Dispose` only deletes the temporary file; remove `_backup`.
- Risk: low.

### 11. Objects in several wads: the last Lua properties win, the editor shows the first
- Kind: error. Severity: minor. Proven. Effort S. When: after.
- Where: `C/TombEngine/LevelCompilerTombEngine.cs:431-488` (`:445`, `:461`, `:471`, `:488`); `C/Trx.cs:441-457`; against `LevelSettings.WadTryGetMoveable`.
- Wrong: editor and compiler take an object from the first wad that has it, but the default properties of a later wad overwrite the first ones. In TRX one edit per wad is written and the last is applied last.
- Suggestion: go through `WadGetAllMoveables()` and `WadGetAllStatics()`.
- Risk: levels with such duplicates change.

### 12. A TRX sound with 16 or more samples breaks the sound block
- Kind: error. Severity: minor (rare). Proven. Effort S. When: after.
- Where: `C/Wad.cs:661-677` returns before `SoundInfoSampleLimit.Check`; `C/Trx.cs:394-415`; the reader is `trx/game/inject/common.c:322`.
- Wrong: the count goes into 4 bits, but all samples are written, so TRX reads the rest of the block at the wrong place.
- Suggestion: call the same check in `GenerateTrxSFXData`. Risk: none.

### 13. A custom bump map never loads in the TombEngine compiler
- Kind: error, upstream. Severity: minor. Proven by reading. Effort S. When: after.
- Where: `C/TombEngine/TombEngineTexInfoManager.cs:1267-1283`, load at `:1272`.
- Wrong: when `tex.BumpPath` is set and no normal map was found, the code loads `materialData.NormalMap`, which is empty in exactly that case. The user always gets "Error while loading custom external bump map". The classic compiler loads the right path (`C/Util/TexInfoManager.cs:922`).
- Suggestion: `_level.Settings.MakeAbsolute(tex.BumpPath)`.
- Risk: such levels get the normal map they asked for, so other bytes.

### 14. A merged static without normals ends the compile with an index error
- Kind: error, upstream. Severity: minor. Suspected: no wad2 without normals at hand; importers and old wads always make them. Effort S. When: after.
- Where: `C/Rooms.cs:340`, `C/TombEngine/Rooms.cs:315`. The normal conversion does check (`C/Wad.cs:78`, `C/TombEngine/Wad.cs:32-36`).
- Suggestion: the same check in one helper. Note that the TombEngine check recalculates the normals in the wad of the editor, from the compile thread; use a copy.
- Risk: none.

### 15. Pictures larger than a page are placed cut, without a message
- Kind: error. Severity: minor. Suspected for the effect in the game. Effort S. When: after.
- Where: `C/TexturePacking/PagePadding.cs:34-56`, `PagePacker.cs`; no check in the `AddTexture` of TombEngine, the classic one has it (`C/Util/TexInfoManager.cs`, about `:614`).
- Wrong: for a picture above the page size the padding gets negative, the padded size is exactly the page, and the "larger than a page" error of `PagePacker` can never come. Reachable with wad or imported textures above 4096 pixels.
- Suggestion: throw or warn in `Fit` when the picture is larger than the tile. Risk: none for others.

### 16. Cancel reacts slowly
- Kind: structure. Severity: minor. Proven. Effort S. When: after.
- Where: `C/LevelCompilerClassicTR.cs:96` (`BuildRooms()` without token), `ConvertWad` and `LayOutAllData` of both, `C/Pathfinding.cs:23`, `C/TombEngine/Pathfinding.cs:35` (box pairs, quadratic).
- Wrong: in a large level a cancel is only seen after the longest steps. TombEngine passes a token to its rooms, classic does not.
- Suggestion: pass the token to these methods and check once per room, object or box. Risk: low.

### 17. Triggers on AI objects may point to the wrong object
- Kind: error, upstream. Severity: minor. Suspected. Effort S. When: after.
- Where: `C/LevelCompilerClassicTR.cs:368` and `:410`; `C/TombEngine/LevelCompilerTombEngine.cs:353` and `:379`; `C/Objects/TriggerParameterEncoder.cs:104`.
- Wrong: the index is stored before the AI list is sorted, and the engine reads it as an item index. Missing: whether a trigger on an AI object has a meaning in any engine.
- Suggestion: warn and leave such a trigger out. Risk: other bytes for such levels.

### 18. The version of TRNG is read without care
- Kind: error, upstream. Severity: minor. Proven. Effort S. When: after.
- Where: `C/LevelCompilerClassicTR.cs:431`.
- Wrong: a `Tomb_NextGeneration.dll` without a product version gives a null reference, one with another text a format error later. The compile ends without saying why.
- Suggestion: `Version.TryParse`, else the fallback with a warning. Risk: none.

### 19. Smaller silent limits
- Kind: error, upstream. Severity: minor. Proven for the casts, suspected for the effect. Effort S. When: after.
- `C/Structs.cs:1224`: `(ushort)frames.Count` of the cinematic frames; the `short` positions wrap for a flyby more than 32 sectors away.
- `C/TombEngine/TombEngineTexInfoManager.cs:1688`: `(byte)Fps`, while `Fps` is a float: 0.5 becomes 0. The engine reads a byte.
- `C/TombEngine/FloorData.cs:295`: the event set index is masked to 10 bits.
- Suggestion: a warning for each. Risk: none.

### 20. The pathfinding of TombEngine has no guard against looping portals
- Kind: error, upstream. Severity: minor. Suspected: no input found that loops. Effort S. When: after.
- Where: `C/Pathfinding/PathfindingGenerator.cs:336`; `StopsAtPortalLoops => false` in `TombEnginePathfindingRules.cs`.
- Wrong: the loop has no bound and no token, so a bad level would hang the compile. The classic rules stop with a warning.
- Suggestion: stop after as many steps as there are rooms, and warn. Risk: none for valid levels.

### 21. The compilers are hard to follow where they were not split
- Kind: structure. Severity: none. Proven. Effort L. When: after, only when somebody works there.
- Where: `BuildRoom` in `C/TombEngine/Rooms.cs` (about 600 lines, statics and imported geometry inline, close to a copy of `C/Rooms.cs`); `CreateAtlas` in `TombEngineTexInfoManager.cs` (about 260 lines with local functions); the two texture managers.
- Suggestion: first take the merging of statics and imported geometry out of both `Rooms.cs` into one class with a rules object, as the other extracted parts do. Do not try to unite the texture managers as a whole: go on with single parts in `TexturePacking/`.
- Risk: medium; the byte comparison of the goldens has to cover it.

### 22. What is left in TombLib/TombLib
- Kind: structure. Severity: none. Effort M. When: after. `docs/open-work.md` ("Structure") already lists the move of the application support; this is the assessment that was asked for.
- What is there, 33 files, 3,967 lines: renderer support (`Graphics/`), input (`Input/`), image codecs on SkiaSharp (`Imaging/`), user data (`UserData/`), application support (`Configuration`, `Logging`, `RecentFileList`, `ShellLauncher`, `SingleInstanceManagement`, `Undo`, `PopupEnums`), `WadSoundPlayer`, and the folder `Catalogs`.
- It has a reason: it keeps SkiaSharp out of `TombLib.Data`. But the name promises the core library, which `TombLib.Data` is now.
- Suggestion: move the application support as planned, then the rest is "renderer support, input, codecs". The catalogs belong to `TombLib.Data`, which already copies them to its output (`TombLib.Data.csproj:33-34`); but `AGENTS.md:63` names their path for an external team, so only together with that team. No new library for its own sake.
- Risk: low, many usings.

### 23. SingleInstanceManagement is an old part with a Toolkit alternative already in use
- Kind: inconsistent, error. Severity: minor. Proven. Effort M. When: after.
- Where: `TombLib/TombLib/Utils/SingleInstanceManagement.cs:27-75`; used by `TombEditor/Program.cs:151,155`, `TombEditor/MainWindow.Shell.cs:79-86`, `SoundTool/Program.cs:62-64`, `SoundTool/MainWindow.xaml.cs:159-168`. TombIDE and the updater use `Nickelony.Toolkit.SingleInstance` (`IdeInstance.cs:89`, `SuiteCloseSlot.cs:48`).
- Wrong: the path is sent as ANSI with `filename.Length` as the byte count. A name with letters outside the code page of Windows arrives as "?" and the second start opens nothing, without a message; on a system with a multi-byte code page the path is cut. The loop over the extensions returns after the first one (harmless today, both callers pass one). `Catch` compares ".prj2" with case (`MainWindow.Shell.cs:87`), `Send` does not: `LEVEL.PRJ2` is dropped.
- Keep: the Toolkit gate, as in TombIDE. Smallest step: send UTF-16 and the right byte count.
- Risk: medium for the change to the gate (needs a test on Windows), low for the small step.

### 24. The log always says that the Git revision is missing
- Kind: remains. Severity: none. Proven: no project embeds a resource "version". Effort S. When: after.
- Where: `TombLib/TombLib/Utils/Logging.cs:70` and `GitVersion` (`:100-113`).
- Suggestion: log `AssemblyInformationalVersionAttribute` of the entry assembly if the build adds the commit to it, else delete the line and the property. Also move the culture (`:36`) out of the constructor of a logger to the start of the programs.
- Risk: none; the culture has to stay in all four programs.

### 25. Debug output in the released compiler
- Kind: remains, upstream. Severity: none (time in large levels with a console). Proven. Effort S. When: after.
- Where: `C/TombEngine/Rooms.cs:1072` `Console.WriteLine(animInfo.Item1);`, one line per animated face; `C/Rooms.cs:52` writes `Portals.txt` into the current folder in debug builds.
- Suggestion: delete both. Risk: none.

### 26. Animated textures of TombEngine are deduplicated into a local variable
- Kind: remains, upstream. Severity: none. Proven. Effort S. When: after.
- Where: `C/TombEngine/TombEngineTexInfoManager.cs:1488-1492`.
- Wrong: `CleanUp(ref textures)` works on a local; the list in `animatedTextures[n]` stays. The children are copied to the merged parent while the old parents stay with theirs, so nothing is saved on the page and the work is lost.
- Suggestion: assign it back after a check with an animated level, or delete the call. Risk: either way other bytes for levels with equal frames.

### 27. The copied "UVRotate hack" does nothing in TombEngine
- Kind: remains. Severity: none. Proven. Effort S. When: after.
- Where: `C/TombEngine/TombEngineTexInfoManager.cs:616-625, 875-912`: `Result.ConvertToQuad` is always false, `asTriangle` is `isForTriangle`, `refQuad` is `texture`.
- Suggestion: remove the fields and the copies. Risk: none, bytes stay.

### 28. The grid of TombEngine's texture lookup does not pay for itself
- Kind: over-engineered. Severity: none. Proven by reading, not measured. Effort M. When: after. `docs/open-work.md` lists that the grid is not indexed again when a parent grows; this is about the consequence.
- Where: `C/TombEngine/TombEngineTexInfoManager.cs`, grid about `:340-420`, `GetTexInfo` `:735-855`, full scan `:822-845`.
- Wrong: a grid, a thread-static pool and an array pool, and then on every miss a scan of all children, because the grid may be out of date.
- Suggestion: index again when the parent grows, then remove the full scan. Or remove the grid (about 120 lines). Measure with a large level first.
- Risk: medium: the first match decides the bytes.

### 29. Lookups by position in dictionaries
- Kind: structure (speed). Severity: none to minor. Proven. Effort S. When: after.
- Where: `C/Util/TexInfoManager.cs:1155, 1223` `_objectTextures.ElementAt(i)` in a loop (quadratic); `C/TombEngine/Rooms.cs:1049` `_tempRooms.ElementAt(i)`; `:1057` and `C/TombEngine/Wad.cs:131` build the whole texture list again for every room and mesh; `:1067` and `Wad.cs:141` search linearly for every face.
- Suggestion: take the list once, and a dictionary for the animated textures. Risk: none, the order stays.

### 30. The quick check for similar textures never filters by the center
- Kind: error, upstream. Severity: none (the hash decides afterwards). Proven. Effort S. When: after.
- Where: `C/Util/TexInfoManager.cs:206` and `:223`: both center pixels come from the incoming picture and from `(w/2, h/2)` of the whole picture, so they are always equal.
- Also `:564-568`: `lookupCoordinates` is overwritten for one parent and not restored for the next (suspected: a missed match, not a wrong one).
- Suggestion: read the center inside each area; use a local copy of the coordinates per parent. Risk: the second part may change bytes.

### 31. Two channels are swapped in the dithering
- Kind: error, upstream. Severity: minor (color noise in dithered 16 bit pages). Proven. Effort S. When: after, together with new goldens.
- Where: `C/Textures.cs:243-244`: `int bE = g1 - g2; int gE = b1 - b2;`.
- Suggestion: swap them back. Risk: changes the bytes of every dithered level.

### 32. The warning about lights counts lights that are left out
- Kind: error, upstream. Severity: minor. Proven. Effort S. When: after.
- Where: `C/Rooms.cs:888` counts before the `case LightType.Effect` at `:939`; warning at `:949`. In `C/TombEngine/Rooms.cs:726-736` `lightCount` is counted and never used.
- Suggestion: count after the switch; delete the counter of TombEngine. Risk: none.

### 33. Fields and methods that nobody reads
- Kind: remains. Severity: none. Proven by search. Effort S. When: after.
- `C/Structs.cs:260, 281, 283, 284`: `NumDataWords`, `Visited`, `FlippedRoom`, `BaseRoom`.
- `C/TombEngine/Structs.cs:91` `VerticesIds`, `:128` `Smooth`, `:141` `TextureCoords`, `:144` `Bitangent`, `:148` `OriginalIndex`, `:309-312`; `WaterPlaneIndex` (`:257`) is only compared and hashed.
- `C/TombEngine/Textures.cs:206` `DoesTypeMatch`.
- `StructLayout` attributes on types that hold lists and are written field by field.
- Suggestion: delete them. `WaterPlaneIndex` only if the engine team has no plan for it. Risk: none.

### 34. `SetEffects` tests the wrong field
- Kind: readability, upstream. Severity: none. Proven. Effort S. When: after.
- Where: `C/TombEngine/Structs.cs:202, 207`: "Move" is set when `Glow` is 0. In the third case `Glow` has just been set, so the movement would be lost.
- No user sees it today: the only caller (`C/TombEngine/Rooms.cs:645-690`) sets the movement first and never passes `GlowAndMovement`. A trap for the next change.
- Suggestion: test `Move`, delete the third case. Risk: none.

### 35. Comments that are wrong or not in English
- Kind: readability. Severity: none. Proven. Effort S. When: after.
- Where: Italian at `C/TombEngine/TombEngineTexInfoManager.cs:360, 393, 396`; "backup (delete or restore)" at `C/LevelCompilerClassicTR.cs:159`; "Prepare level data in parallel to the sounds" at `C/TombEngine/LevelCompilerTombEngine.cs:106`; "Now we need to build final normals, tangents, bitangents" with nothing after it at `C/TombEngine/Rooms.cs:606`.
- Suggestion: correct or delete them. Risk: none.

### 36. The material file of a texture is read twice, and only one place names a broken file
- Kind: structure. Severity: minor. Proven. Effort S. When: after.
- Where: `C/TombEngine/Textures.cs` (`BuildMaterials`, about `:85-107`) and `CreateAtlas` in `TombEngineTexInfoManager.cs`.
- Wrong: a broken material XML of a level texture gives a warning with its name, one of a wad or imported texture gives none.
- Suggestion: one cache of loaded materials for a compile, which also warns. Risk: none.

### 37. The generator of the Lua API writes everything twice
- Kind: structure. Severity: none. Proven. Effort S. When: after.
- Where: `LuaApiBuilder/ApiConverter.cs`: the block "parameters, returns, signature" stands four times (two constructor loops in `GenerateClass`, `GenerateFunction`, `GenerateMethodForClass`). `EscapeLuaReservedKeyword` builds its set on every call.
- Suggestion: `WriteSignatureAnnotations(builder, parameters, returns)`, and a loop over the two prefixes (the class alone, and with its module). A static set. Risk: low, the output can be compared as text.

### 38. One-property interfaces in LuaApiBuilder
- Kind: over-engineered. Severity: none. Proven. Effort S. When: after.
- Where: `LuaApiBuilder/Interfaces/`: `INamedObject` and `ITypedObject` are never used as a type; `ISummarizedObject` and `IDescribedObject` each serve one private method that needs one string.
- Suggestion: keep `IApiFunction` and `IOptionalObject`, delete the other four. Risk: none.

### 39. The TRNG text files exist twice
- Kind: remains. Severity: none. Proven: `NgXmlBuilder/NG` and `TombLib/TombLib/Catalogs/Engines/TRNG` are identical. Effort S. When: after.
- Wrong: the editor reads one copy (`TRGFile.cs:271`), the builder of `NgCatalog.xml` the other. A fix in one of them makes the catalog and the lists differ.
- Suggestion: let `NgXmlBuilder.csproj` link the files of the catalog. `AGENTS.md:63` says that an external team curates both folders, so ask them first; until then a test that both are equal.
- Risk: none for the suite.

## Checked and in order

- TombLib.Updates: clear, documented, every failure has an answer. SuiteDataMigration, LegacyInstallLocator, SuiteUserData: the same.
- PathfindingGenerator with its rules and the preview: a clean replacement of the old copies. The cache lock is fine.
- `Undo.cs`, `WadSoundPlayer`, `BaseGizmo`, `AnimationPose`: old style, but short and easy to follow. No change needed.
- `SharedSources/GlobalPaths.cs`: one linked file, with its reason in `Directory.Build.targets`. Keep.
- `Tools/DarkUiAbRender` is still used by `Compare-DarkRender.ps1` and built in CI. Keep.
- Tried and disproved: the order of the TRX sound queue, the script hash that the launcher passes, a missing wad in the compilers.
- No scout entry was found to be wrong.

## Not looked at

- Nothing was built, compiled or run; no level was compared byte by byte.
- `Tools/ViewRender`, `Tools/AgentReference`, `Tools/DependencyAudit`, `Tools/CloudSession`: only the file list and sizes. `NgXmlBuilder/Program.cs`: only the first 140 lines.
- `OldInstallScanner`, `OldInstallRemoval` and `SuiteCloseSlot`: only in part. `BaseGizmo` and `AnimationPose`: about the first half.
- The contents of the catalogs, and whether every engine reads the values as the comments say; only the places named above were compared with the sources of TombEngine and TRX.
