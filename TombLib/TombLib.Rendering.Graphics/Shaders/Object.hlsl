// Instanced object pass.
//
// Slot 0 (per-vertex, stride 24):
//   POSITION  : float3       (model-local space)
//   COLOR     : R8G8B8A8     (vertex tint)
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
#ifdef LEVEL_OVERLAYS
    #include "LevelView.hlsli"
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
    VK_LOCATION(1) float4 Color       : COLOR;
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

struct VsOut
{
    float4 PositionCS : SV_Position;
    float4 Color      : COLOR;
    // Keep MSAA edge samples inside the face and its atlas region.
    centroid float2 Uv : TEXCOORD0;
    nointerpolation uint Layer : TEXCOORD1;
#ifdef LEVEL_OVERLAYS
    float3 WorldPosition : TEXCOORD2;
#endif
};

VsOut vs_main(VsIn input)
{
    VsOut o;
    float4 position = float4(input.PositionMS, 1.0);
#ifdef SKINNED
    float4 worldPos = mul(Bones[input.BoneIndex.x], position) * input.BoneWeight.x
                    + mul(Bones[input.BoneIndex.y], position) * input.BoneWeight.y
                    + mul(Bones[input.BoneIndex.z], position) * input.BoneWeight.z
                    + mul(Bones[input.BoneIndex.w], position) * input.BoneWeight.w;
    o.Color.rgb = input.Color.rgb;
#else
    float4x4 model = float4x4(input.InstMat0, input.InstMat1, input.InstMat2, input.InstMat3);
    float4 worldPos = mul(model, position);


    // InstTint.a is a 0..1 *replace* factor - same trick the legacy Model.fx
    // uses, where selecting a mesh sets output.Color = Color (full replace
    // of the per-vertex contribution). With a=0 we keep the vertex-colour *
    // tint multiply (lighting / per-instance tint), with a=1 we throw the
    // vertex colour away so the selection red shows through even on dark
    // meshes that would otherwise multiply to near-black.
    float4 tint = input.InstTint;
#ifdef LEVEL_OBJECT
    // A moveable can mix normal-lit and vertex-lit bones in the same batch.
    if (input.Color.a >= 0.5)
        tint = input.NormalTint;
#endif
    float3 mul3 = input.Color.rgb * tint.rgb;
    o.Color.rgb   = lerp(mul3, tint.rgb, tint.a);
#endif
#ifdef LEVEL_OVERLAYS
    o.WorldPosition = worldPos.xyz;
#endif
    o.PositionCS = mul(ViewProjection, worldPos);
    // Color.a carries the per-face BlendMode (packed by ObjectRenderer) - kept
    // unmodified for the pixel shader's alpha test.
    o.Color.a     = input.Color.a;
    o.Uv          = input.Uv;
    o.Layer       = input.Layer;
    return o;
}

#ifdef LEVEL_OVERLAYS
#include "LevelOverlay.hlsli"
#endif

float4 ps_main(VsOut input) : SV_Target
{
    float4 sampled = Atlas.Sample(AtlasSamp, float3(input.Uv, (float)input.Layer));

    if (sampled.a <= AlphaCutoff)
        discard;
    float3 highlight = max(input.Color.rgb - 1.0, 0.0) * 0.37;
    float3 rgb = sampled.rgb * min(input.Color.rgb, 1.0) + highlight;
#ifdef LEVEL_OVERLAYS
    ApplyBrushOverlay(rgb, sampled.a, false, input.PositionCS, input.WorldPosition, GridLineWidth);
    rgb = ApplyDof(rgb, input.WorldPosition);
#endif
    return float4(rgb, sampled.a);
}
