// Instanced object pass.
//
// Slot 0 (per-vertex, stride 24):
//   POSITION  : float3       (model-local space)
//   COLOR     : R32_UInt     (ObjectVertexColor)
//   TEXCOORD0 : R16G16_UNorm (atlas UV)
//   TEXCOORD6 : R32_UInt     (atlas array layer)
//
// Slot 1 (per-instance, stride 80):
//   TEXCOORD1..4 : float4 each (rows of the transposed model matrix)
//   TEXCOORD5    : float4       (RGBA tint)
//
// We upload the transposed model matrix from the CPU so that constructing
// it as `float4x4(row0, row1, row2, row3)` in HLSL and using mul(M, v)
// applies the same row-vector convention as the legacy renderer (and
// matches the cbuffer-uploaded ViewProjection above).

#include "Bindings.hlsli"

VK_BINDING(0, 0)
cbuffer ViewParams : register(b0)
{
    #include "SceneView.hlsli"
#ifdef LEVEL_OBJECT
    #include "LevelView.hlsli"
    // What only the rooms read (RoomGeometry.hlsl).
    float4 RoomConstants[64];
#define FOG_CONSTANTS
    #include "Fog.hlsli"
#endif
#ifdef SKINNED
    float4x4 Bones[128];
#endif
};

VK_BINDING(1, 0) Texture2DArray Atlas     : register(t0);
VK_BINDING(2, 0) SamplerState   AtlasSamp : register(s0);

struct VsIn
{
    VK_LOCATION(0) float3 PositionMS  : POSITION;
    VK_LOCATION(1) uint   Color       : COLOR;
    VK_LOCATION(2) float2 Uv          : TEXCOORD0;
#ifdef SKINNED
    VK_LOCATION(3) uint4 BoneIndex : BLENDINDICES0;
    VK_LOCATION(4) float4 BoneWeight : BLENDWEIGHT0;
    VK_LOCATION(5) uint Layer : TEXCOORD6;
#else
    VK_LOCATION(3) float4 InstMat0    : TEXCOORD1;
    VK_LOCATION(4) float4 InstMat1    : TEXCOORD2;
    VK_LOCATION(5) float4 InstMat2    : TEXCOORD3;
    VK_LOCATION(6) float4 InstMat3    : TEXCOORD4;
    VK_LOCATION(7) float4 InstTint    : TEXCOORD5;
    VK_LOCATION(8) uint   Layer       : TEXCOORD6;
#ifdef LEVEL_OBJECT
    VK_LOCATION(9) float4 NormalTint  : TEXCOORD7;
#endif
#endif
};

#ifdef LEVEL_OBJECT
// Layer bit that the vertex shader passes on: the instance is selected, so it has no fog.
static const uint SelectedOut = 0x20000000u;
#endif

struct VsOut
{
    float4 PositionCS : SV_Position;
    float3 Color      : COLOR;
    // Keep MSAA edge samples inside the face and its atlas region.
    centroid float2 Uv : TEXCOORD0;
    nointerpolation uint Layer : TEXCOORD1;
#ifdef LEVEL_OBJECT
    float3 WorldPosition : TEXCOORD2;
#endif
};

VsOut vs_main(VsIn input)
{
    VsOut o;
    uint3 channels = (input.Color >> uint3(0, 10, 20)) & 1023u;
    float3 vertexColor = channels * ((input.Color & 0x40000000u) ? 4.0 / 255.0 : 1.0 / 255.0);
    float4 position = float4(input.PositionMS, 1.0);
#ifdef SKINNED
    float4 worldPos = mul(Bones[input.BoneIndex.x], position) * input.BoneWeight.x
                    + mul(Bones[input.BoneIndex.y], position) * input.BoneWeight.y
                    + mul(Bones[input.BoneIndex.z], position) * input.BoneWeight.z
                    + mul(Bones[input.BoneIndex.w], position) * input.BoneWeight.w;
    o.Color = vertexColor;
#else
    float4x4 model = float4x4(input.InstMat0, input.InstMat1, input.InstMat2, input.InstMat3);
    float4 worldPos = mul(model, position);

    float4 tint = input.InstTint;
#ifdef LEVEL_OBJECT
    // A moveable can mix normal-lit and vertex-lit bones in the same batch.
    if ((input.Color & 0x80000000u) != 0)
        tint = input.NormalTint;

    // Negative alpha selects classic WAD luminance before the instance tint.
    if (tint.a < 0.0)
        vertexColor = dot(vertexColor, float3(0.2126, 0.7152, 0.0722)).xxx;
    o.Color.rgb = tint.a > 0.0 ? tint.rgb : vertexColor * tint.rgb;
#else
    o.Color.rgb = lerp(vertexColor * tint.rgb, tint.rgb, tint.a);
#endif
#endif
#ifdef LEVEL_OBJECT
    o.WorldPosition = worldPos.xyz;
#endif
    o.PositionCS = mul(ViewProjection, worldPos);
    o.Uv          = input.Uv;
    o.Layer       = input.Layer;
#ifdef LEVEL_OBJECT
    // Keep the alpha-test bit only for eligible faces of opted-in imported instances.
    if (input.NormalTint.x == 0.0)
        o.Layer &= ~0x40000000u;

    // The tint of a selected instance has an alpha of 2.0.
    if (tint.a > 1.5)
        o.Layer |= SelectedOut;
#endif
    return o;
}

#ifdef LEVEL_OVERLAYS
#include "LevelOverlay.hlsli"
#endif
#ifdef LEVEL_OBJECT
#include "Fog.hlsli"
#endif

float4 ps_main(VsOut input) : SV_Target
{
    // The high bit distinguishes imported faces from WAD faces in mixed batches.
#ifdef LEVEL_OBJECT
    uint layer = input.Layer & 0x1fffffffu;
#else
    uint layer = input.Layer & 0x7fffffffu;
#endif
    float4 sampled = Atlas.Sample(AtlasSamp, float3(input.Uv, (float)layer));
    float cutoff = (input.Layer & 0x80000000u) && AlphaCutoff >= 0.0 ? 0.05 : AlphaCutoff;

#ifdef LEVEL_OBJECT
    if (input.Layer & 0x40000000u)
        sampled.a = step(0.5, sampled.a);
#endif
    if (sampled.a <= cutoff)
        discard;
    float3 highlight = max(input.Color.rgb - 1.0, 0.0) * 0.37;
    float3 rgb = sampled.rgb * min(input.Color.rgb, 1.0) + highlight;
#ifdef LEVEL_OVERLAYS
    [branch]
    if (HasFog() && (input.Layer & SelectedOut) == 0)
        rgb = ShadeInFog(sampled.rgb, input.Color.rgb, 0.0, input.WorldPosition, FogFaceKind);

    ApplyBrushOverlay(rgb, sampled.a, false, input.PositionCS, input.WorldPosition, GridLineWidth);
    rgb = ApplyDof(rgb, input.WorldPosition);
#elif defined(LEVEL_OBJECT)
    // The horizon.
    [branch]
    if (FogBulbCount > 0 && FogBulbFormula == AddsAlongLineOfSightByBrightness)
        rgb = ShadeHorizonInFog(rgb, input.WorldPosition);
#endif
    return float4(rgb, sampled.a);
}
