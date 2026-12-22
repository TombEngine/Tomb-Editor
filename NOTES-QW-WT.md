# NOTES: QW-WT, WadTool and wad IO quick wins

Four bug fixes from GitHub issues, one commit each. No agent commands were added or changed, and no agent-bridge file
was touched.

## #1307: the scroll grid drifts on looping animations

- **Cause.** `AnimationEditorWindowViewModel.Playback.cs` moved the grid by
  `Vector3.Lerp(startVel, endVel, frame / realRangeNumber)`. A loop plays frames 0 to `realRangeNumber - 1`, so the last
  frame got `(N - 1) / N` of the way to the end velocity, never all of it. Over one loop the grid moved by
  `N * (s + e) / 2 + (s - e) / 2`, so an animation with start 50 and end -50 drifted by 50 units on every loop,
  whatever its length.
- **Engine.** TombEngine, `Game/Animation/Animation.cpp`, `AnimData::GetFixedMotion`:
  `alpha = frameNumber / max(EndFrameNumber, 1)`, then reads the fixed motion curves at `alpha`. `AnimateItem` calls it
  after the frame number has advanced and wrapped to the next frame, so a loop applies frames 0 to `EndFrameNumber`.
  The level compiler (`TombLib/.../Compilers/TombEngine/Structs.cs`) writes each curve as a Bezier with its handles on
  its end points, which is a straight line in `alpha`, and `BezierCurve2::GetY` (`Math/Objects/BezierCurve2.cpp`) holds
  the end values outside 0 to 1. `EndFrameNumber` is `min(EndFrame + 1, real frames) - 1` (`Compilers/TombEngine/Wad.cs`),
  which is the editor's `realRangeNumber - 1`.
- **Fix.** `TombLib/TombLib/Wad/AnimationVelocity.cs`: `AtFrame(start, end, frame, frameCount)` =
  `Lerp(start, end, clamp(frame / max(frameCount - 1, 1), 0, 1))`, used by the scroll grid. Over one loop the grid now
  moves by `N * (s + e) / 2`, which is 0 for opposite velocities.
- **Classic engines.** The scroll grid serves every engine. The classic compiler (`Compilers/Wad.cs`) turns the velocities
  into a per-frame acceleration over `(keyframes - 1) * frameRate`, and TRX (`src/trx/game/items/anim.c`) applies
  `velocity + acceleration * frame_ofs`. For an animation that plays to its last keyframe this is the same line as
  TombEngine's. For an animation whose end frame is cut short, the classic games do not reach the end velocity; the
  preview follows TombEngine, as before.
- **Test (Linux, passes).** `Tests/TombLib.Tests/Wad/AnimationVelocityTests.cs`: first and last frames, a loop with
  opposite velocities ends where it started (2, 7, 31 and 181 frames), one-frame animations, frames outside the range.
- **Check on Windows to close the issue.** Import the two animations from the issue into a Lara wad (TombEngine), open
  the animation editor with Rendering > Scroll grid on, and play `0582_TestAnimSpeed_FullLength` for several loops:
  Lara should return to the origin on every loop instead of creeping forward. The shorter one should still behave.

## #1244: "Automatic fit" ignores the limit for meshes of more than 256 vertices

- **Cause.** `PanelRenderingMesh.SafeVertexRemapLimit` computed `step = (trunc(N / 256) - 1) * 256` and
  `limit = min(N - step - 1, 127)`. For any `N > 256`, `N - step - 1` is at least 255, so every large mesh got 127.
- **Derivation of the rule.** The TRF thread named in the code comment cannot be reached from here. The issue gives the
  rule measured in game (TR4/TRNG, LARA_SKIN): up to 255 vertices, 127; 257 to 511, `N - 256 - 1`; 513 to 767,
  `N - 512 - 1`; 769 to 1023, `N - 768 - 1`; each capped at 127, with the example that 327 vertices allow 70. That is
  "the size of the last block of 256 vertices, minus one, never above 127", the shape the old code was written for
  with one block too many subtracted. The issue does not list 256 and 512. Read literally, its formula would give -1
  there (no safe index at all); read as "the last block", a full last block gives 255, capped to 127, which is also what
  the old code returned. I kept 127 for exact multiples of 256 and up to 256 vertices, so nothing changes where the issue
  says nothing. Confidence: high for the ranges the issue lists, which match the old code's own structure; the exact
  multiples are the one inference, and they keep the previous behavior.
- **Fix.** `TombLib/TombLib/Wad/SkinJointVertexLimit.cs`: `GetHighestSafeIndex(vertexCount)` =
  127 up to 256 vertices, else `min((N - 1) % 256, 127)`. `SafeVertexRemapLimit` keeps the TombEngine check
  (no limit) and calls it. The remap warning, the vertex colors of the remap mode and "Automatic fit" all use the
  property, so all of them follow.
- **Test (Linux, passes).** `Tests/TombLib.Tests/Wad/SkinJointVertexLimitTests.cs`: 255, 256, 257, 327, 511, 512, 600.
- **Check on Windows to close the issue.** Open the demo mesh of the issue (327 vertices) in the mesh editor of a TR4
  wad, choose the vertex remap mode, and check that vertices above 70 are drawn as out of range; run "Automatic fit"
  and check that the connection vertices end at 70 or below. In game (TR4 or TRNG), the skin joints should hold.

## #906: adding a texture that is already listed does nothing, silently

- **Cause.** `MeshEditorWindowViewModel.AddTexture` skipped an image whose hash was already in `Textures` with
  `continue`, without selecting anything or saying so.
- **Fix.** The loop is now `AddTextureFiles(paths, isExternal)` (internal, so the test can call it without the file
  dialog). For an image already in the list, the existing entry is selected and the view model's existing
  `MessageRaised` mechanism shows an Info message that names the chosen file and the entry it matches (the entry's
  list name, for example `[Ext] texture.png` or `Untitled (256x256)`). Like every other message of this view model, the
  text is English: the mesh editor view model is not localized yet, and localizing it is a change of its own.
- **Test (Windows only).** `Tests/WadTool.Tests/Features/Dialogs/MeshEditor/MeshEditorWindowViewModelTests.cs`,
  `AddingAnImageThatIsAlreadyListed_SelectsItsEntryAndSaysSo`. It builds the view model, which needs WPF
  (`WindowsBase`), so it fails on Linux with `FileNotFoundException` and is not in the Linux baseline.
- **Check on Windows to close the issue.** Open the mesh editor, add a texture, select another one, then add the same
  image again (also from a copy under another name): the list must not grow, the first entry must be selected, and a
  popup must name it.

## #1324: external texture paths are lost when a project moves

- **Cause, verified in code.** The loader already tried the stored absolute path and then the relative path from the
  wad's folder, but two things broke the link:
  1. When the file loaded through the relative path, the image's `FileName` was still set to the stored absolute path,
     which no longer existed. `Wad2Writer` derives both stored paths from `Image.FileName`, so the next save wrote the
     old absolute path and a relative path that pointed back to the old place. After a second move the texture was
     lost.
  2. When no file loaded, the loader used the copy stored in the wad and set the file name to `null`, so the next save
     wrote the texture as embedded and the link was gone for good, even once the file came back.
- **Fix.** `TombLib/TombLib/Wad/ExternalTextureFile.cs` lists the files to try: the stored absolute path, the relative
  path from the wad's folder, and, new, the file name in the wad's folder. `Wad2Loader` loads the first that works and
  sets `Image.FileName` and `AbsolutePath` to it. When none loads it uses the stored copy, keeps the relative path from
  the wad's folder as the file (so a save writes the same link), and logs an NLog warning, the warning style of the
  wad IO code (`Wad2Writer`, `Tr4WadOperations`). A file that exists but fails to decode is also logged. A wad loaded
  from a stream without a file name no longer throws on a missing absolute path.
- **Embedded textures do not change.** Only a texture with a stored relative path is external; one without (an embedded
  texture, or any texture of a wad written before the relative path chunk existed, whose name chunk may still hold its
  source file) keeps an empty file name and no `AbsolutePath`, as before, so it stays embedded through a save. A first
  version of this fix gave such a texture its stored name as its file, which a save would have turned into an external
  link (found in review).
- **Test (Linux, passes).** `Tests/TombLib.Tests/Wad/Wad2ExternalTextureTests.cs`, in a temporary folder: a project
  moved twice still finds its texture; a missing texture uses the stored copy, keeps its link through a save and loads
  the file once it is back; a texture moved next to the wad is found there and linked there. All three fail on the old
  loader. A fourth test writes a wad whose embedded texture has a stored name but no relative path chunk (the chunk id
  is renamed in the file to one the loader skips, so every chunk size stays valid), with a different image at the named
  file: the texture keeps the stored pixels and no file name, and stays embedded through a save. It fails on the first
  version of this fix.
- **Check on Windows to close the issue.** Make a wad with an external texture in a project folder, save, rename the
  project folder, open and save the wad, rename the folder again and open it: the texture list must show the texture as
  external (`[Ext] ...`) and the material editor must open for it. Also delete the texture file, open and save the
  wad, put the file back and open the wad: it must load from the file again.
- **Not done.** WadTool shows no popup for a missing external texture: the warning goes to the log, and the texture
  still shows as `[Ext]` in the mesh editor. A popup would need the loader to return the list of missing files, which
  is a change to `Wad2`'s load API.

## Tests run on Linux

- `TombLib.Tests`, whole project: 475 passed, the failures are exactly those in `Tools/CloudSession/linux-test-baseline.txt`
  (18 more passing than the baseline count: the new tests).
- `WadTool.Tests --filter MeshEditorWindowViewModelTests`: the new test fails on Linux for lack of WPF, as expected; the
  three Vulkan tests are skipped there.
- Full solution build: 0 errors. No new warnings in the touched files (the warnings left in `MeshEditorWindowViewModel.cs`
  and `PanelRenderingMesh.cs` are on lines this branch did not change; `Wad2Loader.cs` has no nullable warning left, only
  the older CA2022 on the magic number read).

## Check on Windows

- Run `WadTool.Tests` (`MeshEditorWindowViewModelTests`) and `TombLib.Tests` (`Wad` folder).
- The manual checks under each issue above.

## Notes for review

- `Wad2Loader.cs` now has `#nullable enable` (AGENTS.md, Nullability), and the 13 warnings it showed are fixed:
  - the new `TryLoadExternalTexture` takes `string? wadFileName` and gives `[NotNullWhen(true)] out string? loadedPath`;
    the texture data and absolute path locals are nullable;
  - the Lua property name and value locals are nullable (the existing `IsNullOrEmpty` and null checks already guard them);
  - the texture and sprite tables start empty instead of `null`. A valid wad writes both chunks before anything that
    looks them up, so nothing changes for it; in a broken wad a lookup before the table now fails with
    `KeyNotFoundException` instead of `NullReferenceException`, and `ChunkReader` logs and skips that chunk either way;
  - a sprite chunk without image data now throws `InvalidDataException` with a message instead of a
    `NullReferenceException` inside `ImageC.FromByteArray`; `ChunkReader` handles both the same way.
- The new logger field of `Wad2Loader` is `s_logger` (AGENTS.md naming), although `Wad2Writer` still uses `logger`.
- Review nit not taken: picking several already-listed images in one file dialog shows one message per image. Merging
  them into one message needs a wording for mixed picks (some added, some already listed, which one ends selected), and
  the test of that view model runs only on Windows; left as is.
- Seen while reading, not changed: `AddTexture(isExternal: false)` keeps the file name that `ImageC.FromFile` sets on
  the image, and `Wad2Writer` treats any image with a file name as external, so "add embedded texture" seems to store
  an external link too (`ReplaceTexture` clears the file name for the embedded case). Worth an issue of its own.
