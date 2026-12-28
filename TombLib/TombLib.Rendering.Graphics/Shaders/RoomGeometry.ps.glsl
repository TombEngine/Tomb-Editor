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

vec4 _134;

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
    vec4 LightingAndOutline;
    ivec4 SelectionArea;
    ivec4 HighlightArea;
    uvec4 Arrows[60];
    uint SelectionMasked;
    uint RoomPadding0;
    uint RoomPadding1;
    uint RoomPadding2;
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

layout(location = 0) in vec4 in_var_COLOR;
layout(location = 1) in vec2 in_var_TEXCOORD0;
layout(location = 2) in vec2 in_var_TEXCOORD1;
layout(location = 3) in vec3 in_var_TEXCOORD2;
layout(location = 4) flat in uint in_var_TEXCOORD3;
layout(location = 5) flat in uvec3 in_var_TEXCOORD4;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    uint _146 = in_var_TEXCOORD4.z & 3u;
    vec2 _153 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _154 = abs(in_var_TEXCOORD1);
    vec2 _156 = abs(_154 - _153);
    float _158 = _156.y;
    float _159 = _156.x - _158;
    float _160 = 2.0 - _159;
    float _163 = (_160 * _160) - (8.0 * _158);
    float _167 = 0.5 * (_160 - sqrt(isnan(0.0) ? _163 : (isnan(_163) ? 0.0 : max(_163, 0.0))));
    float _183 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _188 = (_154 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _183 : (isnan(_183) ? 1.0 : max(_183, 1.0))) * 0.0039215688593685626983642578125);
    bool _189 = _146 == 2u;
    vec2 _194;
    if (_189)
    {
        _194 = clamp(_188, vec2(0.0), vec2(1.0));
    }
    else
    {
        _194 = abs(_153 - clamp(vec2(_167 + _159, _167), vec2(0.0), vec2(1.0)));
    }
    vec2 _215;
    if (_146 != 0u)
    {
        _215 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _194) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _215 = in_var_TEXCOORD0;
    }
    bool _226;
    if (_189)
    {
        bool _225;
        if (!any(lessThan(_188, vec2(0.0))))
        {
            _225 = any(greaterThan(_188, vec2(1.0)));
        }
        else
        {
            _225 = true;
        }
        _226 = _225;
    }
    else
    {
        _226 = false;
    }
    float _227 = _226 ? 0.0 : 1.0;
    vec4 _242;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _242 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_215, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _242 = vec4(1.0);
    }
    vec3 _244 = _242.xyz * _227;
    bool _247 = (in_var_TEXCOORD3 & 256u) != 0u;
    vec4 _628;
    if (_247)
    {
        vec4 _598;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _598 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_215, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_227, _227, _227, 1.0);
        }
        else
        {
            _598 = vec4(_244.x, _244.y, _244.z, _242.w);
        }
        vec4 _627;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _627 = vec4(0.0);
        }
        else
        {
            float _607 = step(0.5, in_var_COLOR.w);
            vec3 _612 = clamp(in_var_COLOR.xyz + _598.xyz, vec3(0.0), vec3(1.0));
            vec3 _614 = clamp(in_var_COLOR.xyz - _598.xyz, vec3(0.0), vec3(1.0));
            bvec3 _616 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _627 = vec4(mix(_598.xyz * in_var_COLOR.xyz, vec3(_616.x ? _614.x : _612.x, _616.y ? _614.y : _612.y, _616.z ? _614.z : _612.z), vec3(_607)), mix(_598.w, 1.0, _607));
        }
        _628 = _627;
    }
    else
    {
        float _253 = in_var_COLOR.w * 255.0;
        uint _256 = uint(_253 + 0.5) & 15u;
        vec3 _257 = _244.xyz;
        bvec3 _898 = isnan(in_var_COLOR.xyz);
        bvec3 _899 = isnan(vec3(1.0));
        vec3 _900 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _901 = vec3(_898.x ? vec3(1.0).x : _900.x, _898.y ? vec3(1.0).y : _900.y, _898.z ? vec3(1.0).z : _900.z);
        vec3 _259 = vec3(_899.x ? in_var_COLOR.xyz.x : _901.x, _899.y ? in_var_COLOR.xyz.y : _901.y, _899.z ? in_var_COLOR.xyz.z : _901.z);
        vec3 _261 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _903 = isnan(_261);
        bvec3 _904 = isnan(vec3(0.0));
        vec3 _905 = max(_261, vec3(0.0));
        vec3 _906 = vec3(_903.x ? vec3(0.0).x : _905.x, _903.y ? vec3(0.0).y : _905.y, _903.z ? vec3(0.0).z : _905.z);
        vec3 _263 = vec3(_904.x ? _261.x : _906.x, _904.y ? _261.y : _906.y, _904.z ? _261.z : _906.z) * 0.37000000476837158203125;
        bool _274;
        if (ViewParams.FogBulbCount <= 0)
        {
            _274 = ViewParams.FogDistanceFormula != 0;
        }
        else
        {
            _274 = true;
        }
        vec3 _513;
        SPIRV_CROSS_BRANCH
        if (_274)
        {
            bool _281;
            if (_256 >= 2u)
            {
                _281 = _256 == 11u;
            }
            else
            {
                _281 = true;
            }
            int _289;
            if ((in_var_TEXCOORD3 & 1024u) != 0u)
            {
                _289 = (_253 > 15.5) ? 3 : 2;
            }
            else
            {
                _289 = _281 ? 0 : 1;
            }
            vec4 _291;
            _291 = vec4(0.0);
            vec4 _292;
            for (int _294 = 0; _294 < ViewParams.FogBulbCount; _291 = _292, _294++)
            {
                int _299 = _294 * 2;
                int _302 = _299 + 1;
                float _379;
                if (ViewParams.FogBulbFormula == 1)
                {
                    float _378;
                    do
                    {
                        vec3 _347 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        vec3 _349 = ViewParams.FogBulbs[_299].xyz - ViewParams.FogEye;
                        float _350 = length(_347);
                        float _351 = length(_349);
                        float _352 = isnan(0.001000000047497451305389404296875) ? _351 : (isnan(_351) ? 0.001000000047497451305389404296875 : max(_351, 0.001000000047497451305389404296875));
                        vec3 _358;
                        if (_350 > _352)
                        {
                            _358 = _347 * (_352 / _350);
                        }
                        else
                        {
                            _358 = _347;
                        }
                        vec3 _359 = _358 - _349;
                        vec3 _362 = _349 / vec3(-_352);
                        float _363 = dot(_359, _362);
                        if (_363 < (-ViewParams.FogBulbs[_299].w))
                        {
                            _378 = 0.0;
                            break;
                        }
                        vec3 _371 = _359 - (_362 * (isnan(0.0) ? _363 : (isnan(_363) ? 0.0 : max(_363, 0.0))));
                        _378 = ViewParams.FogBulbs[_302].w * clamp(1.0 - (dot(_371, _371) / (ViewParams.FogBulbs[_299].w * ViewParams.FogBulbs[_299].w)), 0.0, 1.0);
                        break;
                    } while(false);
                    _379 = _378;
                }
                else
                {
                    float _339;
                    do
                    {
                        vec3 _315 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        float _316 = length(_315);
                        float _317 = isnan(0.001000000047497451305389404296875) ? _316 : (isnan(_316) ? 0.001000000047497451305389404296875 : max(_316, 0.001000000047497451305389404296875));
                        vec3 _319 = ViewParams.FogBulbs[_299].xyz - ViewParams.FogEye;
                        float _322 = dot(_319, _315 / vec3(_317));
                        float _328 = (ViewParams.FogBulbs[_299].w * ViewParams.FogBulbs[_299].w) - (dot(_319, _319) - (_322 * _322));
                        if (_328 <= 0.0)
                        {
                            _339 = 0.0;
                            break;
                        }
                        float _332 = sqrt(_328);
                        float _333 = _322 + _332;
                        float _335 = _322 - _332;
                        float _337 = (isnan(_317) ? _333 : (isnan(_333) ? _317 : min(_333, _317))) - (isnan(0.0) ? _335 : (isnan(_335) ? 0.0 : max(_335, 0.0)));
                        _339 = isnan(0.0) ? _337 : (isnan(_337) ? 0.0 : max(_337, 0.0));
                        break;
                    } while(false);
                    _379 = _339 * ViewParams.FogBulbs[_302].w;
                }
                _292 = _291 + (vec4(ViewParams.FogBulbs[_302].xyz, 1.0) * _379);
            }
            bool _387 = ViewParams.FogBulbFormula == 1;
            bool _392;
            if (_387)
            {
                _392 = _291.w > 1.0;
            }
            else
            {
                _392 = false;
            }
            vec4 _400;
            if (_392)
            {
                vec3 _398 = _291.xyz / vec3(_291.w);
                _400 = vec4(_398.x, _398.y, _398.z, _291.w);
            }
            else
            {
                _400 = _291;
            }
            vec4 _401 = clamp(_400, vec4(0.0), vec4(1.0));
            float _406;
            if (_387)
            {
                _406 = 0.0;
            }
            else
            {
                _406 = _401.w;
            }
            float _443;
            float _444;
            if (ViewParams.FogDistanceFormula != 0)
            {
                float _426;
                if (ViewParams.FogDistanceFormula <= 2)
                {
                    _426 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
                }
                else
                {
                    _426 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
                }
                float _432 = ViewParams.FogEnd - ViewParams.FogStart;
                float _435 = clamp((_426 - ViewParams.FogStart) / (isnan(1.0) ? _432 : (isnan(_432) ? 1.0 : max(_432, 1.0))), 0.0, 1.0);
                bool _436 = ViewParams.FogDistanceFormula == 1;
                float _441;
                if (_436)
                {
                    _441 = _406 + (_435 * 2.0);
                }
                else
                {
                    _441 = _406;
                }
                _443 = _436 ? 0.0 : _435;
                _444 = _441;
            }
            else
            {
                _443 = 0.0;
                _444 = _406;
            }
            float _450;
            if (_289 >= 2)
            {
                float _448 = _444 - 1.0;
                _450 = isnan(0.0) ? _448 : (isnan(_448) ? 0.0 : max(_448, 0.0));
            }
            else
            {
                _450 = _444;
            }
            vec3 _452 = _259 - vec3(_450);
            bvec3 _948 = isnan(_452);
            bvec3 _949 = isnan(vec3(0.0));
            vec3 _950 = max(_452, vec3(0.0));
            vec3 _951 = vec3(_948.x ? vec3(0.0).x : _950.x, _948.y ? vec3(0.0).y : _950.y, _948.z ? vec3(0.0).z : _950.z);
            vec3 _455 = (_257 * vec3(_949.x ? _452.x : _951.x, _949.y ? _452.y : _951.y, _949.z ? _452.z : _951.z)) + _263;
            bool _460;
            if (_289 != 1)
            {
                _460 = _289 == 3;
            }
            else
            {
                _460 = true;
            }
            vec3 _481;
            if (!_387)
            {
                bool _468;
                if (_289 != 0)
                {
                    _468 = _289 == 1;
                }
                else
                {
                    _468 = true;
                }
                bool _473;
                if (_460)
                {
                    _473 = ViewParams.FogBulbFormula == 3;
                }
                else
                {
                    _473 = false;
                }
                float _477;
                if (_473)
                {
                    _477 = dot(_455, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
                }
                else
                {
                    _477 = float(_468);
                }
                _481 = _455 + (_401.xyz * _477);
            }
            else
            {
                _481 = _455;
            }
            bool _482 = _289 == 0;
            bool _487;
            if (_460)
            {
                _487 = ViewParams.FogDistanceFormula == 4;
            }
            else
            {
                _487 = false;
            }
            float _491;
            if (_487)
            {
                _491 = dot(_481, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _491 = float(_482);
            }
            vec3 _496 = mix(_481, ViewParams.FogColor * _491, vec3(_443));
            bool _500;
            if (_387)
            {
                _500 = !_460;
            }
            else
            {
                _500 = false;
            }
            vec3 _512;
            if (_500)
            {
                vec3 _510;
                if (_482)
                {
                    _510 = _401.xyz;
                }
                else
                {
                    _510 = vec3(0.0);
                }
                _512 = (_496 * (1.0 - _401.w)) + _510;
            }
            else
            {
                _512 = _496;
            }
            _513 = _512;
        }
        else
        {
            _513 = (_257 * _259) + _263;
        }
        vec4 _518 = vec4(_513 * _242.w, _242.w);
        vec4 _583;
        if (_256 >= 2u)
        {
            vec4 _522 = _518;
            _522.w = 0.0;
            bool _529;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _529 = _256 != 2u;
            }
            else
            {
                _529 = false;
            }
            vec4 _582;
            if (_529)
            {
                vec2 _534 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _535 = fwidth(_534);
                bvec2 _953 = isnan(_535);
                bvec2 _954 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _955 = max(_535, vec2(9.9999997473787516355514526367188e-06));
                vec2 _956 = vec2(_953.x ? vec2(9.9999997473787516355514526367188e-06).x : _955.x, _953.y ? vec2(9.9999997473787516355514526367188e-06).y : _955.y);
                vec2 _536 = vec2(_954.x ? _535.x : _956.x, _954.y ? _535.y : _956.y);
                vec2 _540 = (smoothstep(-_536, _536, _534) * 2.0) - vec2(1.0);
                float _544 = (0.5 * _540.x) * _540.y;
                float _545 = _544 + 0.5;
                vec4 _546 = _522;
                _546.w = _242.w;
                vec4 _581;
                switch (_256)
                {
                    case 5u:
                    {
                        vec3 _577 = _546.xyz * (1.0 - (_545 * 0.5));
                        vec4 _578 = vec4(_577.x, _577.y, _577.z, _546.w);
                        _578.w = _545 * 0.800000011920928955078125;
                        _581 = _578;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _569 = abs(vec3(_545) - _546.xyz);
                        vec4 _570 = vec4(_569.x, _569.y, _569.z, _546.w);
                        _570.w = (0.5 - _544) * 0.5;
                        _581 = _570;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _562 = _546.xyz * (1.0 - (_545 * 0.300000011920928955078125));
                        vec4 _563 = vec4(_562.x, _562.y, _562.z, _546.w);
                        _563.w = _545 * 0.800000011920928955078125;
                        _581 = _563;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _555 = _546.xyz * (1.0 - (_545 * 0.20000000298023223876953125));
                        vec4 _556 = vec4(_555.x, _555.y, _555.z, _546.w);
                        _556.w = _545 * 0.5;
                        _581 = _556;
                        break;
                    }
                    default:
                    {
                        _581 = _546;
                        break;
                    }
                }
                _582 = _581;
            }
            else
            {
                _582 = _522;
            }
            _583 = _582;
        }
        else
        {
            _583 = _518;
        }
        _628 = _583;
    }
    bool _630 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _643;
    vec3 _644;
    if (_630)
    {
        vec3 _641 = clamp(_628.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _628.w), vec3(0.0), vec3(1.0));
        _643 = vec4(_641.x, _641.y, _641.z, _628.w);
        _644 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _643 = _628;
        _644 = vec3(0.0);
    }
    vec4 _653;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _651 = clamp(_643.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _653 = vec4(_651.x, _651.y, _651.z, _643.w);
    }
    else
    {
        _653 = _643;
    }
    vec4 _708;
    if ((!_247) ? _630 : true)
    {
        float _662 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _675 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _680 = _154.x;
        float _681 = 1.0 - _680;
        float _683 = _154.y;
        float _684 = 1.0 - _683;
        float _687 = abs(_675 + 1.0);
        float _688 = abs(_675);
        float _691 = ((isnan(_681) ? _680 : (isnan(_680) ? _681 : min(_680, _681))) / length(vec2(dFdx(in_var_TEXCOORD1.x), dFdy(in_var_TEXCOORD1.x)))) - _662;
        float _693 = ((isnan(_684) ? _683 : (isnan(_683) ? _684 : min(_683, _684))) / length(vec2(dFdx(in_var_TEXCOORD1.y), dFdy(in_var_TEXCOORD1.y)))) - _662;
        float _695 = ((isnan(_688) ? _687 : (isnan(_687) ? _688 : min(_687, _688))) / length(vec2(dFdx(_675), dFdy(_675)))) - _662;
        float _696 = isnan(_693) ? _691 : (isnan(_691) ? _693 : min(_691, _693));
        float _698 = clamp(isnan(_695) ? _696 : (isnan(_696) ? _695 : min(_696, _695)), 0.0, 1.0);
        vec3 _701 = mix(_644, _653.xyz, vec3(_698));
        vec4 _702 = vec4(_701.x, _701.y, _701.z, _653.w);
        _702.w = 1.0 - ((1.0 - _653.w) * _698);
        _708 = _702;
    }
    else
    {
        _708 = _653;
    }
    vec4 _711 = _708 * ViewParams.RoomAlpha;
    vec3 _712 = _711.xyz;
    vec3 _772;
    do
    {
        int _718 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_718 == 0)
        {
            _772 = _712;
            break;
        }
        float _725 = length(ViewParams.DofDirectionDistance.xyz);
        if (_725 <= 9.9999997473787516355514526367188e-05)
        {
            _772 = _712;
            break;
        }
        vec3 _730 = ViewParams.DofDirectionDistance.xyz / vec3(_725);
        float _739 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_730 * ViewParams.DofDirectionDistance.w)), _730);
        float _757;
        if (_718 == 2)
        {
            if (_739 >= 0.0)
            {
                _772 = _712;
                break;
            }
            _757 = -_739;
        }
        else
        {
            float _752;
            if (_718 == 3)
            {
                if (_739 <= 0.0)
                {
                    _772 = _712;
                    break;
                }
                _752 = _739;
            }
            else
            {
                _752 = abs(_739);
            }
            _757 = _752;
        }
        float _762 = clamp(_757 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_762 <= 0.0)
        {
            _772 = _712;
            break;
        }
        _772 = _712 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_762));
        break;
    } while(false);
    vec4 _877;
    vec3 _878;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _877 = vec4(_772.x, _772.y, _772.z, _711.w);
            _878 = _772.xyz;
            break;
        }
        vec2 _788 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _789 = ViewParams.BrushShape == 1;
        float _799;
        if (_789)
        {
            _799 = length(_788);
        }
        else
        {
            float _794 = abs(_788.x);
            float _796 = abs(_788.y);
            _799 = isnan(_796) ? _794 : (isnan(_794) ? _796 : max(_794, _796));
        }
        float _804 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _805 = 2048.0 * _804;
        float _806 = fwidth(_799);
        float _811 = step(_799, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _825 = _711.w;
        float _826 = isnan(_811) ? _825 : (isnan(_825) ? _811 : max(_825, _811));
        float _831 = clamp(1.0 - ((abs(_799 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _806 : (isnan(_806) ? 0.001000000047497451305389404296875 : max(_806, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _805 : (isnan(_805) ? 0.001000000047497451305389404296875 : max(_805, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _833 = mix(mix(_772.xyz, clamp(((_772.xyz + ViewParams.BrushColor.xyz) - ((_772.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_772.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_811)), vec3(1.0), vec3(_831));
        float _834 = isnan(_831) ? _826 : (isnan(_826) ? _831 : max(_826, _831));
        vec4 _835;
        _835.w = _834;
        vec4 _875;
        vec3 _876;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _841 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _842 = sin(_841);
            float _843 = cos(_841);
            float _845 = dot(_788, vec2(_842, _843));
            float _849 = abs(dot(_788, vec2(-_843, _842)));
            float _850 = fwidth(_849);
            float _860;
            if (_789)
            {
                _860 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _856 = abs(_842);
                float _857 = abs(_843);
                _860 = ViewParams.BrushCenter.w / (isnan(_857) ? _856 : (isnan(_856) ? _857 : max(_856, _857)));
            }
            float _865 = _804 * 1433.5999755859375;
            float _870 = clamp(1.0 - ((_849 / (isnan(0.001000000047497451305389404296875) ? _850 : (isnan(_850) ? 0.001000000047497451305389404296875 : max(_850, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _865 : (isnan(_865) ? 0.001000000047497451305389404296875 : max(_865, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _845) * step(_845, isnan(1024.0) ? _860 : (isnan(_860) ? 1024.0 : max(_860, 1024.0))));
            vec4 _874;
            _874.w = isnan(_870) ? _834 : (isnan(_834) ? _870 : max(_834, _870));
            _875 = _874;
            _876 = mix(_833, vec3(1.0), vec3(_870));
        }
        else
        {
            _875 = _835;
            _876 = _833;
        }
        _877 = _875;
        _878 = _876;
        break;
    } while(false);
    if ((dot(vec4(_878.x, _878.y, _878.z, _877.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_878.x, _878.y, _878.z, _877.w);
}
