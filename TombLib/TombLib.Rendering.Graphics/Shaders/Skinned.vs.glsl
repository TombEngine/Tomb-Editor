#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float GridEnabled;
    float RoomAlpha;
    float AlphaCutoff;
    layout(row_major) mat4 Bones[128];
} ViewParams;

layout(location = 0) in vec3 in_var_POSITION;
layout(location = 1) in uint in_var_COLOR;
layout(location = 2) in vec2 in_var_TEXCOORD0;
layout(location = 3) in uvec4 in_var_BLENDINDICES0;
layout(location = 4) in vec4 in_var_BLENDWEIGHT0;
layout(location = 5) in uint in_var_TEXCOORD6;
layout(location = 0) out vec3 out_var_COLOR;
layout(location = 1) centroid out vec2 out_var_TEXCOORD0;
layout(location = 2) flat out uint out_var_TEXCOORD1;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec4 _69 = vec4(in_var_POSITION, 1.0);
    gl_Position = (((((_69 * spvWorkaroundRowMajor(ViewParams.Bones[in_var_BLENDINDICES0.x])) * in_var_BLENDWEIGHT0.x) + ((_69 * spvWorkaroundRowMajor(ViewParams.Bones[in_var_BLENDINDICES0.y])) * in_var_BLENDWEIGHT0.y)) + ((_69 * spvWorkaroundRowMajor(ViewParams.Bones[in_var_BLENDINDICES0.z])) * in_var_BLENDWEIGHT0.z)) + ((_69 * spvWorkaroundRowMajor(ViewParams.Bones[in_var_BLENDINDICES0.w])) * in_var_BLENDWEIGHT0.w)) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = vec3((uvec3(in_var_COLOR) >> uvec3(0u, 10u, 20u)) & uvec3(1023u)) * (((in_var_COLOR & 1073741824u) != 0u) ? 0.01568627543747425079345703125 : 0.0039215688593685626983642578125);
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_TEXCOORD1 = in_var_TEXCOORD6;
}

