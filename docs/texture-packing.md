# The texture packer: why it is hard to follow, and a plan

A plan, nothing is built. It is about `Compilers/Util/TexInfoManager.cs` (1263 lines) and `Compilers/TombEngine/TombEngineTexInfoManager.cs`
(1725 lines). The classic one was read from collecting to layout, the other one in part.

## What it does

1. **Collect.** Each face asks for its texture. The packer gives back a number and how far the corners of the face have to be turned.
2. **Place.** The areas get a place on the texture pages.
3. **Draw.** The pictures, their borders, bump maps and material maps are copied to the pages.
4. **Write.** Texture infos and animations go into the level file.

That is not much. The ideas in it are good, and turning faces to share infos is what makes large levels possible in the old engines.

## Why it is hard to follow

- **One class does all four steps** and remembers in flags which step it is in.
- **Asking changes the answer.** `GetTexInfo` looks like a search, but it also changes the area, the blend mode or the "top without border" mark of what it finds. So the
  order of the faces matters, and nobody can move a call without risk.
- **One number has three meanings.** `TexInfoIndex` is the place of a frame in its animation, then the real number in the level, and -2 for "nothing".
- **Animations are found by a detour.** All shapes of all animations are made as if they were ordinary textures. The first face that fits makes a real copy, and then the same method calls
  itself to find that copy. Nothing in the names says so. This is where the decals got lost ([face-overlays.md](face-overlays.md)).
- **Four methods share two names** (`AddTexture`, twice in each packer) and take up to five yes/no values, so a call does not say what it wants.
- **The two packers are copies that grew apart.** The search and the animation part are nearly the same, but a fix must be made twice.
- One comment says "Do not parallelize this. For some reason it breaks everything."

Already better: small parts with tests lie in `Compilers/TexturePacking` (turning corners, comparing coordinates, the shapes of animations, borders, placing on a page), and
stored results of 14 packed cases compare the output.

## Things that look wrong

Found while reading and not proven. Check each one with a test, and fix it on its own, not inside the cleanup.

- `GetTexInfo` (classic) replaces the coordinates it looks for when another texture set shows the same picture. They stay replaced for all areas after that one. Only with
  "Remap animated textures".
- `TextureSimilar` compares the middle point of the picture with itself, and at a place that does not depend on the area. Harmless, because the whole area is compared afterwards.
- The TombEngine packer has a grid to find areas quickly, but each search without a result still goes over all of them. That is every new texture, so the grid helps least where it is needed
  most.
- Two older ones are in [open-work.md](open-work.md), "Level compilers": the grid is not updated when an area grows, and two textures with the same hash code count as one.

## The plan

No rewrite. The output is byte for byte the same after each step.

| Step | What | Size |
|---|---|---|
| 1 | More stored results first: animated sets with frames, turned, mirrored and as triangles, the same picture in a level texture and a wad, "Remap animated textures", the same faces in another order | small |
| 2 | Name things: one small type for "what I want" (texture, for a room or not, triangle or not) instead of the yes/no values; one type for a frame number and one for a texture info number | small |
| 3 | Split search and change: `Find` changes nothing, `Use` notes what the face needs | medium |
| 4 | Take the animations out into a class of their own: "which animation does this face show, and with which turn?" | medium |
| 5 | Take placing, drawing and writing out of both classes. The TombEngine material maps get their own class | medium |
| 6 | One search for both packers. Pages, borders and the file stay separate, because they really differ | medium |
| 7 | The condition for the turn that decals need | small |

Stop after step 5 when step 6 would need many special cases.

**When.** Before decals (step 7 is their first part) and before the speed work on compiling, which wants to change the same search. It does not depend on the rework of `Room` and
`RoomGeometry`. Decided: it is a pull request of its own, after the one with the fixes.

**Check at the end:** the large TRNG level and a TombEngine level, compiled before and after, must be the same byte for byte.
