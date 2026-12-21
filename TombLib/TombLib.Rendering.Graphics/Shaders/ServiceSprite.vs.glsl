#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    vec4 CamRightWS;
    vec4 CamUpWS;
    vec4 _pad;
} ViewParams;

layout(location = 0) in vec3 in_var_POSITION;
layout(location = 1) in vec2 in_var_TEXCOORD0;
layout(location = 2) in vec2 in_var_TEXCOORD1;
layout(location = 3) in vec4 in_var_COLOR;
layout(location = 0) out vec2 out_var_TEXCOORD0;
layout(location = 1) out vec4 out_var_COLOR;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    gl_Position = vec4((in_var_POSITION + (ViewParams.CamRightWS.xyz * in_var_TEXCOORD0.x)) + (ViewParams.CamUpWS.xyz * in_var_TEXCOORD0.y), 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_TEXCOORD0 = in_var_TEXCOORD1;
    out_var_COLOR = in_var_COLOR;
}

