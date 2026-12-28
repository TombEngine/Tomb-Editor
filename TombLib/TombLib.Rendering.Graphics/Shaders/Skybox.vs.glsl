#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float Padding;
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
    vec4 RoomConstants[64];
    vec3 FogEye;
    int FogBulbCount;
    vec3 FogColor;
    int FogDistanceFormula;
    float FogStart;
    float FogEnd;
    int FogBulbFormula;
    int FogFaceKind;
    vec4 FogBulbs[64];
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
    vec3 _79 = vec3((uvec3(in_var_COLOR) >> uvec3(0u, 10u, 20u)) & uvec3(1023u)) * (((in_var_COLOR & 1073741824u) != 0u) ? 0.01568627543747425079345703125 : 0.0039215688593685626983642578125);
    vec4 _85 = vec4(in_var_POSITION, 1.0) * mat4(in_var_TEXCOORD1, in_var_TEXCOORD2, in_var_TEXCOORD3, in_var_TEXCOORD4);
    bvec4 _88 = bvec4((in_var_COLOR & 2147483648u) != 0u);
    vec4 _89 = vec4(_88.x ? in_var_TEXCOORD7.x : in_var_TEXCOORD5.x, _88.y ? in_var_TEXCOORD7.y : in_var_TEXCOORD5.y, _88.z ? in_var_TEXCOORD7.z : in_var_TEXCOORD5.z, _88.w ? in_var_TEXCOORD7.w : in_var_TEXCOORD5.w);
    float _90 = _89.w;
    vec3 _96;
    if (_90 < 0.0)
    {
        _96 = vec3(dot(_79, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
    }
    else
    {
        _96 = _79;
    }
    vec3 _104;
    if (_90 > 0.0)
    {
        _104 = _89.xyz;
    }
    else
    {
        _104 = _96 * _89.xyz;
    }
    uint _114;
    if (in_var_TEXCOORD7.x == 0.0)
    {
        _114 = in_var_TEXCOORD6 & 3221225471u;
    }
    else
    {
        _114 = in_var_TEXCOORD6;
    }
    gl_Position = _85 * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _104;
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_TEXCOORD1 = _114;
    out_var_TEXCOORD2 = _85.xyz;
}
