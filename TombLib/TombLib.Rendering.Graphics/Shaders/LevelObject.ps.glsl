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
    bvec3 _544 = isnan(_131);
    bvec3 _545 = isnan(vec3(0.0));
    vec3 _546 = max(_131, vec3(0.0));
    vec3 _547 = vec3(_544.x ? vec3(0.0).x : _546.x, _544.y ? vec3(0.0).y : _546.y, _544.z ? vec3(0.0).z : _546.z);
    vec3 _133 = vec3(_545.x ? _131.x : _547.x, _545.y ? _131.y : _547.y, _545.z ? _131.z : _547.z) * 0.37000000476837158203125;
    bvec3 _549 = isnan(in_var_COLOR);
    bvec3 _550 = isnan(vec3(1.0));
    vec3 _551 = min(in_var_COLOR, vec3(1.0));
    vec3 _552 = vec3(_549.x ? vec3(1.0).x : _551.x, _549.y ? vec3(1.0).y : _551.y, _549.z ? vec3(1.0).z : _551.z);
    vec3 _135 = vec3(_550.x ? in_var_COLOR.x : _552.x, _550.y ? in_var_COLOR.y : _552.y, _550.z ? in_var_COLOR.z : _552.z);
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
    vec3 _380;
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
        float _310;
        float _311;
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
            float _308;
            if (_302)
            {
                float _305 = _301 * 2.0;
                _308 = _272 + (isnan(0.0) ? _305 : (isnan(_305) ? 0.0 : max(_305, 0.0)));
            }
            else
            {
                _308 = _272;
            }
            _310 = _302 ? 0.0 : _301;
            _311 = _308;
        }
        else
        {
            _310 = 0.0;
            _311 = _272;
        }
        float _317;
        if (ViewParams.FogFaceKind >= 2)
        {
            float _315 = _311 - 1.0;
            _317 = isnan(0.0) ? _315 : (isnan(_315) ? 0.0 : max(_315, 0.0));
        }
        else
        {
            _317 = _311;
        }
        vec3 _319 = _135 - vec3(_317);
        bvec3 _599 = isnan(_319);
        bvec3 _600 = isnan(vec3(0.0));
        vec3 _601 = max(_319, vec3(0.0));
        vec3 _602 = vec3(_599.x ? vec3(0.0).x : _601.x, _599.y ? vec3(0.0).y : _601.y, _599.z ? vec3(0.0).z : _601.z);
        vec3 _322 = (_126.xyz * vec3(_600.x ? _319.x : _602.x, _600.y ? _319.y : _602.y, _600.z ? _319.z : _602.z)) + _133;
        bool _327;
        if (ViewParams.FogFaceKind != 1)
        {
            _327 = ViewParams.FogFaceKind == 3;
        }
        else
        {
            _327 = true;
        }
        vec3 _348;
        if (!_253)
        {
            bool _335;
            if (ViewParams.FogFaceKind != 0)
            {
                _335 = ViewParams.FogFaceKind == 1;
            }
            else
            {
                _335 = true;
            }
            bool _340;
            if (_327)
            {
                _340 = ViewParams.FogBulbFormula == 3;
            }
            else
            {
                _340 = false;
            }
            float _344;
            if (_340)
            {
                _344 = dot(_322, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _344 = float(_335);
            }
            _348 = _322 + (_267.xyz * _344);
        }
        else
        {
            _348 = _322;
        }
        bool _349 = ViewParams.FogFaceKind == 0;
        bool _354;
        if (_327)
        {
            _354 = ViewParams.FogDistanceFormula == 4;
        }
        else
        {
            _354 = false;
        }
        float _358;
        if (_354)
        {
            _358 = dot(_348, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
        }
        else
        {
            _358 = float(_349);
        }
        vec3 _363 = mix(_348, ViewParams.FogColor * _358, vec3(_310));
        bool _367;
        if (_253)
        {
            _367 = !_327;
        }
        else
        {
            _367 = false;
        }
        vec3 _379;
        if (_367)
        {
            vec3 _377;
            if (_349)
            {
                _377 = _267.xyz;
            }
            else
            {
                _377 = vec3(0.0);
            }
            _379 = (_363 * (1.0 - _267.w)) + _377;
        }
        else
        {
            _379 = _363;
        }
        _380 = _379;
    }
    else
    {
        _380 = (_126.xyz * _135) + _133;
    }
    vec3 _476;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _476 = _380;
            break;
        }
        vec2 _394 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _395 = ViewParams.BrushShape == 1;
        float _405;
        if (_395)
        {
            _405 = length(_394);
        }
        else
        {
            float _400 = abs(_394.x);
            float _402 = abs(_394.y);
            _405 = isnan(_402) ? _400 : (isnan(_400) ? _402 : max(_400, _402));
        }
        float _410 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _411 = 2048.0 * _410;
        float _412 = fwidth(_405);
        vec3 _437 = mix(mix(_380, clamp(((_380 + ViewParams.BrushColor.xyz) - ((_380 * 2.0) * ViewParams.BrushColor.xyz)) + abs(_380 - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(step(_405, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w)), vec3(1.0), vec3(clamp(1.0 - ((abs(_405 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _412 : (isnan(_412) ? 0.001000000047497451305389404296875 : max(_412, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _411 : (isnan(_411) ? 0.001000000047497451305389404296875 : max(_411, 0.001000000047497451305389404296875)))), 0.0, 1.0)));
        vec3 _475;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _443 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _444 = sin(_443);
            float _445 = cos(_443);
            float _447 = dot(_394, vec2(_444, _445));
            float _451 = abs(dot(_394, vec2(-_445, _444)));
            float _452 = fwidth(_451);
            float _462;
            if (_395)
            {
                _462 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _458 = abs(_444);
                float _459 = abs(_445);
                _462 = ViewParams.BrushCenter.w / (isnan(_459) ? _458 : (isnan(_458) ? _459 : max(_458, _459)));
            }
            float _467 = _410 * 1433.5999755859375;
            _475 = mix(_437, vec3(1.0), vec3(clamp(1.0 - ((_451 / (isnan(0.001000000047497451305389404296875) ? _452 : (isnan(_452) ? 0.001000000047497451305389404296875 : max(_452, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _467 : (isnan(_467) ? 0.001000000047497451305389404296875 : max(_467, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _447) * step(_447, isnan(1024.0) ? _462 : (isnan(_462) ? 1024.0 : max(_462, 1024.0))))));
        }
        else
        {
            _475 = _437;
        }
        _476 = _475;
        break;
    } while(false);
    vec3 _536;
    do
    {
        int _482 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_482 == 0)
        {
            _536 = _476;
            break;
        }
        float _489 = length(ViewParams.DofDirectionDistance.xyz);
        if (_489 <= 9.9999997473787516355514526367188e-05)
        {
            _536 = _476;
            break;
        }
        vec3 _494 = ViewParams.DofDirectionDistance.xyz / vec3(_489);
        float _503 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_494 * ViewParams.DofDirectionDistance.w)), _494);
        float _521;
        if (_482 == 2)
        {
            if (_503 >= 0.0)
            {
                _536 = _476;
                break;
            }
            _521 = -_503;
        }
        else
        {
            float _516;
            if (_482 == 3)
            {
                if (_503 <= 0.0)
                {
                    _536 = _476;
                    break;
                }
                _516 = _503;
            }
            else
            {
                _516 = abs(_503);
            }
            _521 = _516;
        }
        float _526 = clamp(_521 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_526 <= 0.0)
        {
            _536 = _476;
            break;
        }
        _536 = _476 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_526));
        break;
    } while(false);
    out_var_SV_Target = vec4(_536, _126.w);
}
