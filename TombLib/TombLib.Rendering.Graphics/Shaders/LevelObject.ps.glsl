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
    vec4 _104 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 536870911u)));
    bool _112;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _112 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _112 = false;
    }
    float _118;
    if (_112)
    {
        _118 = 0.0500000007450580596923828125;
    }
    else
    {
        _118 = ViewParams.AlphaCutoff;
    }
    vec4 _126;
    if ((in_var_TEXCOORD1 & 1073741824u) != 0u)
    {
        vec4 _125 = _104;
        _125.w = step(0.5, _104.w);
        _126 = _125;
    }
    else
    {
        _126 = _104;
    }
    if (_126.w <= _118)
    {
        discard;
    }
    vec3 _131 = in_var_COLOR - vec3(1.0);
    bvec3 _543 = isnan(_131);
    bvec3 _544 = isnan(vec3(0.0));
    vec3 _545 = max(_131, vec3(0.0));
    vec3 _546 = vec3(_543.x ? vec3(0.0).x : _545.x, _543.y ? vec3(0.0).y : _545.y, _543.z ? vec3(0.0).z : _545.z);
    vec3 _133 = vec3(_544.x ? _131.x : _546.x, _544.y ? _131.y : _546.y, _544.z ? _131.z : _546.z) * 0.37000000476837158203125;
    bvec3 _548 = isnan(in_var_COLOR);
    bvec3 _549 = isnan(vec3(1.0));
    vec3 _550 = min(in_var_COLOR, vec3(1.0));
    vec3 _551 = vec3(_548.x ? vec3(1.0).x : _550.x, _548.y ? vec3(1.0).y : _550.y, _548.z ? vec3(1.0).z : _550.z);
    vec3 _135 = vec3(_549.x ? in_var_COLOR.x : _551.x, _549.y ? in_var_COLOR.y : _551.y, _549.z ? in_var_COLOR.z : _551.z);
    bool _146;
    if (ViewParams.FogBulbCount <= 0)
    {
        _146 = ViewParams.FogDistanceFormula != 0;
    }
    else
    {
        _146 = true;
    }
    bool _151;
    if (_146)
    {
        _151 = (in_var_TEXCOORD1 & 536870912u) == 0u;
    }
    else
    {
        _151 = false;
    }
    vec3 _379;
    SPIRV_CROSS_BRANCH
    if (_151)
    {
        vec4 _157;
        _157 = vec4(0.0);
        vec4 _158;
        for (int _160 = 0; _160 < ViewParams.FogBulbCount; _157 = _158, _160++)
        {
            int _165 = _160 * 2;
            int _168 = _165 + 1;
            float _245;
            if (ViewParams.FogBulbFormula == 1)
            {
                float _244;
                do
                {
                    vec3 _213 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    vec3 _215 = ViewParams.FogBulbs[_165].xyz - ViewParams.FogEye;
                    float _216 = length(_213);
                    float _217 = length(_215);
                    float _218 = isnan(0.001000000047497451305389404296875) ? _217 : (isnan(_217) ? 0.001000000047497451305389404296875 : max(_217, 0.001000000047497451305389404296875));
                    vec3 _224;
                    if (_216 > _218)
                    {
                        _224 = _213 * (_218 / _216);
                    }
                    else
                    {
                        _224 = _213;
                    }
                    vec3 _225 = _224 - _215;
                    vec3 _228 = _215 / vec3(-_218);
                    float _229 = dot(_225, _228);
                    if (_229 < (-ViewParams.FogBulbs[_165].w))
                    {
                        _244 = 0.0;
                        break;
                    }
                    vec3 _237 = _225 - (_228 * (isnan(0.0) ? _229 : (isnan(_229) ? 0.0 : max(_229, 0.0))));
                    _244 = ViewParams.FogBulbs[_168].w * clamp(1.0 - (dot(_237, _237) / (ViewParams.FogBulbs[_165].w * ViewParams.FogBulbs[_165].w)), 0.0, 1.0);
                    break;
                } while(false);
                _245 = _244;
            }
            else
            {
                float _205;
                do
                {
                    vec3 _181 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    float _182 = length(_181);
                    float _183 = isnan(0.001000000047497451305389404296875) ? _182 : (isnan(_182) ? 0.001000000047497451305389404296875 : max(_182, 0.001000000047497451305389404296875));
                    vec3 _185 = ViewParams.FogBulbs[_165].xyz - ViewParams.FogEye;
                    float _188 = dot(_185, _181 / vec3(_183));
                    float _194 = (ViewParams.FogBulbs[_165].w * ViewParams.FogBulbs[_165].w) - (dot(_185, _185) - (_188 * _188));
                    if (_194 <= 0.0)
                    {
                        _205 = 0.0;
                        break;
                    }
                    float _198 = sqrt(_194);
                    float _199 = _188 + _198;
                    float _201 = _188 - _198;
                    float _203 = (isnan(_183) ? _199 : (isnan(_199) ? _183 : min(_199, _183))) - (isnan(0.0) ? _201 : (isnan(_201) ? 0.0 : max(_201, 0.0)));
                    _205 = isnan(0.0) ? _203 : (isnan(_203) ? 0.0 : max(_203, 0.0));
                    break;
                } while(false);
                _245 = _205 * ViewParams.FogBulbs[_168].w;
            }
            _158 = _157 + (vec4(ViewParams.FogBulbs[_168].xyz, 1.0) * _245);
        }
        bool _253 = ViewParams.FogBulbFormula == 1;
        bool _258;
        if (_253)
        {
            _258 = _157.w > 1.0;
        }
        else
        {
            _258 = false;
        }
        vec4 _266;
        if (_258)
        {
            vec3 _264 = _157.xyz / vec3(_157.w);
            _266 = vec4(_264.x, _264.y, _264.z, _157.w);
        }
        else
        {
            _266 = _157;
        }
        vec4 _267 = clamp(_266, vec4(0.0), vec4(1.0));
        float _272;
        if (_253)
        {
            _272 = 0.0;
        }
        else
        {
            _272 = _267.w;
        }
        float _309;
        float _310;
        if (ViewParams.FogDistanceFormula != 0)
        {
            float _292;
            if (ViewParams.FogDistanceFormula <= 2)
            {
                _292 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
            }
            else
            {
                _292 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
            }
            float _298 = ViewParams.FogEnd - ViewParams.FogStart;
            float _301 = clamp((_292 - ViewParams.FogStart) / (isnan(1.0) ? _298 : (isnan(_298) ? 1.0 : max(_298, 1.0))), 0.0, 1.0);
            bool _302 = ViewParams.FogDistanceFormula == 1;
            float _307;
            if (_302)
            {
                _307 = _272 + (_301 * 2.0);
            }
            else
            {
                _307 = _272;
            }
            _309 = _302 ? 0.0 : _301;
            _310 = _307;
        }
        else
        {
            _309 = 0.0;
            _310 = _272;
        }
        float _316;
        if (ViewParams.FogFaceKind >= 2)
        {
            float _314 = _310 - 1.0;
            _316 = isnan(0.0) ? _314 : (isnan(_314) ? 0.0 : max(_314, 0.0));
        }
        else
        {
            _316 = _310;
        }
        vec3 _318 = _135 - vec3(_316);
        bvec3 _593 = isnan(_318);
        bvec3 _594 = isnan(vec3(0.0));
        vec3 _595 = max(_318, vec3(0.0));
        vec3 _596 = vec3(_593.x ? vec3(0.0).x : _595.x, _593.y ? vec3(0.0).y : _595.y, _593.z ? vec3(0.0).z : _595.z);
        vec3 _321 = (_126.xyz * vec3(_594.x ? _318.x : _596.x, _594.y ? _318.y : _596.y, _594.z ? _318.z : _596.z)) + _133;
        bool _326;
        if (ViewParams.FogFaceKind != 1)
        {
            _326 = ViewParams.FogFaceKind == 3;
        }
        else
        {
            _326 = true;
        }
        vec3 _347;
        if (!_253)
        {
            bool _334;
            if (ViewParams.FogFaceKind != 0)
            {
                _334 = ViewParams.FogFaceKind == 1;
            }
            else
            {
                _334 = true;
            }
            bool _339;
            if (_326)
            {
                _339 = ViewParams.FogBulbFormula == 3;
            }
            else
            {
                _339 = false;
            }
            float _343;
            if (_339)
            {
                _343 = dot(_321, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _343 = float(_334);
            }
            _347 = _321 + (_267.xyz * _343);
        }
        else
        {
            _347 = _321;
        }
        bool _348 = ViewParams.FogFaceKind == 0;
        bool _353;
        if (_326)
        {
            _353 = ViewParams.FogDistanceFormula == 4;
        }
        else
        {
            _353 = false;
        }
        float _357;
        if (_353)
        {
            _357 = dot(_347, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
        }
        else
        {
            _357 = float(_348);
        }
        vec3 _362 = mix(_347, ViewParams.FogColor * _357, vec3(_309));
        bool _366;
        if (_253)
        {
            _366 = !_326;
        }
        else
        {
            _366 = false;
        }
        vec3 _378;
        if (_366)
        {
            vec3 _376;
            if (_348)
            {
                _376 = _267.xyz;
            }
            else
            {
                _376 = vec3(0.0);
            }
            _378 = (_362 * (1.0 - _267.w)) + _376;
        }
        else
        {
            _378 = _362;
        }
        _379 = _378;
    }
    else
    {
        _379 = (_126.xyz * _135) + _133;
    }
    vec3 _475;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _475 = _379;
            break;
        }
        vec2 _393 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _394 = ViewParams.BrushShape == 1;
        float _404;
        if (_394)
        {
            _404 = length(_393);
        }
        else
        {
            float _399 = abs(_393.x);
            float _401 = abs(_393.y);
            _404 = isnan(_401) ? _399 : (isnan(_399) ? _401 : max(_399, _401));
        }
        float _409 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _410 = 2048.0 * _409;
        float _411 = fwidth(_404);
        vec3 _436 = mix(mix(_379, clamp(((_379 + ViewParams.BrushColor.xyz) - ((_379 * 2.0) * ViewParams.BrushColor.xyz)) + abs(_379 - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(step(_404, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w)), vec3(1.0), vec3(clamp(1.0 - ((abs(_404 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _411 : (isnan(_411) ? 0.001000000047497451305389404296875 : max(_411, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _410 : (isnan(_410) ? 0.001000000047497451305389404296875 : max(_410, 0.001000000047497451305389404296875)))), 0.0, 1.0)));
        vec3 _474;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _442 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _443 = sin(_442);
            float _444 = cos(_442);
            float _446 = dot(_393, vec2(_443, _444));
            float _450 = abs(dot(_393, vec2(-_444, _443)));
            float _451 = fwidth(_450);
            float _461;
            if (_394)
            {
                _461 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _457 = abs(_443);
                float _458 = abs(_444);
                _461 = ViewParams.BrushCenter.w / (isnan(_458) ? _457 : (isnan(_457) ? _458 : max(_457, _458)));
            }
            float _466 = _409 * 1433.5999755859375;
            _474 = mix(_436, vec3(1.0), vec3(clamp(1.0 - ((_450 / (isnan(0.001000000047497451305389404296875) ? _451 : (isnan(_451) ? 0.001000000047497451305389404296875 : max(_451, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _466 : (isnan(_466) ? 0.001000000047497451305389404296875 : max(_466, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _446) * step(_446, isnan(1024.0) ? _461 : (isnan(_461) ? 1024.0 : max(_461, 1024.0))))));
        }
        else
        {
            _474 = _436;
        }
        _475 = _474;
        break;
    } while(false);
    vec3 _535;
    do
    {
        int _481 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_481 == 0)
        {
            _535 = _475;
            break;
        }
        float _488 = length(ViewParams.DofDirectionDistance.xyz);
        if (_488 <= 9.9999997473787516355514526367188e-05)
        {
            _535 = _475;
            break;
        }
        vec3 _493 = ViewParams.DofDirectionDistance.xyz / vec3(_488);
        float _502 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_493 * ViewParams.DofDirectionDistance.w)), _493);
        float _520;
        if (_481 == 2)
        {
            if (_502 >= 0.0)
            {
                _535 = _475;
                break;
            }
            _520 = -_502;
        }
        else
        {
            float _515;
            if (_481 == 3)
            {
                if (_502 <= 0.0)
                {
                    _535 = _475;
                    break;
                }
                _515 = _502;
            }
            else
            {
                _515 = abs(_502);
            }
            _520 = _515;
        }
        float _525 = clamp(_520 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_525 <= 0.0)
        {
            _535 = _475;
            break;
        }
        _535 = _475 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_525));
        break;
    } while(false);
    out_var_SV_Target = vec4(_535, _126.w);
}
