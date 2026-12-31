// Room geometry pass: world-space position + per-vertex tint, atlas UV
// and a separate "grid UV" (the raw VertexEditorUVs from RoomGeometry,
// values in {-1, 0, 1} at the four sector-face corners).
//
// Grid line algorithm: ported verbatim from the legacy RoomShaderPS.hlsl.
// Uses screen-space derivatives (length of (ddx, ddy), not fwidth) to
// keep a constant pixel width regardless of distance, and adds a diagonal
// line component that catches the sector-face split. Lines render BLACK
// (multiplicative darkening) — same look as the original.
//
// Bindings:
//   b0  ViewParams : float4x4 ViewProjection; float GridLineWidth; ...
//   t0  Atlas      : Texture2DArray (BGRA8 atlas pool: layer 0 holds the
//                    white pixel + sector arrows + the first batch of level
//                    textures, additional layers spill over when full)
//   s0  AtlasSamp  : SamplerState
//   t8  SelectionMask : StructuredBuffer<uint> (one byte per sector of the
//                    selection's bounds; read when SelectionMasked != 0).
//                    DX11 binds storage buffers after the texture slots t0-t7,
//                    OpenGL at the Vulkan binding number.
//
// Vertex layout (stride 28):
//   POSITION  : float3   (world space)
//   COLOR     : float3   (RGB tint, 0..1)
//   TEXCOORD0 : float2   (atlas UV, R16G16_UNorm)
//   TEXCOORD1 : float2   (grid UV = raw VertexEditorUVs, R16G16_Float)
//   TEXCOORD2 : uint     (atlas array layer, R32_UInt)

#include "Bindings.hlsli"

VK_BINDING(0, 0)
cbuffer ViewParams : register(b0)
{
    #include "SceneView.hlsli"
    #include "LevelView.hlsli"
    // x: 1 draws the lighting on white; yzw: the selection colour. One vector, so that the
    // std140 rules of OpenGL and the packing of Direct3D give the same offsets.
    float4 LightingAndOutline;
    int4 SelectionArea;
    int4 HighlightArea;
    // Per tile: atlas start and end (16-bit UNorm pairs), layer, flags (bit 0 overlay;
    // bits 1-2 fit into a half of a split sector, 1 the whole half, 2 a square in
    // it; for the whole half bits 3-4 its corner at the right angle, bit 3 east,
    // bit 4 south; for a square bits 5-12 and 13-20 its west and north sides and
    // bits 21-28 its size, in 255ths of the sector). Tiles 28-59 are the halves of
    // split floors and ceilings.
    uint4 Arrows[60];
    // Non-zero when the selection is not the whole SelectionArea rectangle, or
    // holds halves: SelectionMask then says which parts of which sectors of that
    // rectangle are selected.
    uint SelectionMasked;
    // The brightest light that the game shows, when the vertices have all of their light because the
    // fog takes from it before the game cuts it off; else 0, and the vertices are cut off already.
    float MaxRoomLight;
    // Two numbers, because a vector would not keep its place in OpenGL.
    uint RoomPadding0;
    uint RoomPadding1;
#define FOG_CONSTANTS
    #include "Fog.hlsli"
};

VK_BINDING(1, 0) Texture2DArray Atlas     : register(t0);
VK_BINDING(2, 0) SamplerState   AtlasSamp : register(s0);
// Row by row over SelectionArea (Z, then X, both from the lowest), 4 sectors
// to a word, lowest byte first. A byte: bit 0 selected; bit 1 only a half;
// bit 2 the half is on the ceiling; bits 3-4 its corner at the right angle
// (SectorEdge); bit 5 it is the solid half of a diagonal wall; bit 6 the arrow
// moves the half whole, so it shows the plain tile 0 of the whole face.
VK_BINDING(3, 0) StructuredBuffer<uint> SelectionMask : register(t8);

// Layer bits of a vertex (LevelRenderer): in the texture views the face draws its texture, or it
// is invisible and draws its grid outline alone. Every other face, and every face of the geometry
// view, draws its sector color and carries the geometry flags in its color alpha. Both bits mark a
// second face that only adds the light above 1.0 to the face below it.
static const uint TextureFaceBit = 128u;
static const uint InvisibleFaceBit = 64u;
static const uint AddedLightBits = TextureFaceBit | InvisibleFaceBit;

// The blend mode of an added light without the texture of its face.
static const uint PlainLight = 15u;

// The sector of an added light that shows no selection (LevelRenderer.NoSector).
static const uint NoSector = 0xffffff00u;

// Layer bits that the vertex shader passes on: the sector is highlighted, the face shows the
// selection outline, it draws its sector color, it is invisible, it only adds light,
// and the face below it adds its texture.
static const uint HighlightedOut = 64u;
static const uint SelectedOut = 128u;
static const uint SectorFaceOut = 256u;
static const uint InvisibleOut = 512u;
static const uint AddedLightOut = 1024u;
static const uint TextureIsAddedOut = 2048u;

struct VsIn
{
    VK_LOCATION(0) float3 PositionWS : POSITION;
    // Alpha carries the blend mode or the geometry arrow index and overlay flags.
    VK_LOCATION(1) float4 Color      : COLOR;
    VK_LOCATION(2) float2 Uv         : TEXCOORD0;
    VK_LOCATION(3) float2 GridUv     : TEXCOORD1;
    VK_LOCATION(4) uint   Layer      : TEXCOORD2;
};

struct VsOut
{
    float4 PositionCS    : SV_Position;
    float4 Color         : COLOR;
    float2 Uv            : TEXCOORD0;
    float2 GridUv        : TEXCOORD1;
    float3 WorldPosition : TEXCOORD2;   // for the depth-of-field overlay
    nointerpolation uint Layer : TEXCOORD3;
    // Atlas start and end of the arrow and its fit flags (Arrows[].w >> 1), or zero
    // when the face shows no arrow fitted into a half.
    nointerpolation uint3 Arrow : TEXCOORD4;
    // The light above MaxRoomLight, which shows only where the fog has lowered the light.
    float SpareLight : TEXCOORD5;
};

// Per-axis derivative length, used as the "resolution" of the grid UV in
// the legacy shader. Equivalent to length(ddx(v), ddy(v)).
float ddAny(float value)
{
    return length(float2(ddx(value), ddy(value)));
}

#include "LevelOverlay.hlsli"
#include "Fog.hlsli"

// The selected part of a sector as a byte of SelectionMask; 0 when the sector
// is not selected.
uint SelectedPart(int2 sector)
{
    if (any(sector < SelectionArea.xy) || any(sector > SelectionArea.zw))
        return 0u;

    if (SelectionMasked == 0u)
        return 1u;

    int2 local = sector - SelectionArea.xy;
    uint index = (uint)(local.y * (SelectionArea.z - SelectionArea.x + 1) + local.x);
    return (SelectionMask[index >> 2] >> ((index & 3u) * 8u)) & 255u;
}

// Whether a face shows the selected part of its sector: a whole sector shows
// on every face, a half only on the floor or ceiling triangle that draws it,
// and the solid half of a diagonal wall on the diagonal faces. All vertices of
// a face give the same answer. A face in its sector color reads its half from
// its arrow tile (tiles 28-59 are the halves of split surfaces: bit 1 the
// sloped half, bits 2-3 the split minus one, bit 4 the ceiling; tiles 13-27
// the diagonal faces), a face with a texture from the high four bits of its blend
// mode (0 none, 1 + the half, 9 a diagonal face).
bool FaceShowsPart(uint part, uint flags, bool sectorFace)
{
    if ((part & 2u) == 0u)
        return true;

    // 8 | ceiling | corner << 1 for a triangle of a half, 16 for a diagonal face.
    uint faceHalf;

    if (sectorFace)
    {
        uint index = flags >> 2;
        uint tile = index - 28u;
        uint named = (tile >> 2) & 3u;
        uint corner = (tile & 2u) != 0u ? named : (named + 2u) & 3u;
        faceHalf = index >= 28u ? 8u | (tile >> 4) | (corner << 1) : (index >= 13u ? 16u : 0u);
    }
    else
    {
        uint code = flags >> 4;
        faceHalf = code == 9u ? 16u : (code != 0u ? 8u | (code - 1u) : 0u);
    }

    return faceHalf == (8u | ((part >> 2) & 7u)) || (faceHalf == 16u && (part & 32u) != 0u);
}

// D3D11 reports a zero-based instance ID even when a draw starts at a later instance.
#ifndef SPIRV
cbuffer DrawOffset : register(b5)
{
    uint FirstInstance;
};
#endif

VsOut vs_main(VsIn input, uint activeRoom : SV_InstanceID)
{
#ifndef SPIRV
    activeRoom += FirstInstance;
#endif
    VsOut o;
    o.PositionCS    = mul(ViewProjection, float4(input.PositionWS, 1.0));
    o.Color         = input.Color;

    uint flags = (uint)(input.Color.a * 255.0 + 0.5);
    bool sectorFace = (input.Layer & TextureFaceBit) == 0u;
    bool addsLight = (input.Layer & AddedLightBits) == AddedLightBits;
    bool invisible = !addsLight && (input.Layer & InvisibleFaceBit) != 0u;

    o.SpareLight = 0.0;

    // Apply game-specific precision before interpolation. Faces in their sector colors are not lit.
    if (RoomLightMode >= 0 && !sectorFace)
    {
        float3 light = input.Color.rgb * 2.0;
        if (RoomLightMode == 1)
            light = floor(light * 32.0) / 32.0;
        else if (RoomLightMode == 2)
            light = dot(light, float3(0.2126, 0.7152, 0.0722));

        if (MaxRoomLight > 0.0)
        {
            // The second face has the light above 1.0 alone.
            float limit = addsLight ? MaxRoomLight - 1.0 : MaxRoomLight;
            o.SpareLight = max(light.r - limit, 0.0);
            light = min(light, min(limit, 1.0));
        }

        o.Color.rgb = light;
    }

    o.Uv            = input.Uv;
    o.GridUv        = input.GridUv;
    o.WorldPosition = input.PositionWS;
    o.Layer = (input.Layer & 63u) | (sectorFace ? SectorFaceOut : 0u) | (invisible ? InvisibleOut : 0u) | (addsLight ? AddedLightOut : 0u);

    // Without a sector, the high bits of the blend mode name no half.
    if (addsLight && (input.Layer & NoSector) == NoSector && flags > 15u)
        o.Layer |= TextureIsAddedOut;

    o.Arrow = 0u;

    if (sectorFace)
        o.Color.a = flags & 1u;

    if (activeRoom != 0u)
    {
        int2 sector = int2((input.Layer >> 8) & 4095u, input.Layer >> 20);

        if (!addsLight && all(sector >= HighlightArea.xy) && all(sector <= HighlightArea.zw))
            o.Layer |= HighlightedOut;

        uint part = SelectedPart(sector);

        if (part != 0u && FaceShowsPart(part, flags, sectorFace))
        {
            // A face in its sector color takes the selection color and arrow, as in the geometry view;
            // a face with a texture, or an invisible one, takes an outline in the selection color.
            if (sectorFace && !invisible)
            {
                uint4 tile = Arrows[(part & 64u) != 0u ? 0u : flags >> 2];
                float2 start = float2(tile.x & 65535u, tile.x >> 16);
                float2 end = float2(tile.y & 65535u, tile.y >> 16);
                o.Uv = lerp(start, end, abs(input.GridUv)) / 65535.0;
                o.Layer = (o.Layer & ~63u) | tile.z;
                float dim = (flags & 2u) != 0u ? 0.7 : 1.0;
                o.Color.rgb = floor(saturate(LightingAndOutline.yzw * dim) * 255.0 + 0.5) / 255.0;
                o.Color.a = tile.w & 1u;
                o.Arrow = uint3(tile.xy, tile.w >> 1);
            }
            else
            {
                o.Layer |= SelectedOut;
            }
        }
    }

    return o;
}

// Fits the arrow picture into the half of a split sector that the fragment lies in.
// The whole half, measured from the half's corner at the right angle along its two
// legs: the picture's corners at the half's three corners stay there and its far
// corner moves to the middle of the diagonal (the inverse of that bilinear map).
// A square: the picture keeps its shape in the square that the tile names, which
// the CPU places inside the half. Branchless, so the derivatives of the grid pass
// stay valid. Returns 0 where the half shows no picture (outside the square),
// else 1; faces without a fitted arrow keep their UV.
float FitArrow(uint3 arrow, float2 gridUv, inout float2 uv)
{
    uint fit = arrow.z & 3u;
    float2 corner = float2((arrow.z >> 2) & 1u, (arrow.z >> 3) & 1u);
    float2 legs = abs(abs(gridUv) - corner);

    float slant = legs.x - legs.y;
    float root = sqrt(max((2.0 - slant) * (2.0 - slant) - 8.0 * legs.y, 0.0));
    float along = 0.5 * (2.0 - slant - root);
    float2 wholeHalf = abs(corner - saturate(float2(along + slant, along)));

    float2 squareStart = float2((arrow.z >> 4) & 255u, (arrow.z >> 12) & 255u) / 255.0;
    float squareSize = max((float)((arrow.z >> 20) & 255u), 1.0) / 255.0;
    float2 inSquare = (abs(gridUv) - squareStart) / squareSize;

    float2 picture = fit == 2u ? saturate(inSquare) : wholeHalf;
    float2 start = float2(arrow.x & 65535u, arrow.x >> 16);
    float2 end = float2(arrow.y & 65535u, arrow.y >> 16);

    uv = fit != 0u ? lerp(start, end, picture) / 65535.0 : uv;
    return fit == 2u && (any(inSquare < 0.0) || any(inSquare > 1.0)) ? 0.0 : 1.0;
}

// The color of a face in the geometry view: its sector color, with the overlay picture added to it,
// or taken away from a bright color, when overlay is 1.
float4 SectorColor(float3 color, float4 picture, float overlay)
{
    float  bright     = dot(color * color, float3(0.299, 0.587, 0.114));
    float3 addRgb     = saturate(color + picture.rgb);
    float3 subRgb     = saturate(color - picture.rgb);
    float3 overlayRgb = bright > 0.64 ? subRgb : addRgb;
    float3 regularRgb = picture.rgb * color;

    return float4(lerp(regularRgb, overlayRgb, overlay), lerp(picture.a, 1.0, overlay));
}

// Adds the color of the selection to a face. A bright face has no room for more color, so what goes
// above white darkens the other channels instead and the selection stays visible.
float3 AddSelection(float3 color, float3 selection)
{
    float3 filled = saturate(color) + selection;

    return saturate(filled - max(max(max(filled.r, filled.g), filled.b) - 1.0, 0.0));
}

float4 ps_main(VsOut input) : SV_Target
{
    float2 uv = input.Uv;
    float arrowCoverage = FitArrow(input.Arrow, input.GridUv, uv);

    float4 sampled = 1.0;
    [branch]
    if (LightingAndOutline.x < 0.5)
        sampled = Atlas.Sample(AtlasSamp, float3(uv, (float)(input.Layer & 63u)));

    sampled.rgb *= arrowCoverage;

    float4 outColor;
    bool sectorFace = (input.Layer & SectorFaceOut) != 0u;

    // The flags of a face are the same at its three vertices, so every fragment of a
    // triangle, and of the quads that the derivatives read, takes the same side.
    if (sectorFace)
    {
        // ---- Sector classification colour + overlay sprites + grid: every face of the
        // geometry view, and the faces without a texture in the texture views. The white
        // lighting view keeps the overlay pictures; the atlas has no mipmaps, so level 0
        // is the texel that Sample reads.
        float4 picture = sampled;

        if (LightingAndOutline.x >= 0.5)
            picture = Atlas.SampleLevel(AtlasSamp, float3(uv, (float)(input.Layer & 63u)), 0.0) * float4(arrowCoverage.xxx, 1.0);

        outColor = (input.Layer & InvisibleOut) != 0u ? 0.0 : SectorColor(input.Color.rgb, picture, step(0.5, input.Color.a));
    }
    else
    {
        // ---- Texturing / Lighting mode: real textures + per-face blend modes.
        // Color.a carries the face BlendMode (0-15), packed by
        // LevelRenderer.PackColor. Color.rgb is the tint (full-bright in
        // texturing mode, per-vertex lighting in lighting mode).
        uint   blendMode = (uint)(input.Color.a * 255.0 + 0.5) & 15u;
        float3 texel     = blendMode == PlainLight ? 1.0 : sampled.rgb;
        float3 rgb       = texel * min(input.Color.rgb, 1.0) + max(input.Color.rgb - 1.0, 0.0) * 0.37;
        float  texA      = sampled.a;

        [branch]
        if (HasFog())
        {
            // Below 2 are the opaque and the see-through faces, and 11 is the alpha blending.
            int faceKind = blendMode < 2u || blendMode == 11u ? NormalFace : AdditiveFace;

            if ((input.Layer & AddedLightOut) != 0u)
                faceKind = (input.Layer & TextureIsAddedOut) != 0u ? AdditiveLightFace : LightFace;

            rgb = ShadeInFog(texel, input.Color.rgb, input.SpareLight, input.WorldPosition, faceKind);
        }

        outColor = float4(rgb * texA, texA);

        if (blendMode >= 2u)
        {
            // Zero alpha with premultiplied blending adds the source to the destination.
            outColor.a = 0.0;

            if (ShowExtraBlendingModes > 0.5 && blendMode != 2u && blendMode != PlainLight)
            {
                float2 wave = sin(input.GridUv * 8.0 * 3.14);
                float2 width = max(fwidth(wave), 0.00001);
                float2 pattern = 2.0 * smoothstep(-width, width, wave) - 1.0;
                float checker = 0.5 * pattern.x * pattern.y + 0.5;
                outColor.a = texA;

                switch (blendMode)
                {
                    case 5u:
                        outColor.rgb *= 1.0 - checker * 0.5;
                        outColor.a = checker * 0.8;
                        break;
                    case 8u:
                        outColor.rgb = abs(checker - outColor.rgb);
                        outColor.a = (1.0 - checker) * 0.5;
                        break;
                    case 9u:
                        outColor.rgb *= 1.0 - checker * 0.3;
                        outColor.a = checker * 0.8;
                        break;
                    case 10u:
                        outColor.rgb *= 1.0 - checker * 0.2;
                        outColor.a = checker * 0.5;
                        break;
                }
            }
        }
    }

    bool selected = (input.Layer & SelectedOut) != 0u;
    bool addsLight = (input.Layer & AddedLightOut) != 0u;
    float3 outline = 0.0;

    if ((input.Layer & HighlightedOut) != 0u)
        outColor.rgb = saturate(outColor.rgb + 0.2);

    if (selected)
    {
        outline = LightingAndOutline.yzw;

        if (addsLight)
        {
            // Only what is missing from the selected face below up to the selected face with all its light.
            float3 below = sampled.rgb;

            [branch]
            if (HasFog())
                below = ShadeInFog(sampled.rgb, 1.0, input.SpareLight, input.WorldPosition, NormalFace);

            below *= sampled.a;
            float3 selection = outline * 0.1 * sampled.a;
            outColor.rgb = max(AddSelection(below + outColor.rgb, selection) - AddSelection(below, selection), 0.0);
        }
        else
        {
            outColor.rgb = AddSelection(outColor.rgb, outline * 0.1 * outColor.a);
        }
    }

    if (sectorFace || selected)
    {
        float2 absUV = abs(input.GridUv);

        // Perspective-corrected width: 10 (default) * 1024 / clip-w - 0.5.
        float lineWidth = (GridLineWidth * 1024.0) / input.PositionCS.w - 0.5;

        float resolutionX        = ddAny(input.GridUv.x);
        float resolutionY        = ddAny(input.GridUv.y);
        float resolutionDiagonal = ddAny(input.GridUv.x + input.GridUv.y);

        float distanceX = min(absUV.x, 1.0 - absUV.x);
        float distanceY = min(absUV.y, 1.0 - absUV.y);
        float distanceDiagonal = min(
            abs(input.GridUv.x + input.GridUv.y + 1.0),
            abs(input.GridUv.x + input.GridUv.y));

        float lineX        = distanceX        / resolutionX        - lineWidth;
        float lineY        = distanceY        / resolutionY        - lineWidth;
        float lineDiagonal = distanceDiagonal / resolutionDiagonal - lineWidth;

        float sectorAreaStrength = clamp(min(min(lineX, lineY), lineDiagonal), 0.0, 1.0);

        // The outline of the face below keeps its color.
        outColor.rgb = lerp(addsLight ? 0.0 : outline, outColor.rgb, sectorAreaStrength);
        outColor.a = addsLight ? 0.0 : 1.0 - (1.0 - outColor.a) * sectorAreaStrength;
    }

    outColor *= RoomAlpha;
    outColor.rgb = ApplyDof(outColor.rgb, input.WorldPosition);
    ApplyBrushOverlay(outColor.rgb, outColor.a, true, input.PositionCS, input.WorldPosition, GridLineWidth);    clip(dot(outColor, float4(1, 1, 1, 1)) - 0.02);
    return outColor;
}
