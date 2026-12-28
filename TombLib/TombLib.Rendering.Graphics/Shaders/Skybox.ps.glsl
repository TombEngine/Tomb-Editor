#version 430
#if defined(GL_EXT_control_flow_attributes)
#extension GL_EXT_control_flow_attributes : require
#define SPIRV_CROSS_FLATTEN [[flatten]]
#define SPIRV_CROSS_BRANCH [[dont_flatten]]
#define SPIRV_CROSS_UNROLL [[unroll]]
#define SPIRV_CROSS_LOOP [[dont_unroll]]
#else
#define SPIRV_CROSS_FLATTEN
#define SPIRV_CROSS_BRANCH
#define SPIRV_CROSS_UNROLL
#define SPIRV_CROSS_LOOP
#endif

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

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec3 in_var_COLOR;
layout(location = 1) centroid in vec2 in_var_TEXCOORD0;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 3) in vec3 in_var_TEXCOORD2;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _76 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 1073741823u)));
    bool _84;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _84 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _84 = false;
    }
    float _90;
    if (_84)
    {
        _90 = 0.0500000007450580596923828125;
    }
    else
    {
        _90 = ViewParams.AlphaCutoff;
    }
    vec4 _98;
    if ((in_var_TEXCOORD1 & 1073741824u) != 0u)
    {
        vec4 _97 = _76;
        _97.w = step(0.5, _76.w);
        _98 = _97;
    }
    else
    {
        _98 = _76;
    }
    if (_98.w <= _90)
    {
        discard;
    }
    vec3 _103 = in_var_COLOR - vec3(1.0);
    bvec3 _247 = isnan(_103);
    bvec3 _248 = isnan(vec3(0.0));
    vec3 _249 = max(_103, vec3(0.0));
    vec3 _250 = vec3(_247.x ? vec3(0.0).x : _249.x, _247.y ? vec3(0.0).y : _249.y, _247.z ? vec3(0.0).z : _249.z);
    bvec3 _252 = isnan(in_var_COLOR);
    bvec3 _253 = isnan(vec3(1.0));
    vec3 _254 = min(in_var_COLOR, vec3(1.0));
    vec3 _255 = vec3(_252.x ? vec3(1.0).x : _254.x, _252.y ? vec3(1.0).y : _254.y, _252.z ? vec3(1.0).z : _254.z);
    vec3 _109 = (_98.xyz * vec3(_253.x ? in_var_COLOR.x : _255.x, _253.y ? in_var_COLOR.y : _255.y, _253.z ? in_var_COLOR.z : _255.z)) + (vec3(_248.x ? _103.x : _250.x, _248.y ? _103.y : _250.y, _248.z ? _103.z : _250.z) * 0.37000000476837158203125);
    bool _118;
    if (ViewParams.FogBulbCount > 0)
    {
        _118 = ViewParams.FogBulbFormula == 3;
    }
    else
    {
        _118 = false;
    }
    vec3 _239;
    SPIRV_CROSS_BRANCH
    if (_118)
    {
        vec4 _122;
        _122 = vec4(0.0);
        vec4 _123;
        for (int _125 = 0; _125 < ViewParams.FogBulbCount; _122 = _123, _125++)
        {
            int _130 = _125 * 2;
            int _133 = _130 + 1;
            float _209;
            if (ViewParams.FogBulbFormula == 1)
            {
                float _208;
                do
                {
                    vec3 _177 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    vec3 _179 = ViewParams.FogBulbs[_130].xyz - ViewParams.FogEye;
                    float _180 = length(_177);
                    float _181 = length(_179);
                    float _182 = isnan(0.001000000047497451305389404296875) ? _181 : (isnan(_181) ? 0.001000000047497451305389404296875 : max(_181, 0.001000000047497451305389404296875));
                    vec3 _188;
                    if (_180 > _182)
                    {
                        _188 = _177 * (_182 / _180);
                    }
                    else
                    {
                        _188 = _177;
                    }
                    vec3 _189 = _188 - _179;
                    vec3 _192 = _179 / vec3(-_182);
                    float _193 = dot(_189, _192);
                    if (_193 < (-ViewParams.FogBulbs[_130].w))
                    {
                        _208 = 0.0;
                        break;
                    }
                    vec3 _201 = _189 - (_192 * (isnan(0.0) ? _193 : (isnan(_193) ? 0.0 : max(_193, 0.0))));
                    _208 = ViewParams.FogBulbs[_133].w * clamp(1.0 - (dot(_201, _201) / (ViewParams.FogBulbs[_130].w * ViewParams.FogBulbs[_130].w)), 0.0, 1.0);
                    break;
                } while(false);
                _209 = _208;
            }
            else
            {
                float _169;
                do
                {
                    vec3 _146 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    float _147 = length(_146);
                    vec3 _150 = ViewParams.FogBulbs[_130].xyz - ViewParams.FogEye;
                    float _153 = dot(_150, _146 / vec3(isnan(0.001000000047497451305389404296875) ? _147 : (isnan(_147) ? 0.001000000047497451305389404296875 : max(_147, 0.001000000047497451305389404296875))));
                    float _159 = (ViewParams.FogBulbs[_130].w * ViewParams.FogBulbs[_130].w) - (dot(_150, _150) - (_153 * _153));
                    if (_159 <= 0.0)
                    {
                        _169 = 0.0;
                        break;
                    }
                    float _163 = sqrt(_159);
                    float _165 = _153 - _163;
                    float _167 = (_153 + _163) - (isnan(0.0) ? _165 : (isnan(_165) ? 0.0 : max(_165, 0.0)));
                    _169 = isnan(0.0) ? _167 : (isnan(_167) ? 0.0 : max(_167, 0.0));
                    break;
                } while(false);
                _209 = _169 * ViewParams.FogBulbs[_133].w;
            }
            _123 = _122 + (vec4(ViewParams.FogBulbs[_133].xyz, 1.0) * _209);
        }
        bool _222;
        if (ViewParams.FogBulbFormula == 1)
        {
            _222 = _122.w > 1.0;
        }
        else
        {
            _222 = false;
        }
        vec4 _230;
        if (_222)
        {
            vec3 _228 = _122.xyz / vec3(_122.w);
            _230 = vec4(_228.x, _228.y, _228.z, _122.w);
        }
        else
        {
            _230 = _122;
        }
        vec4 _231 = clamp(_230, vec4(0.0), vec4(1.0));
        _239 = (_109 * clamp(1.0 - (_231.w * 1.39999997615814208984375), 0.0, 1.0)) + _231.xyz;
    }
    else
    {
        _239 = _109;
    }
    out_var_SV_Target = vec4(_239, _98.w);
}
