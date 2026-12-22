// Screen-space text + overlay pass. The CPU emits quads already positioned in
// pixel coordinates (top-left origin); the vertex shader converts them to clip
// space using the viewport size handed in via the constant buffer.
//
// The solid texel has full coverage in every channel, including alpha.
#include "Bindings.hlsli"

VK_BINDING(0, 0)
cbuffer TextParams : register(b0)
{
    float4 InvViewport;  // xy = 2 / viewport size (px), z = glyph scale
    float4 _pad0;
    float4 _pad1;
    float4 _pad2;
};

VK_BINDING(1, 0) Texture2D    Atlas     : register(t0);
VK_BINDING(2, 0) SamplerState AtlasSamp : register(s0);

struct VsIn
{
    VK_LOCATION(0) float2 PositionPx : POSITION;
    VK_LOCATION(1) float2 Uv         : TEXCOORD0;
    VK_LOCATION(2) float4 Color      : COLOR;
};

struct VsOut
{
    float4 PositionCS : SV_Position;
    float2 Uv         : TEXCOORD0;
    float4 Color      : COLOR;
};

VsOut vs_main(VsIn input)
{
    VsOut o;
    // Pixel -> normalized device coords. Y is flipped here so pixel (0,0) is
    // the top-left corner; the Vulkan backend additionally negates Y in the
    // VS (build flag -fvk-invert-y), exactly like every other V2 shader.
    float2 ndc = float2(input.PositionPx.x * InvViewport.x - 1.0,
                        1.0 - input.PositionPx.y * InvViewport.y);
    o.PositionCS = float4(ndc, 0.0, 1.0);
    o.Uv         = input.Uv;
    o.Color      = input.Color;
    return o;
}

float4 ps_main(VsOut input) : SV_Target
{
    float4 sampleValue = Atlas.Sample(AtlasSamp, input.Uv);
    float3 stripes = InvViewport.z == 1.0 ? sampleValue.rgb : sampleValue.aaa;
    float3 coverage = saturate((stripes - 0.5) * (4.0 / 3.0) + 0.5);
    float alpha = dot(coverage, float3(1.0, 1.0, 1.0) / 3.0);
    // Approximate RGB stripe blending with the shared straight-alpha pipeline.
    float peak = max(coverage.r, max(coverage.g, coverage.b));
    float3 tint = lerp(1.0, coverage / max(peak, 0.001), 0.5);
    return input.Color * float4(tint, lerp(alpha, peak, 0.35));
}
