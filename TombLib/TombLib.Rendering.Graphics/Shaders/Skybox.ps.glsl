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
    vec4 _57 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 1073741823u)));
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
    vec4 _79;
    if ((in_var_TEXCOORD1 & 1073741824u) != 0u)
    {
        vec4 _78 = _57;
        _78.w = step(0.5, _57.w);
        _79 = _78;
    }
    else
    {
        _79 = _57;
    }
    if (_79.w <= _71)
    {
        discard;
    }
    vec3 _84 = in_var_COLOR - vec3(1.0);
    bvec3 _98 = isnan(_84);
    bvec3 _99 = isnan(vec3(0.0));
    vec3 _100 = max(_84, vec3(0.0));
    vec3 _101 = vec3(_98.x ? vec3(0.0).x : _100.x, _98.y ? vec3(0.0).y : _100.y, _98.z ? vec3(0.0).z : _100.z);
    bvec3 _103 = isnan(in_var_COLOR);
    bvec3 _104 = isnan(vec3(1.0));
    vec3 _105 = min(in_var_COLOR, vec3(1.0));
    vec3 _106 = vec3(_103.x ? vec3(1.0).x : _105.x, _103.y ? vec3(1.0).y : _105.y, _103.z ? vec3(1.0).z : _105.z);
    out_var_SV_Target = vec4((_79.xyz * vec3(_104.x ? in_var_COLOR.x : _106.x, _104.y ? in_var_COLOR.y : _106.y, _104.z ? in_var_COLOR.z : _106.z)) + (vec3(_99.x ? _84.x : _101.x, _99.y ? _84.y : _101.y, _99.z ? _84.z : _101.z) * 0.37000000476837158203125), _79.w);
}

