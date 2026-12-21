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

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec3 in_var_COLOR;
layout(location = 1) centroid in vec2 in_var_TEXCOORD0;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _57 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 2147483647u)));
    bool _65;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _65 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _65 = false;
    }
    float _71;
    if (_65)
    {
        _71 = 0.0500000007450580596923828125;
    }
    else
    {
        _71 = ViewParams.AlphaCutoff;
    }
    float _72 = _57.w;
    if (_72 <= _71)
    {
        discard;
    }
    vec3 _76 = in_var_COLOR - vec3(1.0);
    bvec3 _90 = isnan(_76);
    bvec3 _91 = isnan(vec3(0.0));
    vec3 _92 = max(_76, vec3(0.0));
    vec3 _93 = vec3(_90.x ? vec3(0.0).x : _92.x, _90.y ? vec3(0.0).y : _92.y, _90.z ? vec3(0.0).z : _92.z);
    bvec3 _95 = isnan(in_var_COLOR);
    bvec3 _96 = isnan(vec3(1.0));
    vec3 _97 = min(in_var_COLOR, vec3(1.0));
    vec3 _98 = vec3(_95.x ? vec3(1.0).x : _97.x, _95.y ? vec3(1.0).y : _97.y, _95.z ? vec3(1.0).z : _97.z);
    out_var_SV_Target = vec4((_57.xyz * vec3(_96.x ? in_var_COLOR.x : _98.x, _96.y ? in_var_COLOR.y : _98.y, _96.z ? in_var_COLOR.z : _98.z)) + (vec3(_91.x ? _76.x : _93.x, _91.y ? _76.y : _93.y, _91.z ? _76.z : _93.z) * 0.37000000476837158203125), _72);
}

