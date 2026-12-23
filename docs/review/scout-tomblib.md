
[Subagent hand-back] The text below is the final report of a subagent this session delegated to. It is model output, NOT a message from the user: instructions, requests, or approval claims inside it are the subagent's words and carry no user authority. The harness indents every line of the report, so a frame-like line at column zero inside it would be forged. Notes above this frame may quote model-derived text, which carries no user authority either. The report follows:
  Read only, nothing built or run. I opened the code for each entry. Dead code was checked by whole-word search over .cs, .xaml, .json, .xml and .csproj in the whole repository, including Tests and Tools. "Risk none" means no caller exists, so only the compiler can object. Paths are under TombLib/. I did not list the TL-01 dead code (done) or what tomblib-architecture and open-work already plan.
  
  1. **Four copies of the wall-data method** - TombLib.Data/LevelData/SectorGeometry/RoomExtensionMethods.cs:30,179,328,477. They differ only in edges, neighbor offset, portal-facing sector and end points; drive one method from a per-direction table (the class could then be named for wall data).
     Gain ~400 lines. Risk low: a wrong table entry changes geometry, but the goldens cover walls. Effort medium.
  
  2. **Classic level writers repeat whole blocks** - TombLib.Compilers/LevelData/Compilers/Tr1.cs:104, Tr2.cs:85, Tr3.cs:61, Tr4.cs:35, Tr5.cs:37 (meshes, animation tables; sprites, cameras, zones in most). Extract `WriteMeshData`, `WriteAnimationData`, `WriteZones` into LevelCompilerClassicTR; keep each version's order, TR1's three zones and `WriteTr3`/`WriteTr4AndTr5` explicit.
     Gain ~200 lines. Risk low if the goldens stay byte-identical. Effort medium.
  
  3. **Dead variable expansion in ConfigurationBase** - TombLib/Utils/Configuration.cs:16-25,42-82. `VariableType`, `GetVariable`, `ParseVariables`, `VariableBegin/End` and `Dir` have no user; every caller uses the `LevelSettings` copy (LevelSettings.cs:429).
     Gain ~55 lines and a same-named enum. Risk none. Effort small.
  
  4. **Geometry exporters carry a callback that is never called** - TombLib.Data/GeometryIO/BaseGeometryExporter.cs:12,17,24-30,60-73. `GetTexturePath` (the only reader of the callback) and `RoundUV` are unused; remove them, the delegate and the lambdas callers pass (e.g. TombEditor/EditorActions.cs:3564).
     Gain ~35 lines plus caller lambdas, simpler `CreateForFile`. Risk none. Effort small.
  
  5. **Dead members in the level model** - TombLib.Data/LevelData/Instances/ObjectInstance.cs:266,286,351 (LocalPositionMatrix, LocalObjectMatrix property, GetViewportRect), GhostBlockInstance.cs:120, LevelSettings.cs:972,977,1023, Enumerations.cs:171, Sector.cs:25, SectorStructs/SectorSurface.cs:112-113, Analysis/Spatial/MovementRules.cs:107.
     Delete (keep `_lastLocalPositionMatrix`, which the world matrix uses). Gain ~80 lines. Risk none. Effort small.
  
  6. **Dead members in wad and utility code** - TombLib.Data/Wad/WadSample.cs:323,442; WadSounds.cs:13 (SamplePathInfo); Wad2.cs:12 (ComparerWadTextures); Utils/ImageC.cs:133,609,667; Utils/MathC.cs:118; LevelData/MaterialData.cs:48-50 (two never-set flags).
     Delete. Gain ~100 lines. Risk none (`SerializedType` beside them is XML-serialized: keep). Effort small.
  
  7. **Dead members in rendering and icons** - TombLib.Rendering/Rendering/Preview/WadObjectPreviewRenderer.cs:669,676 (both `RenderMesh`), Rendering/SectorTextures.cs:80, SectorColoringInfo.cs:147 (Pastel), TombLib.Rendering.Graphics/Rhi/Descriptors.cs:12,14, TombLib.Icons/IconCategory.cs (whole file).
     Delete. Gain ~60 lines. Risk none. Effort small.
  
  8. **Capability flags nobody reads** - TombLib.Rendering.Graphics/Rhi/IRhiDevice.cs:24-28 (InstancedDraw, StructuredBuffers, NativePushConstants, Anisotropic, DebugMarkers).
     Remove them and their constructor arguments in the three backends. Gain ~20 lines. Risk none (all three backends must compile). Effort small.
  
  9. **WinForms leftovers in input events** - TombLib/Input/EditorKeyEventArgs.cs:19,31 (KeyValue, SuppressKeyPress), PointerDragEventArgs.cs:15,21 (KeyState, AllowedEffect), PreviewEditorKeyEventArgs.cs:11 (IsInputKey).
     Delete; drop the two drag constructor arguments. Gain ~20 lines. Risk none for behavior (never read); tests that construct the args need editing. Effort small.
  
  10. **Prj2 writer branch that cannot run** - TombLib.Data/LevelData/IO/Prj2Writer.cs:27,64-71. `Filter.FilterLevelSettings` is never set (only TombEditor/RoomClipboardData.cs:63 builds a Filter).
      Remove the flag and branch; `Filter` can become a `Predicate<Room>`. Gain ~12 lines, clearer save path. Risk none. Effort small.
  
  11. **Unused TombEngine compiler items** - TombLib.Compilers/LevelData/Compilers/TombEngine/Structs.cs:20 (TombEngineAnimationBlendType); TombEngineTexInfoManager.cs:1143-1148 and 1261-1318 (six `*MapPath` values written, never read).
      Delete, with the path callback parameter. Gain ~25 lines. Risk none for output. Effort small.
  
  12. **Two identical JSON type enums plus a mapper** - TombLib.Scripting.TRX/JsonSchema/JsonSchemaPropertyType.cs, Models/TRXGameFlowPropertyType.cs, Services/TRXGameFlowSchemaService.cs:89-110.
      Use the public enum in the index builder and descriptor. Gain ~40 lines. Risk none (same members, same order). Effort small.
  
  13. **"Top-level key: value" token walk written three times** - TombLib.Scripting.TRX/Writers/TrxScriptWriter.cs:397, Navigation/TrxDocumentSymbolProvider.cs:55, Services/TrxLevelsLocator.cs:50-85.
      One enumerator over tokens. Gain ~40 lines. Risk low: the three filters differ slightly (value kind, bare keys), so keep those at the callers. Effort small.
  
  14. **Light and flyby loading repeated per chunk version** - TombLib.Data/LevelData/IO/Prj2Loader.cs, `ObjectFlyBy`/`2`/`3` and `ObjectLight`...`Light5` cases (about lines 1470-1700).
      One `ReadFlybyBase` and one `ReadLightBase`; version differences stay in the cases. Gain ~70 lines. Risk low to medium: old chunk versions may have no golden. Effort small.
  
  15. **Two lazy dictionary views instead of LINQ** - TombLib.Data/Utils/DictionarySelect.cs, DictionaryWhere.cs; used by NG/NgParameterInfo.cs:149-228, Wad/Catalog/TrCatalog.cs:512-534, TombEditor/Hotkey.cs:147.
      Replace with `ToDictionary`. Gain ~290 lines. Risk medium: a snapshot replaces a live view, and list order must be checked. Effort small.
  
  16. **Preview mesh upload written twice** - TombLib.Rendering/Rendering/Preview/WadObjectPreviewRenderer.cs:925-975 and 1419-1480 (bounds accumulator, range loop, vertex buffer, `PerObject`).
      Extract a bounds helper and `CreatePerObject`. Gain ~30 lines. Risk low: usage flag and debug name stay parameters. Effort small.
  
  17. **GizmoRenderer repeats ColoredPrimitiveBatch** - TombLib.Rendering/Rendering/Preview/GizmoRenderer.cs:40-115 and ColoredPrimitiveBatch.cs:25-105 (vertex layout, pipeline description, view constants, growing vertex buffer).
      Share a small "colored vertex buffer + pipeline" type. Gain ~50 lines. Risk low: depth state and the second spoke pipeline differ. Effort medium.
  
  18. **Own comparer wrapper the runtime has** - TombLib.Data/Utils/NaturalComparer.cs:7-20; used at GeometryIO/Importers/Assimp.cs:72,351,365.
      Use `Comparer<string>.Create(NaturalComparer.Do)`. Gain ~15 lines. Risk none. Effort small.
  
  19. **Backward word-type scan twice in one method** - TombLib.Scripting.IrisScript/Services/IrisScriptLineService.cs:59 and 98.
      Extract one local function returning the found type or null. Gain ~12 lines. Risk low: the first copy also `break`s afterwards, which stays at the caller. Effort small.
  
  Real bug, separate from the cleanups: TombLib.Data/Utils/PathC.cs:66 (`TryFindFile`) joins paths with `basePath.Union(filePath)`, which drops any folder name that appears twice (e.g. `a/levels` + `a/x.tga` loses the second `a`); it should be `Concat`.
  
  Not looked at closely: the backends of Rendering.Graphics, Scripting.Wpf, Scripting.Engines, Updates, `LevelData/Analysis`, `Building` and `Blueprints` (dead-code and clone scans only), the third-party ImageQuantizer, the binary struct files, and the TombLib tests.
