#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float GridEnabled;
    float RoomAlpha;
    float AlphaCutoff;
} ViewParams;

layout(location = 0) in vec3 in_var_POSITION;
layout(location = 1) in uint in_var_COLOR;
layout(location = 2) in vec2 in_var_TEXCOORD0;
layout(location = 3) in vec4 in_var_TEXCOORD1;
layout(location = 4) in vec4 in_var_TEXCOORD2;
layout(location = 5) in vec4 in_var_TEXCOORD3;
layout(location = 6) in vec4 in_var_TEXCOORD4;
layout(location = 7) in vec4 in_var_TEXCOORD5;
layout(location = 8) in uint in_var_TEXCOORD6;
layout(location = 9) in vec4 in_var_TEXCOORD7;
layout(location = 0) out vec3 out_var_COLOR;
layout(location = 1) centroid out vec2 out_var_TEXCOORD0;
layout(location = 2) flat out uint out_var_TEXCOORD1;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec3 _75 = vec3((uvec3(in_var_COLOR) >> uvec3(0u, 10u, 20u)) & uvec3(1023u)) * (((in_var_COLOR & 1073741824u) != 0u) ? 0.01568627543747425079345703125 : 0.0039215688593685626983642578125);
    bvec4 _84 = bvec4((in_var_COLOR & 2147483648u) != 0u);
    vec4 _85 = vec4(_84.x ? in_var_TEXCOORD7.x : in_var_TEXCOORD5.x, _84.y ? in_var_TEXCOORD7.y : in_var_TEXCOORD5.y, _84.z ? in_var_TEXCOORD7.z : in_var_TEXCOORD5.z, _84.w ? in_var_TEXCOORD7.w : in_var_TEXCOORD5.w);
    float _86 = _85.w;
    vec3 _92;
    if (_86 < 0.0)
    {
        _92 = vec3(dot(_75, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
    }
    else
    {
        _92 = _75;
    }
    vec3 _100;
    if (_86 > 0.0)
    {
        _100 = _85.xyz;
    }
    else
    {
        _100 = _92 * _85.xyz;
    }
    gl_Position = (vec4(in_var_POSITION, 1.0) * mat4(in_var_TEXCOORD1, in_var_TEXCOORD2, in_var_TEXCOORD3, in_var_TEXCOORD4)) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _100;
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_TEXCOORD1 = in_var_TEXCOORD6;
}

