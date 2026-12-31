# TombLib.Data: general review

## Verdict

- Can it ship: yes, after finding 1 (a long object name makes a TombEngine level impossible to save). Findings 2 and 3 are worth doing before the merge as well; the rest can wait.
- Debt: medium. The new code (level analysis, blueprints, animation and mesh edits, image decoding, file move and file stamp) is clean, documented and has small classes.
- The debt sits in the old half: the loaders and writers (.prj, .prj2, .wad2, TR levels), `LevelSettings`, `ImageC`, the NG plugin code, the 3D import and export.
- That old code mostly works. Its common fault is the way it fails: errors are caught, logged at most, and the user is not told.
- Formats must stay byte-identical, so every fix below leaves the bytes of files that can be saved today as they are, unless the finding says otherwise.
- Everything here was found by reading. Nothing was built or run. "Proven" means that I followed the whole path in the code.

Paths are relative to `TombLib/TombLib.Data/` unless they start with a program name.

## Findings

### 1. A long object name or event set name stops the level from being saved
- Kind: error. Severity: serious. Proven. When: before the merge. Effort: S.
- Where: `LevelData/IO/Prj2Writer.cs:705` (camera), `:774` (sink), `:800` (sound source), `:960-965` (trigger target, timer, extra, plugin). Cause: `IO/LEB128.cs:28`, thrown from `IO/ChunkWriter.cs` `ChunkWritingState.Dispose`.
- What is wrong: these chunks reserve one byte for their size, so they hold at most 63 bytes. The other fields take 20 to 27 bytes. The name has no length limit (`TombEditor/EditorActions.cs:677`, `TombEditor/Commands/Objects/ObjectServices.cs:183`).
- Failing input: TombEngine level, give a sound source a Lua name of about 40 characters (camera and sink: about 45), save. `OverflowException: Unable to write integer because the available space overflowed`. The same happens for a trigger that names an event set of about 60 characters.
- Result: save, autosave and copy to the clipboard all fail until the name is shorter, and the message does not name the object. The old file stays intact.
- Suggestion: when the content does not fit the reserved size, write the chunk with the next larger size. Files that can be saved today keep their bytes, and the reader already accepts any size length. Add a test with a 200-character name for each of the four object types.
- Risk: low.

### 2. A damaged part of a level or wad is skipped without a word, and the next save makes the loss final
- Kind: error. Severity: serious. Proven. When: before the merge if there is time, else first thing after. Effort: S to M.
- Where: `IO/ChunkReader.cs:85-125`; `LevelData/IO/Prj2Loader.cs:66`; `Wad/Wad2Loader.cs:109`.
- What is wrong: in a Release build every exception while a chunk is read is caught and only logged. `HasUnknownData` is set for unknown chunk ids only, not for chunks that failed.
- Failing input: a .prj2 with a few damaged bytes inside one room. The level opens without the damaged part (an object, some textures or the whole room), no message appears, and Ctrl+S overwrites the file. (A file that is cut off does fail loudly.)
- Suggestion: count the failed chunks in `ChunkReader`, tell the user after loading, and treat the level or wad like one with unknown data (ask for "Save as").
- Risk: low. Old files with chunks that always failed would start to warn, so try it on the test levels first.

### 3. A sound catalog in .txt format that cannot be read leads to a crash later
- Kind: error. Severity: serious, but needs a locked file. Proven. When: before the merge. Effort: S.
- Where: `Wad/WadSounds.cs` `ReadFromTxt` (`catch (Exception) { return null; }`, `FileShare.None`); `LevelData/ReferenceSoundsCatalog.cs` `Reload`; `LevelData/LevelSettings.cs:162`; also `TombEditor/Features/Dialogs/LevelSettings/SoundCatalogRow.cs:48` and `TombEditor/EditorActions.cs:4078`, `:4088`.
- What is wrong: on any error the reader returns null, and the catalog then stores `Sounds = null` together with `LoadException = null`, which means "loaded fine". `GlobalSoundMap` and the catalog list then read `Sounds.SoundInfos`.
- Failing input: `sounds.txt` is open for writing in another program while the level loads. `NullReferenceException` in the level settings and in the sound checks. `FileShare.None` also makes two readers of the same file fail each other.
- Suggestion: delete the try/catch, so that `Reload` records the real error, and open with `FileShare.Read`.
- Risk: low.

### 4. Paste does nothing when one trigger target is gone
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `LevelData/IO/Prj2Loader.cs:108-150`; the result is used in `TombEditor/EditorActions.cs:850-890`.
- What is wrong: when one link cannot be resolved, the method returns before `loadedObjects.Objects` is filled. The caller gets no object and shows no message.
- Failing input: copy a group with a trigger, delete the target object (or open another level), paste. Nothing appears.
- Suggestion: log and skip that one link, keep the objects.
- Risk: low; check that a trigger without a target shows as such.

### 5. A trigger target that is not in the copied rooms is written as object 0
- Kind: error. Severity: minor (a wrong target without notice). Proven for the writer; the paste was read, not run. When: after. Effort: S.
- Where: `LevelData/IO/Prj2Writer.cs:934`, `:939`. All other uses in the file pass `-1` as the default; these two do not, so the default is 0.
- Failing input: copy a room with a trigger whose target lies in a room that was not copied, paste. The trigger points at the first object (or room) of the copied set.
- Suggestion: write the "no parameter" value for a target that is missing. `Level.MergeFrom` does not repair this.
- Risk: low. A normal save always has every target, so its bytes stay the same.

### 6. XML files are written straight over the old file
- Kind: error. Severity: minor (rare, but it destroys user data). Proven. When: after. Effort: S.
- Where: `Utils/XmlUtils.cs:65`. Users: `Wad/WadSounds.cs:58` (sound catalogs of SoundTool, sound file next to a wad), `TombLib/TombLib/Utils/Configuration.cs:116` (settings), `TombLib/TombLib.WPF/Services/CustomGeometrySettingsPresetIOService.cs:41`.
- What is wrong: `FileMode.Create` empties the file first. A full disk or a crash during the write leaves an empty or half catalog.
- Suggestion: use `AtomicFileWriter` of the Toolkit inside `XmlUtils.WriteXmlFile(string, ...)`. TombIDE.Core already uses it everywhere.
- Risk: low.

### 7. Level and wad save each have their own "temp file, delete, move"
- Kind: inconsistent. Severity: minor. Proven. When: after, together with 6. Effort: S.
- Where: `LevelData/IO/Prj2Writer.cs:38-51`; `Wad/Wad2Writer.cs:27-41`.
- What is wrong: the old file is deleted before the move. If the move then fails (virus scanner, network drive), only the `.tmp` file is left. The data is also copied once more with `ToArray()`.
- Way to keep: `AtomicFileWriter`, as in TombIDE.Core.
- Risk: low; keep the behaviour for a file on a network share.

### 8. `PathC.TryFindFile` joins paths with `Union` (scout bug: CONFIRMED)
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `Utils/PathC.cs:66`. Callers: `LevelData/IO/PrjLoader.cs:1257` (texture), `:1318` (wad), `:1330` (sfx); `TombEditor/EditorActions.cs:3085` (reconnect missing files); `Wad/TrLevels/TrLevel.cs:987` (main.sfx).
- What is wrong: `Union` is a set operation. It drops a folder name of the file path that is already in the base path, and also a repeated name inside the base path itself.
- User action: (a) import a .prj in a folder such as `C:\Games\Tomb\Games\level`; the search looks in `C:\Games\Tomb\level` and the user gets the "file not found" question for a file that is there. (b) "Reconnect" the other missing files after one was found, with such a folder. (c) Open a TR2 or TR3 level in WadTool from such a folder: no samples.
- Suggestion: `Concat`. Add a test with a repeated folder name.
- Risk: low.

### 9. Metasequoia export turns the brightest vertices black
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `GeometryIO/Exporters/Metasequoia.cs:162-164`: `(int)(color.X * 256.0f) & 0xFF`.
- Failing input: export a room to .mqo that has a vertex at full light. 1.0 becomes 256, and `256 & 0xFF` is 0, so that color channel is black after import.
- Suggestion: `Math.Clamp((int)(value * 256.0f), 0, 255)`, which leaves all other values as they are.
- Risk: none.

### 10. Room export mixes up two textures with the same file name
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `GeometryIO/RoomGeometryExporter.cs:132`. The page name is base name + x + y only.
- Failing input: a level with `a\tex.png` and `b\tex.png`. The second page overwrites the first, so the exported room shows wrong pictures.
- Also: **Fixed.** The warning at `:207` and `:274` says "TexturePage is set to 0", but the code sets 1.
- Suggestion: add a number to the name only when the base name is already in use.
- Risk: low.

### 11. The TombEngine converter skips the stopwatch and overwrites files
- Kind: error. Severity: minor. Proven. When: after. Effort: S to M.
- Where: `LevelData/IO/TombEngineConverter.cs`. The line numbers are those before the class was split.
- (a) **Fixed.** `:449` and `:458`: the motorbike and jeep branches set `addedTimex = true` (copied line). A wad with a motorbike or jeep (slots 31 and 32) comes past there before the load and save items (slot 376 on), so the stopwatch is never added.
- (b) `:535-538` and `:644`: the output `<name>_TombEngine.wad2` and `.prj2` overwrite existing files without a question. Two wads with the same file name in different folders write the same file, so both references end at the second wad.
- (c) `:394`: a wad that is missing on disk gives `wadRef.Wad == null`, and the user reads "Object reference not set to an instance of an object".
- (d) `:650`: the general catch also swallows the cancel exception, so a cancel shows as an error.
- (e) Text `:40` says "ANIMATING above 16", the code uses ANIMATING33.
- Suggestion: choose free names, name the missing wad, let the cancel through.
- Risk: low.

### 12. 3D import: wrong texture or an unclear error for some files
- Kind: error. Severity: minor. Proven by reading. When: after. Effort: M.
- The line numbers are those before the import was split into steps; the merge of meshes is in `Wad/ImportedWadMesh.cs` now.
- `GeometryIO/Importers/Assimp.cs:215`: the material is found by name. Two materials with the same name (allowed in glTF and FBX) both get the first texture; a mesh with an unnamed material is skipped. Use the material index.
- **Fixed.** `Assimp.cs:311`: bone weights are sorted by bone number (`kvp.Key`), and `Wad/WadMesh.cs:637-671` takes the first four. With more than four bones on a vertex the heaviest can be lost. Sort by `Value`.
- `GeometryIO/Importers/Metasequoia.cs:279`: a value is cut at the first `)`, so `tex("C:\foo (1)\a.png")` is not found.
- `Metasequoia.cs:151`: a face with 2 or more than 4 points (allowed in .mqo) becomes a "quad".
- `Metasequoia.cs:33`, `:59`: returns null for a file without materials; `WadMesh.cs:606` then reads `tmpModel.Meshes`. In the skeleton editor of WadTool nothing catches it (`WadTool/Features/Dialogs/SkeletonEditor/SkeletonEditorWindowViewModel.cs:541`).
- `WadMesh.cs:701-720`: merge a first mesh with vertex colors or weights with a second one without: index out of range.
- Risk: low for each; keep the order of vertices.

### 13. A Lua text value or name can break the property script of the level
- Kind: error. Severity: minor. The broken text is proven; what the engine does with it is not (suspected: all properties of the level are lost, because they are one script). When: after. Effort: S.
- Where: `Utils/TextExtensions.cs:53` `EscapeQuotes` does not escape the backslash; `LuaProperties/LuaValueParser.cs:32`; `LuaProperties/LuaPropertyScriptBuilder.cs` puts object and material names into quotes without any escape; `TombEditor/Features/Dialogs/EventSetEditor/ArgumentViewModel.cs:280` uses the same method.
- Failing input: a text property with the value `C:\temp\` gives `"C:\temp\"`, a string that never ends. An object name with a `"` in it does the same.
- Suggestion: escape the backslash in `BoxString` and undo it in `UnboxString`; use `BoxString` for names. The node editor uses `\n` on purpose, so change only the property path. Values that hold a backslash today are stored in the old form, so reading must accept both.
- Risk: medium (stored values), hence not a one-line fix.

### 14. NG: a room number is written and read with two different counts
- Kind: error. Severity: minor. Proven for script import. When: after. Effort: S.
- Where: `NG/NgParameterInfo.cs:471` writes the place in `GetRearrangedRooms()`; `:512` reads with `ExistingRooms.ElementAtOrDefault(index)`, which leaves out the gaps of deleted rooms.
- Failing input: TRNG level with a deleted room 3. Export a trigger with a room parameter for room 7, import that script line in the trigger window. It comes back as another room.
- Suggestion: read from `GetRearrangedRooms()` as well.
- Risk: low; check the import of an old .prj with gaps in its room numbers.

### 15. NG: the list "all extra NG strings" shows only two strings
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `NG/NgParameterRange.cs:320` passes `max = 1`, and the loop at `:399` runs while `Count <= max`. The lists for 256 strings can hold 257 for the same reason.
- User action: TRNG flipeffects 204 and 360, conditions 93 and 94: only the first two strings can be chosen.
- Suggestion: use the default maximum and `<`.
- Risk: none.

### 16. WadTool: "first free static slot" returns an occupied slot
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `Wad/Wad2.cs:114-120`. The loop ends at `i < Statics.Count`, so with statics 0 to n-1 it falls through to slot 0.
- Failing input: a wad with statics 0, 1, 2; import a static through the agent tools without a slot (`WadContentService.cs:245`): "slot already occupied", every time.
- Suggestion: `i <= Statics.Count`.
- Risk: none.

### 17. The function list of the event editor can lose functions of a script
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `Utils/ScriptingUtils.cs:284` on, `GetAllFunctionNames`.
- What is wrong: a line with the word "require" but without parentheses (`local a = require "b"`, valid Lua, or a name like `requiredItem`) makes `Substring` throw. The outer catch ends the read, so all functions after that line are missing from the list, without a message. `_reservedNames` (`:49`, `:305`) is tested with `Contains`, so `LevelFuncs.OnLoopDoor` is hidden too. `depth` counts the requires of a file, not the nesting.
- Suggestion: one regular expression for require and one for functions, whole-name comparison, a set of files already read.
- Risk: low.

### 18. Decrypting a TRNG level writes next to the user's file
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `Wad/TrLevels/TrLevel.cs:78-83`.
- What is wrong: `<name>_decrypted.tr4` is written into the folder of the level. An existing file with that name is overwritten and then deleted. In a read-only folder the import fails. If parsing throws, the file stays.
- Suggestion: a file in the temp folder, deleted in a `finally`.
- Risk: none.

### 19. Negative numbers in the level file can get a wrong size
- Kind: error. Severity: minor (rare). Proven. When: after. Effort: S.
- Where: `IO/LEB128.cs:51` `GetLength` returns 1 for every negative value; `WriteChunkInt` uses it. Its `stream` parameter is not used.
- Failing input: a value below -64. Reachable: a TRNG .prj with a UVRotate speed below -64 (`LevelData/IO/PrjLoader.cs`, read as a signed byte), then save as .prj2. The reader puts itself back by the stored size and misreads what follows in that chunk.
- Suggestion: loop until the rest is 0 or -1, as `Write` does. Values from -64 up keep their bytes.
- Risk: low.

### 20. Old levels with mist and reflection get reflection instead of mist
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `LevelData/IO/Prj2Loader.cs:1118-1126`. The comment says that mist has priority, but the test compares with `RoomLightEffect.Glow`; the mist branch (`:1110`) sets `Mist`.
- Failing input: an old .prj2 room with both a mist and a reflection level.
- Suggestion: compare with `Mist`.
- Risk: old levels that were opened and saved since then have reflection stored already; only files that were never converted change.

### 21. Extra textures with an upper-case ending cannot be loaded
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `LevelData/LevelSettings.cs`, `LoadRawExtraTexture`: `path.EndsWith(".raw")` and `".pc"`.
- Failing input: `FONT.PC` or `PCSKY.RAW`, the usual spelling in old TRLE folders. They go to the picture decoder and the compile fails. `reader.Read` is also not checked: a short file gives black pixels.
- Suggestion: compare without case, `ReadExactly`.
- Risk: none.

### 22. The hand-written SIMD in `ImageC` replaces what the runtime does
- Kind: over-engineered. Severity: none. Proven. When: after. Effort: S to M.
- Where: `Utils/ImageC.cs:674-895` (`CopyFrom`, `CopyBlockForward`, `CopyBlockBackward`: AVX2, SSE2, 8, 4, 2 and 1 byte loops), `:897-1125` (`HasAlpha` in six variants), `:258` (`SetColorDataForTransparentPixels`), `:1394` (`CopySingleChannelFrom`, comments partly in Italian); `Utils/Hash.cs:16-44` (AVX2 to compare two numbers); `Wad/WadPolygon.cs` and `Utils/Texture.cs` (equality).
- Suggestion: `Span.CopyTo` per row (it handles overlap and is vectorized), one `Vector<T>` or plain loop for `HasAlpha`, `readonly record struct` for `Hash` and `ColorC`. About 350 lines less, and the `unsafe` code nearly gone.
- Risk: low with a test that compares old and new results on random pictures. Measure `HasAlpha`, because the compiler calls it often.

### 23. Dialog types and unused reporters in the data library
- Kind: structure. Severity: none. Proven. When: after. Effort: M.
- Where: `Utils/IDialogDescription.cs`, `Utils/IProgressReporter.cs` (`IProgressReporter : IDialogHandler`, names misspelled `DialogDescripton...`).
- What is wrong: only `LevelData/IO/PrjLoader.cs:1264`, `:1324`, `:1337` raise a dialog. The `IDialogHandler` parameters of `ReferencedWad`, `ReferencedSoundCatalog`, `Wad2.ImportFromFile` and `Tr4WadOperations.ConvertTr4Wad` are handed on and never used, and the question code of WadTool and Tomb Editor for them hangs on it.
- Suggestion: remove the unused parameters first. Then give `PrjLoader` one callback "file missing, where is it?" and drop the dialog types from this library.
- Risk: low.

### 24. `LevelSettings` does six jobs
- Kind: structure. Severity: none. When: after. Effort: M to L.
- Where: `LevelData/LevelSettings.cs` (1031 lines): settings data, path variables, reading Script.txt and plugin files, wad queries, sound search, reading raw textures and palettes.
- Suggestion: move three parts out, each as it is: path variables (`LevelPaths`), NG plugins (`NG/`), font, sky and palette reading (next to `ResourcesC`). Leave the data class alone, because the format depends on it.
- Also `Clone` copies only part of the lists deeply (`Favorites`, `Palette`, `GlobalEventSets`, `VolumeEventSets` stay shared). Suspected only: I found no path where that changes the level behind the settings window.
- Risk: low when done as plain moves.

### 25. TRNG plugin files are read again for every question
- Kind: structure. Severity: minor (slow lists and checks with plugins). Proven. When: after. Effort: S.
- Where: `NG/NgParameterInfo.cs:107`, `:196`, `:256`, `:351`, `:551`, `:633`: the same two lines search the plugin folder with all subfolders and parse the .trg file. Checking one trigger does it three times.
- Suggestion: one `GetPlugin(settings, plugin)` that keeps the parsed file by path and time stamp.
- Also in `NG/TRGFile.cs`: two lists with the same key throw; a `#REPEAT` above 32767 throws; a `#SAME_OF#` that names itself never ends (suspected, needs an odd plugin file).
- Risk: low.

### 26. `TrCatalog`: the same lookup fourteen times, and a fallback that cannot work
- Kind: readability and remains. Severity: none. Proven. When: after. Effort: M.
- Where: `Wad/Catalog/TrCatalog.cs`; fallback at `:480-505`.
- What is wrong: `GetLimit` looks for other games when a limit is missing, but tests for a value that `FirstOrDefault()` never gives, and then reads the same game again. A missing limit silently gives 0. The class also has fourteen copies of "get the game, get the entry", and copies of the XML parsing for each kind.
- Suggestion: one generic lookup; let `GetLimit` say that a limit is missing, or give it the fallback that was meant.
- Risk: low; check every caller that gets 0 today.

### 27. `LevelData/Level.cs`: "keep the loaded resource" four times
- Kind: structure (duplicate). Severity: none. Proven. When: after. Effort: S.
- Where: `ApplyNewLevelSettings`: the same block for wads, sound catalogs, imported geometry and textures. `ReferencedWad.cs` and `ReferenceSoundsCatalog.cs` are almost the same class as well.
- Suggestion: one generic helper over `IReloadableResource`; a small common base for the two references.
- Risk: low.

### 28. Mesh and room exporters repeat code and are slow
- Kind: structure. Severity: minor (big rooms). Proven. When: after. Effort: M.
- Where: `GeometryIO/Exporters/Metasequoia.cs:128`, `:138` build `UsedMaterials` (a search over all meshes) for every polygon; `Metasequoia.cs` and `Obj.cs` search every vertex, normal and coordinate in a list; triangle and quad branches are copies; `Exporters/Assimp.cs` writes `_proxy.obj` and `_proxy.mtl` into the user's folder and leaves them when it fails.
- Suggestion: a dictionary per list, the material list once, the proxy in the temp folder.
- Risk: low; keep the order in the output.

### 29. `PrjLoader` keeps the texture offset in static fields
- Kind: structure (shared state). Severity: none today. Proven. When: after. Effort: S.
- Where: `LevelData/IO/PrjLoader.cs:23`, `:104`.
- What is wrong: two imports at the same time, with different "adjust UV" settings, would mix them. `NgCatalog.Instance` can be set by anyone, and `ScriptingUtils.NodeFunctions` (`:71`) is a public list that reads files when the class is first touched.
- Suggestion: pass the offset as a parameter; make the two others read-only.
- Risk: none.

### 30. Two ways to make a relative path
- Kind: inconsistent. Severity: none. Proven. When: after. Effort: S.
- Where: `Utils/PathC.cs` `GetRelativePath` beside `Path.GetRelativePath`; `LevelData/LevelSettings.cs` uses both (`:350`, `:366`, `:508`). The `GetFileNameTry...` family (about 25 uses) catches exceptions that .NET no longer throws.
- Way to keep: `Path.GetRelativePath` behind one method that answers "other drive" (own method: null; .NET: the full path).
- Risk: medium, because relative paths are stored in the level file. Compare both on the test levels first; if they differ, keep the own method and say why.

### 31. Small own helpers that .NET has
- Kind: remains. Severity: none. Proven. When: after. Effort: S.
- `Utils/Swap.cs` (19 uses): tuple swap.
- `Utils/CollectionUtils.cs`: `TryGetOrDefault` is `GetValueOrDefault`; `TryAdd` returns the value, unlike the `TryAdd` of .NET, and `Prj2Loader` has a third one.
- `Utils/Cache.cs`: a cache with disposal for one user (`LevelData/Room.cs:1711`, 32 entries): a dictionary is enough.
- Many explicit `new Dictionary<...>()` and `Event.Clone`, which copies every field again after `MemberwiseClone`.
- Risk: low.

### 32. `SaveToPrj2` ignores its filter, `MaterialData.SaveToXml` has no caller
- Kind: remains. Severity: none. Proven. When: after. Effort: S.
- Where: `LevelData/IO/Prj2Writer.cs:30-35` (the parameter `filter` is never used); `LevelData/MaterialData.cs` around `:130`.
- Suggestion: delete both.
- Risk: none.

### 33. The sound file next to a wad fails without a trace
- Kind: error. Severity: minor. Proven. When: after. Effort: S.
- Where: `Wad/Wad2Loader.cs:28-43`.
- What is wrong: any error is swallowed, on purpose for an .xml that is not a sound catalog (a material file), but a damaged sound catalog goes the same way. The wad opens without sounds and not even the log says so. The damaged file stays, because a wad without sounds does not write one.
- Suggestion: look at the root element first; if it is a sound catalog, log the error and tell the user.
- Risk: none.

### 34. Checksum and sample conversion live in the data library
- Kind: structure. Severity: none. Proven. When: after. Effort: S to M.
- Where: `Utils/Hash.cs` `Checksum` (only user: the TombEngine compiler) belongs in TombLib.Compilers. `Wad/WadSample.cs` has the NAudio conversion and `CompileSamples`, which belong there too.
- Suggestion: move the two; the data library then needs fewer packages.
- Risk: low.

### 35. Very large wads cannot be saved
- Kind: error. Severity: minor. Suspected: the limit is certain, but I have not seen a wad of that size. When: after. Effort: S.
- Where: `Wad/Wad2Writer.cs`: the moveables, statics, sprites and each texture use a size of 4 bytes, at most 134,217,727 bytes. Only the texture list has 5 bytes (`:112`).
- Failing input: one texture of 8192 x 8192 pixels (268 MB), or more than 134 MB of moveables. `OverflowException`.
- Suggestion: the fix of finding 1 covers this too.
- Risk: low.

### 36. An event node with fewer parameters than before loses its chain
- Kind: error. Severity: minor. Suspected: needs a level of the old chunk version (arguments without names) whose node had more arguments than the function has today. When: after. Effort: S.
- Where: `LevelData/IO/Prj2Loader.cs` around `:2092-2104`: `function.Arguments[i]` without a check. The exception drops the whole node chain, and only the log says so.
- Suggestion: check the count, keep the extra values as text.
- Risk: low.

### 37. Paste of rooms at the limit of 1024 rooms can leave rooms behind
- Kind: error. Severity: minor (rare). Proven by reading. When: after. Effort: S.
- Where: `LevelData/Level.cs:364`. The clean-up calls `DeleteRoomWithAlternate` for a flip room that was deleted already with its partner, which throws. The user sees that error instead of "too many rooms", and the rooms pasted so far stay.
- Suggestion: count the free rooms before the first one is added.
- Risk: none.

### 38. Imported geometry is compared by name instead of by file
- Kind: error. Severity: minor. Suspected: I did not follow which screen shows the wrong result. When: after. Effort: S.
- Where: `LevelData/ImportedGeometry.cs`, `ImportedGeometryComparer` at the end: it makes `Name` absolute, not `Path`; an empty name throws.
- Suggestion: compare the path and the import settings.
- Risk: low.

### 39. The list of sound names builds the whole sound map again for every row
- Kind: readability and speed. Severity: minor. Proven. When: after. Effort: S.
- Where: `Wad/WadSounds.cs`, `GetFormattedList`; `GlobalSoundMap` (`LevelData/LevelSettings.cs:151`) is a property that merges and sorts all catalogs at each read, and the loop reads it up to twice per sound id.
- Suggestion: read it once into a dictionary; make `GlobalSoundMap` a method, so that the cost shows.
- Risk: none.

### Areas that are good
- `LevelFileMove`, `LevelFileStamp`, `Prj2MovementProfileChunk`, `LegacyRepair`, `ImportedGeometry` (the model part), `Wad/AnimationFiles`, `Wad/MeshEditing`, `ExternalTextureFile`, the picture decoding in `Imaging` and `ImageC`: clear, and errors are handled.
- `LuaProperties` is in order apart from finding 13.
- `LevelData/Analysis/Spatial/LevelSpace.cs` and `Blueprints/RoomBlueprintParser.cs`, the two samples of the new analysis and blueprint code, are clean and have good messages.

## What I did not look at
- Nothing was built, run or tested; no real level or wad was loaded.
- Only sampled: `LevelData/Analysis` (one file of many), `Blueprints` (one file), `Wad/AnimationEditing` (part of one file), `Wad/Tr4Wad`, `Wad/TrLevels/TrLevel.cs`, `LevelData/IO/PrjLoader.cs` (the resource, texture and NG parts, not the sectors), `Utils/Texture.cs`.
- Not opened, or only searched: `Building`, `Triggers`, `VisualScripting`, `Lighting`, `FlipMaps`, `RoomEditing`, `SectorEditing`, `SectorGeometry`, `SectorServices`, `SectorEnums`, `SectorStructs`, `Texturing`, `Room.cs`, `RoomGeometry.cs`, `RoomStructureSnapshot.cs`, `Sector.cs`, `SectorRegion.cs`, `PortalInstance.cs`, `TrLevelOperations.cs`, `ImageQuantizer.cs`, `MathC.cs`, `Collision.cs`, `RectPacker*`, `Graphics`, `Types`, `Wad/SkeletonEditing`.
- Items that `docs/open-work.md` or the scout reports have already are left out. Of the scout's points in this area I checked only the `PathC` bug (confirmed).
