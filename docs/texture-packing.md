# The texture packers

Each compiler has one: `Compilers/Util/TexInfoManager.cs` for the classic engines and `Compilers/TombEngine/TombEngineTexInfoManager.cs`. Both hold only the
order of the work and what goes into the level file. The parts that do the work are small classes, most of them shared by both in `Compilers/TexturePacking`.

## What they do

1. **Collect.** Each face asks for its texture (`TextureRequest`). It gets the number of a texture info and how far its corners have to be turned (`FaceTexture`).
2. **Place.** The areas get a place on the texture pages.
3. **Draw.** The pictures, their borders, bump maps and material maps are copied to the pages.
4. **Write.** Texture infos and animations go into the level file.

## Who does what

| Class | Job |
|---|---|
| `TextureCollector` | Answers a face: a frame of an animation, an area that is there, or a new one |
| `TextureAreaCollection` | The areas that belong together. `Find` and `FindNear` search and change nothing, `Add` adds |
| `ParentTextureArea`, `ChildTextureArea` | A rectangle that goes onto a page as one picture, and the areas of the faces in it. `ParentTextureArea.Use` notes what a face needs |
| `TextureAnimations`, `TextureAnimation` | Which animation a face shows. All shapes of all sets are prepared; the first face that shows one brings a copy of it into the level |
| `TexInfoLookupRules` | When two textures and two corners count as the same, for each packer |
| `CopiedPicture` | The same picture in a level texture and in the texture of an object ("Remap animated textures") |
| `EqualPictures` | Areas with equal pixels share one place |
| `ClassicTexturePages`, `CustomBumpMaps`, `ScrollingPicture` | Classic: the pages of rooms, objects and bump maps |
| `TombEngineAtlasBuilder`, `TombEngineMaterialMaps` | TombEngine: the atlases, one for each animation, and the maps of the materials |
| `ClassicTexInfo`, `TombEngineTexInfo` | A texture info in the form that the level file needs |

What a reader has to know:

- **The order of the faces matters.** The first face that shows an area gives it its corners, and the first one that shows an animation decides its place among the sequences. So the faces cannot ask
  from several threads.
- **Pages, borders and the file stay separate**, because the engines really differ there.
- The stored results of `TexturePackingGoldenTests` hold the output of both packers. When the cleanup of a part changes one, the code is wrong and not the result.

## What decals need

The condition for the turn ([face-overlays.md](face-overlays.md)) comes with the first face that has one. It is a new value of `TextureRequest`, and three places have to respect it:

- `TextureAreaCollection.FindIn` passes over an area whose turn does not fit. This is one place for ordinary textures and for animations.
- `TextureAreaCollection.Add` turns the corners of a new area until the turn fits. Today the first corner becomes the top left one.
- `TextureAnimations.Show` turns the corners of all frames of a copy in the same way, when a face shows the animation only with another turn.

## Known faults

They change level files when they are fixed, so each needs a decision and new stored results.

- **Triangles with a scrolling texture (TR4, TR5, TRNG).** The engines scroll quads only, so the packer answers with the texture info of a quad and `FaceTexture.ConvertToQuad`. Only the triangles of a
  room respect that. With "Remap animated textures" the triangles of merged statics, of imported geometry (`Compilers/Rooms.cs`) and of objects (`Compilers/Wad.cs`) can get such an info too, and they
  stay triangles. A turn of three corners is lost then, so the texture can lie turned on the face. Small for the rooms: the same branch in two more places. The mesh of an object counts its triangles
  before it asks, so it needs more there.
- **The same texture file twice in a level** counts as one texture. Areas with other bump map strengths get those of the texture that a face showed first. In TombEngine this also holds when the two
  have different bump map files. Small, in the two rules classes.
- **A scrolling texture one pixel high ends the build** with "Parameter is not valid" (`ScrollingPicture`), because half of it has no height. Small.
- **Equal frames of a TombEngine animation** share a place, but the others stay on the atlas and cost space. Small.
- **A face from a group texturing tool enlarges the prepared animation**, so all later copies take the larger area too. This costs space on the pages only.
