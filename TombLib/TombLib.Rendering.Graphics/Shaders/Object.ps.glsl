#version 430

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float GridEnabled;
    float RoomAlpha;
    float AlphaCutoff;
} ViewParams;

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec3 in_var_COLOR;
layout(location = 1) centroid in vec2 in_var_TEXCOORD0;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _55 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 2147483647u)));
    bool _63;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _63 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _63 = false;
    }
    float _69;
    if (_63)
    {
        _69 = 0.0500000007450580596923828125;
    }
    else
    {
        _69 = ViewParams.AlphaCutoff;
    }
    float _70 = _55.w;
    if (_70 <= _69)
    {
        discard;
    }
    vec3 _74 = in_var_COLOR - vec3(1.0);
    bvec3 _88 = isnan(_74);
    bvec3 _89 = isnan(vec3(0.0));
    vec3 _90 = max(_74, vec3(0.0));
    vec3 _91 = vec3(_88.x ? vec3(0.0).x : _90.x, _88.y ? vec3(0.0).y : _90.y, _88.z ? vec3(0.0).z : _90.z);
    bvec3 _93 = isnan(in_var_COLOR);
    bvec3 _94 = isnan(vec3(1.0));
    vec3 _95 = min(in_var_COLOR, vec3(1.0));
    vec3 _96 = vec3(_93.x ? vec3(1.0).x : _95.x, _93.y ? vec3(1.0).y : _95.y, _93.z ? vec3(1.0).z : _95.z);
    out_var_SV_Target = vec4((_55.xyz * vec3(_94.x ? in_var_COLOR.x : _96.x, _94.y ? in_var_COLOR.y : _96.y, _94.z ? in_var_COLOR.z : _96.z)) + (vec3(_89.x ? _74.x : _91.x, _89.y ? _74.y : _91.y, _89.z ? _74.z : _91.z) * 0.37000000476837158203125), _70);
}

