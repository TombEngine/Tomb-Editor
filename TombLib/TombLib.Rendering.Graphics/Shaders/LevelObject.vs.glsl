#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float GridEnabled;
    float RoomAlpha;
    float AlphaCutoff;
    vec4 DofCenterRange;
    vec4 DofDirectionDistance;
    vec4 DofColorStrength;
    vec4 BrushCenter;
    vec4 BrushColor;
    float ShowExtraBlendingModes;
    int BrushShape;
    float BrushRotation;
    int RoomLightMode;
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
layout(location = 3) out vec3 out_var_TEXCOORD2;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec3 _76 = vec3((uvec3(in_var_COLOR) >> uvec3(0u, 10u, 20u)) & uvec3(1023u)) * (((in_var_COLOR & 1073741824u) != 0u) ? 0.01568627543747425079345703125 : 0.0039215688593685626983642578125);
    vec4 _82 = vec4(in_var_POSITION, 1.0) * mat4(in_var_TEXCOORD1, in_var_TEXCOORD2, in_var_TEXCOORD3, in_var_TEXCOORD4);
    bvec4 _85 = bvec4((in_var_COLOR & 2147483648u) != 0u);
    vec4 _86 = vec4(_85.x ? in_var_TEXCOORD7.x : in_var_TEXCOORD5.x, _85.y ? in_var_TEXCOORD7.y : in_var_TEXCOORD5.y, _85.z ? in_var_TEXCOORD7.z : in_var_TEXCOORD5.z, _85.w ? in_var_TEXCOORD7.w : in_var_TEXCOORD5.w);
    float _87 = _86.w;
    vec3 _93;
    if (_87 < 0.0)
    {
        _93 = vec3(dot(_76, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
    }
    else
    {
        _93 = _76;
    }
    vec3 _101;
    if (_87 > 0.0)
    {
        _101 = _86.xyz;
    }
    else
    {
        _101 = _93 * _86.xyz;
    }
    gl_Position = _82 * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _101;
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_TEXCOORD1 = in_var_TEXCOORD6;
    out_var_TEXCOORD2 = _82.xyz;
}

