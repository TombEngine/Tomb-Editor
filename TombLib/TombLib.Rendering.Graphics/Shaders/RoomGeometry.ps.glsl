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

vec4 _116;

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
    uint _128 = in_var_TEXCOORD4.z & 3u;
    vec2 _135 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _136 = abs(in_var_TEXCOORD1);
    vec2 _138 = abs(_136 - _135);
    float _140 = _138.y;
    float _141 = _138.x - _140;
    float _142 = 2.0 - _141;
    float _145 = (_142 * _142) - (8.0 * _140);
    float _149 = 0.5 * (_142 - sqrt(isnan(0.0) ? _145 : (isnan(_145) ? 0.0 : max(_145, 0.0))));
    float _165 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _170 = (_136 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _165 : (isnan(_165) ? 1.0 : max(_165, 1.0))) * 0.0039215688593685626983642578125);
    bool _171 = _128 == 2u;
    vec2 _176;
    if (_171)
    {
        _176 = clamp(_170, vec2(0.0), vec2(1.0));
    }
    else
    {
        _176 = abs(_135 - clamp(vec2(_149 + _141, _149), vec2(0.0), vec2(1.0)));
    }
    vec2 _197;
    if (_128 != 0u)
    {
        _197 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _176) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _197 = in_var_TEXCOORD0;
    }
    bool _208;
    if (_171)
    {
        bool _207;
        if (!any(lessThan(_170, vec2(0.0))))
        {
            _207 = any(greaterThan(_170, vec2(1.0)));
        }
        else
        {
            _207 = true;
        }
        _208 = _207;
    }
    else
    {
        _208 = false;
    }
    float _209 = _208 ? 0.0 : 1.0;
    vec4 _224;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _224 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_197, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _224 = vec4(1.0);
    }
    vec3 _226 = _224.xyz * _209;
    bool _229 = (in_var_TEXCOORD3 & 256u) != 0u;
    vec4 _362;
    if (_229)
    {
        vec4 _332;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _332 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_197, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_209, _209, _209, 1.0);
        }
        else
        {
            _332 = vec4(_226.x, _226.y, _226.z, _224.w);
        }
        vec4 _361;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _361 = vec4(0.0);
        }
        else
        {
            float _341 = step(0.5, in_var_COLOR.w);
            vec3 _346 = clamp(in_var_COLOR.xyz + _332.xyz, vec3(0.0), vec3(1.0));
            vec3 _348 = clamp(in_var_COLOR.xyz - _332.xyz, vec3(0.0), vec3(1.0));
            bvec3 _350 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _361 = vec4(mix(_332.xyz * in_var_COLOR.xyz, vec3(_350.x ? _348.x : _346.x, _350.y ? _348.y : _346.y, _350.z ? _348.z : _346.z), vec3(_341)), mix(_332.w, 1.0, _341));
        }
        _362 = _361;
    }
    else
    {
        uint _238 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        bvec3 _632 = isnan(in_var_COLOR.xyz);
        bvec3 _633 = isnan(vec3(1.0));
        vec3 _634 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _635 = vec3(_632.x ? vec3(1.0).x : _634.x, _632.y ? vec3(1.0).y : _634.y, _632.z ? vec3(1.0).z : _634.z);
        vec3 _243 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _637 = isnan(_243);
        bvec3 _638 = isnan(vec3(0.0));
        vec3 _639 = max(_243, vec3(0.0));
        vec3 _640 = vec3(_637.x ? vec3(0.0).x : _639.x, _637.y ? vec3(0.0).y : _639.y, _637.z ? vec3(0.0).z : _639.z);
        vec4 _252 = vec4(((_226.xyz * vec3(_633.x ? in_var_COLOR.xyz.x : _635.x, _633.y ? in_var_COLOR.xyz.y : _635.y, _633.z ? in_var_COLOR.xyz.z : _635.z)) + (vec3(_638.x ? _243.x : _640.x, _638.y ? _243.y : _640.y, _638.z ? _243.z : _640.z) * 0.37000000476837158203125)) * _224.w, _224.w);
        vec4 _317;
        if (_238 >= 2u)
        {
            vec4 _256 = _252;
            _256.w = 0.0;
            bool _263;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _263 = _238 != 2u;
            }
            else
            {
                _263 = false;
            }
            vec4 _316;
            if (_263)
            {
                vec2 _268 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _269 = fwidth(_268);
                bvec2 _642 = isnan(_269);
                bvec2 _643 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _644 = max(_269, vec2(9.9999997473787516355514526367188e-06));
                vec2 _645 = vec2(_642.x ? vec2(9.9999997473787516355514526367188e-06).x : _644.x, _642.y ? vec2(9.9999997473787516355514526367188e-06).y : _644.y);
                vec2 _270 = vec2(_643.x ? _269.x : _645.x, _643.y ? _269.y : _645.y);
                vec2 _274 = (smoothstep(-_270, _270, _268) * 2.0) - vec2(1.0);
                float _278 = (0.5 * _274.x) * _274.y;
                float _279 = _278 + 0.5;
                vec4 _280 = _256;
                _280.w = _224.w;
                vec4 _315;
                switch (_238)
                {
                    case 5u:
                    {
                        vec3 _311 = _280.xyz * (1.0 - (_279 * 0.5));
                        vec4 _312 = vec4(_311.x, _311.y, _311.z, _280.w);
                        _312.w = _279 * 0.800000011920928955078125;
                        _315 = _312;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _303 = abs(vec3(_279) - _280.xyz);
                        vec4 _304 = vec4(_303.x, _303.y, _303.z, _280.w);
                        _304.w = (0.5 - _278) * 0.5;
                        _315 = _304;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _296 = _280.xyz * (1.0 - (_279 * 0.300000011920928955078125));
                        vec4 _297 = vec4(_296.x, _296.y, _296.z, _280.w);
                        _297.w = _279 * 0.800000011920928955078125;
                        _315 = _297;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _289 = _280.xyz * (1.0 - (_279 * 0.20000000298023223876953125));
                        vec4 _290 = vec4(_289.x, _289.y, _289.z, _280.w);
                        _290.w = _279 * 0.5;
                        _315 = _290;
                        break;
                    }
                    default:
                    {
                        _315 = _280;
                        break;
                    }
                }
                _316 = _315;
            }
            else
            {
                _316 = _256;
            }
            _317 = _316;
        }
        else
        {
            _317 = _252;
        }
        _362 = _317;
    }
    bool _364 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _377;
    vec3 _378;
    if (_364)
    {
        vec3 _375 = clamp(_362.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _362.w), vec3(0.0), vec3(1.0));
        _377 = vec4(_375.x, _375.y, _375.z, _362.w);
        _378 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _377 = _362;
        _378 = vec3(0.0);
    }
    vec4 _387;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _385 = clamp(_377.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _387 = vec4(_385.x, _385.y, _385.z, _377.w);
    }
    else
    {
        _387 = _377;
    }
    vec4 _442;
    if ((!_229) ? _364 : true)
    {
        float _396 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _409 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _414 = _136.x;
        float _415 = 1.0 - _414;
        float _417 = _136.y;
        float _418 = 1.0 - _417;
        float _421 = abs(_409 + 1.0);
        float _422 = abs(_409);
        float _425 = ((isnan(_415) ? _414 : (isnan(_414) ? _415 : min(_414, _415))) / length(vec2(dFdx(in_var_TEXCOORD1.x), dFdy(in_var_TEXCOORD1.x)))) - _396;
        float _427 = ((isnan(_418) ? _417 : (isnan(_417) ? _418 : min(_417, _418))) / length(vec2(dFdx(in_var_TEXCOORD1.y), dFdy(in_var_TEXCOORD1.y)))) - _396;
        float _429 = ((isnan(_422) ? _421 : (isnan(_421) ? _422 : min(_421, _422))) / length(vec2(dFdx(_409), dFdy(_409)))) - _396;
        float _430 = isnan(_427) ? _425 : (isnan(_425) ? _427 : min(_425, _427));
        float _432 = clamp(isnan(_429) ? _430 : (isnan(_430) ? _429 : min(_430, _429)), 0.0, 1.0);
        vec3 _435 = mix(_378, _387.xyz, vec3(_432));
        vec4 _436 = vec4(_435.x, _435.y, _435.z, _387.w);
        _436.w = 1.0 - ((1.0 - _387.w) * _432);
        _442 = _436;
    }
    else
    {
        _442 = _387;
    }
    vec4 _445 = _442 * ViewParams.RoomAlpha;
    vec3 _446 = _445.xyz;
    vec3 _506;
    do
    {
        int _452 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_452 == 0)
        {
            _506 = _446;
            break;
        }
        float _459 = length(ViewParams.DofDirectionDistance.xyz);
        if (_459 <= 9.9999997473787516355514526367188e-05)
        {
            _506 = _446;
            break;
        }
        vec3 _464 = ViewParams.DofDirectionDistance.xyz / vec3(_459);
        float _473 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_464 * ViewParams.DofDirectionDistance.w)), _464);
        float _491;
        if (_452 == 2)
        {
            if (_473 >= 0.0)
            {
                _506 = _446;
                break;
            }
            _491 = -_473;
        }
        else
        {
            float _486;
            if (_452 == 3)
            {
                if (_473 <= 0.0)
                {
                    _506 = _446;
                    break;
                }
                _486 = _473;
            }
            else
            {
                _486 = abs(_473);
            }
            _491 = _486;
        }
        float _496 = clamp(_491 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_496 <= 0.0)
        {
            _506 = _446;
            break;
        }
        _506 = _446 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_496));
        break;
    } while(false);
    vec4 _611;
    vec3 _612;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _611 = vec4(_506.x, _506.y, _506.z, _445.w);
            _612 = _506.xyz;
            break;
        }
        vec2 _522 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _523 = ViewParams.BrushShape == 1;
        float _533;
        if (_523)
        {
            _533 = length(_522);
        }
        else
        {
            float _528 = abs(_522.x);
            float _530 = abs(_522.y);
            _533 = isnan(_530) ? _528 : (isnan(_528) ? _530 : max(_528, _530));
        }
        float _538 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _539 = 2048.0 * _538;
        float _540 = fwidth(_533);
        float _545 = step(_533, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _559 = _445.w;
        float _560 = isnan(_545) ? _559 : (isnan(_559) ? _545 : max(_559, _545));
        float _565 = clamp(1.0 - ((abs(_533 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _540 : (isnan(_540) ? 0.001000000047497451305389404296875 : max(_540, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _539 : (isnan(_539) ? 0.001000000047497451305389404296875 : max(_539, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _567 = mix(mix(_506.xyz, clamp(((_506.xyz + ViewParams.BrushColor.xyz) - ((_506.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_506.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_545)), vec3(1.0), vec3(_565));
        float _568 = isnan(_565) ? _560 : (isnan(_560) ? _565 : max(_560, _565));
        vec4 _569;
        _569.w = _568;
        vec4 _609;
        vec3 _610;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _575 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _576 = sin(_575);
            float _577 = cos(_575);
            float _579 = dot(_522, vec2(_576, _577));
            float _583 = abs(dot(_522, vec2(-_577, _576)));
            float _584 = fwidth(_583);
            float _594;
            if (_523)
            {
                _594 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _590 = abs(_576);
                float _591 = abs(_577);
                _594 = ViewParams.BrushCenter.w / (isnan(_591) ? _590 : (isnan(_590) ? _591 : max(_590, _591)));
            }
            float _599 = _538 * 1433.5999755859375;
            float _604 = clamp(1.0 - ((_583 / (isnan(0.001000000047497451305389404296875) ? _584 : (isnan(_584) ? 0.001000000047497451305389404296875 : max(_584, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _599 : (isnan(_599) ? 0.001000000047497451305389404296875 : max(_599, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _579) * step(_579, isnan(1024.0) ? _594 : (isnan(_594) ? 1024.0 : max(_594, 1024.0))));
            vec4 _608;
            _608.w = isnan(_604) ? _568 : (isnan(_568) ? _604 : max(_568, _604));
            _609 = _608;
            _610 = mix(_567, vec3(1.0), vec3(_604));
        }
        else
        {
            _609 = _569;
            _610 = _567;
        }
        _611 = _609;
        _612 = _610;
        break;
    } while(false);
    if ((dot(vec4(_612.x, _612.y, _612.z, _611.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_612.x, _612.y, _612.z, _611.w);
}
