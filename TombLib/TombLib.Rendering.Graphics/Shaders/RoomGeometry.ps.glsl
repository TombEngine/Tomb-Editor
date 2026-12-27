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

vec4 _120;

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
    uint _132 = in_var_TEXCOORD4.z & 3u;
    vec2 _139 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _140 = abs(in_var_TEXCOORD1);
    vec2 _142 = abs(_140 - _139);
    float _144 = _142.y;
    float _145 = _142.x - _144;
    float _146 = 2.0 - _145;
    float _149 = (_146 * _146) - (8.0 * _144);
    float _153 = 0.5 * (_146 - sqrt(isnan(0.0) ? _149 : (isnan(_149) ? 0.0 : max(_149, 0.0))));
    float _169 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _174 = (_140 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _169 : (isnan(_169) ? 1.0 : max(_169, 1.0))) * 0.0039215688593685626983642578125);
    bool _175 = _132 == 2u;
    vec2 _180;
    if (_175)
    {
        _180 = clamp(_174, vec2(0.0), vec2(1.0));
    }
    else
    {
        _180 = abs(_139 - clamp(vec2(_153 + _145, _153), vec2(0.0), vec2(1.0)));
    }
    vec2 _201;
    if (_132 != 0u)
    {
        _201 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _180) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _201 = in_var_TEXCOORD0;
    }
    bool _212;
    if (_175)
    {
        bool _211;
        if (!any(lessThan(_174, vec2(0.0))))
        {
            _211 = any(greaterThan(_174, vec2(1.0)));
        }
        else
        {
            _211 = true;
        }
        _212 = _211;
    }
    else
    {
        _212 = false;
    }
    float _213 = _212 ? 0.0 : 1.0;
    vec4 _228;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _228 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_201, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _228 = vec4(1.0);
    }
    vec3 _230 = _228.xyz * _213;
    bool _233 = (in_var_TEXCOORD3 & 256u) != 0u;
    vec4 _366;
    if (_233)
    {
        vec4 _336;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _336 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_201, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_213, _213, _213, 1.0);
        }
        else
        {
            _336 = vec4(_230.x, _230.y, _230.z, _228.w);
        }
        vec4 _365;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _365 = vec4(0.0);
        }
        else
        {
            float _345 = step(0.5, in_var_COLOR.w);
            vec3 _350 = clamp(in_var_COLOR.xyz + _336.xyz, vec3(0.0), vec3(1.0));
            vec3 _352 = clamp(in_var_COLOR.xyz - _336.xyz, vec3(0.0), vec3(1.0));
            bvec3 _354 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _365 = vec4(mix(_336.xyz * in_var_COLOR.xyz, vec3(_354.x ? _352.x : _350.x, _354.y ? _352.y : _350.y, _354.z ? _352.z : _350.z), vec3(_345)), mix(_336.w, 1.0, _345));
        }
        _366 = _365;
    }
    else
    {
        uint _242 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        bvec3 _644 = isnan(in_var_COLOR.xyz);
        bvec3 _645 = isnan(vec3(1.0));
        vec3 _646 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _647 = vec3(_644.x ? vec3(1.0).x : _646.x, _644.y ? vec3(1.0).y : _646.y, _644.z ? vec3(1.0).z : _646.z);
        vec3 _247 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _649 = isnan(_247);
        bvec3 _650 = isnan(vec3(0.0));
        vec3 _651 = max(_247, vec3(0.0));
        vec3 _652 = vec3(_649.x ? vec3(0.0).x : _651.x, _649.y ? vec3(0.0).y : _651.y, _649.z ? vec3(0.0).z : _651.z);
        vec4 _256 = vec4(((_230.xyz * vec3(_645.x ? in_var_COLOR.xyz.x : _647.x, _645.y ? in_var_COLOR.xyz.y : _647.y, _645.z ? in_var_COLOR.xyz.z : _647.z)) + (vec3(_650.x ? _247.x : _652.x, _650.y ? _247.y : _652.y, _650.z ? _247.z : _652.z) * 0.37000000476837158203125)) * _228.w, _228.w);
        vec4 _321;
        if (_242 >= 2u)
        {
            vec4 _260 = _256;
            _260.w = 0.0;
            bool _267;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _267 = _242 != 2u;
            }
            else
            {
                _267 = false;
            }
            vec4 _320;
            if (_267)
            {
                vec2 _272 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _273 = fwidth(_272);
                bvec2 _654 = isnan(_273);
                bvec2 _655 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _656 = max(_273, vec2(9.9999997473787516355514526367188e-06));
                vec2 _657 = vec2(_654.x ? vec2(9.9999997473787516355514526367188e-06).x : _656.x, _654.y ? vec2(9.9999997473787516355514526367188e-06).y : _656.y);
                vec2 _274 = vec2(_655.x ? _273.x : _657.x, _655.y ? _273.y : _657.y);
                vec2 _278 = (smoothstep(-_274, _274, _272) * 2.0) - vec2(1.0);
                float _282 = (0.5 * _278.x) * _278.y;
                float _283 = _282 + 0.5;
                vec4 _284 = _260;
                _284.w = _228.w;
                vec4 _319;
                switch (_242)
                {
                    case 5u:
                    {
                        vec3 _315 = _284.xyz * (1.0 - (_283 * 0.5));
                        vec4 _316 = vec4(_315.x, _315.y, _315.z, _284.w);
                        _316.w = _283 * 0.800000011920928955078125;
                        _319 = _316;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _307 = abs(vec3(_283) - _284.xyz);
                        vec4 _308 = vec4(_307.x, _307.y, _307.z, _284.w);
                        _308.w = (0.5 - _282) * 0.5;
                        _319 = _308;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _300 = _284.xyz * (1.0 - (_283 * 0.300000011920928955078125));
                        vec4 _301 = vec4(_300.x, _300.y, _300.z, _284.w);
                        _301.w = _283 * 0.800000011920928955078125;
                        _319 = _301;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _293 = _284.xyz * (1.0 - (_283 * 0.20000000298023223876953125));
                        vec4 _294 = vec4(_293.x, _293.y, _293.z, _284.w);
                        _294.w = _283 * 0.5;
                        _319 = _294;
                        break;
                    }
                    default:
                    {
                        _319 = _284;
                        break;
                    }
                }
                _320 = _319;
            }
            else
            {
                _320 = _260;
            }
            _321 = _320;
        }
        else
        {
            _321 = _256;
        }
        _366 = _321;
    }
    vec4 _374;
    if ((in_var_TEXCOORD3 & 1024u) != 0u)
    {
        vec3 _372 = _366.xyz * vec3(0.501960813999176025390625, 0.878431379795074462890625, 1.0);
        _374 = vec4(_372.x, _372.y, _372.z, _366.w);
    }
    else
    {
        _374 = _366;
    }
    bool _376 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _389;
    vec3 _390;
    if (_376)
    {
        vec3 _387 = clamp(_374.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _374.w), vec3(0.0), vec3(1.0));
        _389 = vec4(_387.x, _387.y, _387.z, _374.w);
        _390 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _389 = _374;
        _390 = vec3(0.0);
    }
    vec4 _399;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _397 = clamp(_389.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _399 = vec4(_397.x, _397.y, _397.z, _389.w);
    }
    else
    {
        _399 = _389;
    }
    vec4 _454;
    if ((!_233) ? _376 : true)
    {
        float _408 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _411 = dFdx(in_var_TEXCOORD1.x);
        float _412 = dFdy(in_var_TEXCOORD1.x);
        float _417 = dFdx(in_var_TEXCOORD1.y);
        float _418 = dFdy(in_var_TEXCOORD1.y);
        float _421 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _422 = dFdx(_421);
        float _423 = dFdy(_421);
        float _426 = _140.x;
        float _427 = 1.0 - _426;
        float _429 = _140.y;
        float _430 = 1.0 - _429;
        float _433 = abs(_421 + 1.0);
        float _434 = abs(_421);
        float _437 = ((isnan(_427) ? _426 : (isnan(_426) ? _427 : min(_426, _427))) / length(vec2(_411, _412))) - _408;
        float _439 = ((isnan(_430) ? _429 : (isnan(_429) ? _430 : min(_429, _430))) / length(vec2(_417, _418))) - _408;
        float _441 = ((isnan(_434) ? _433 : (isnan(_433) ? _434 : min(_433, _434))) / length(vec2(_422, _423))) - _408;
        float _442 = isnan(_439) ? _437 : (isnan(_437) ? _439 : min(_437, _439));
        float _444 = clamp(isnan(_441) ? _442 : (isnan(_442) ? _441 : min(_442, _441)), 0.0, 1.0);
        vec3 _447 = mix(_390, _399.xyz, vec3(_444));
        vec4 _448 = vec4(_447.x, _447.y, _447.z, _399.w);
        _448.w = 1.0 - ((1.0 - _399.w) * _444);
        _454 = _448;
    }
    else
    {
        _454 = _399;
    }
    vec4 _457 = _454 * ViewParams.RoomAlpha;
    vec3 _458 = _457.xyz;
    vec3 _518;
    do
    {
        int _464 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_464 == 0)
        {
            _518 = _458;
            break;
        }
        float _471 = length(ViewParams.DofDirectionDistance.xyz);
        if (_471 <= 9.9999997473787516355514526367188e-05)
        {
            _518 = _458;
            break;
        }
        vec3 _476 = ViewParams.DofDirectionDistance.xyz / vec3(_471);
        float _485 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_476 * ViewParams.DofDirectionDistance.w)), _476);
        float _503;
        if (_464 == 2)
        {
            if (_485 >= 0.0)
            {
                _518 = _458;
                break;
            }
            _503 = -_485;
        }
        else
        {
            float _498;
            if (_464 == 3)
            {
                if (_485 <= 0.0)
                {
                    _518 = _458;
                    break;
                }
                _498 = _485;
            }
            else
            {
                _498 = abs(_485);
            }
            _503 = _498;
        }
        float _508 = clamp(_503 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_508 <= 0.0)
        {
            _518 = _458;
            break;
        }
        _518 = _458 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_508));
        break;
    } while(false);
    vec4 _623;
    vec3 _624;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _623 = vec4(_518.x, _518.y, _518.z, _457.w);
            _624 = _518.xyz;
            break;
        }
        vec2 _534 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _535 = ViewParams.BrushShape == 1;
        float _545;
        if (_535)
        {
            _545 = length(_534);
        }
        else
        {
            float _540 = abs(_534.x);
            float _542 = abs(_534.y);
            _545 = isnan(_542) ? _540 : (isnan(_540) ? _542 : max(_540, _542));
        }
        float _550 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _551 = 2048.0 * _550;
        float _552 = fwidth(_545);
        float _557 = step(_545, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _571 = _457.w;
        float _572 = isnan(_557) ? _571 : (isnan(_571) ? _557 : max(_571, _557));
        float _577 = clamp(1.0 - ((abs(_545 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _552 : (isnan(_552) ? 0.001000000047497451305389404296875 : max(_552, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _551 : (isnan(_551) ? 0.001000000047497451305389404296875 : max(_551, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _579 = mix(mix(_518.xyz, clamp(((_518.xyz + ViewParams.BrushColor.xyz) - ((_518.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_518.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_557)), vec3(1.0), vec3(_577));
        float _580 = isnan(_577) ? _572 : (isnan(_572) ? _577 : max(_572, _577));
        vec4 _581;
        _581.w = _580;
        vec4 _621;
        vec3 _622;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _587 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _588 = sin(_587);
            float _589 = cos(_587);
            float _591 = dot(_534, vec2(_588, _589));
            float _595 = abs(dot(_534, vec2(-_589, _588)));
            float _596 = fwidth(_595);
            float _606;
            if (_535)
            {
                _606 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _602 = abs(_588);
                float _603 = abs(_589);
                _606 = ViewParams.BrushCenter.w / (isnan(_603) ? _602 : (isnan(_602) ? _603 : max(_602, _603)));
            }
            float _611 = _550 * 1433.5999755859375;
            float _616 = clamp(1.0 - ((_595 / (isnan(0.001000000047497451305389404296875) ? _596 : (isnan(_596) ? 0.001000000047497451305389404296875 : max(_596, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _611 : (isnan(_611) ? 0.001000000047497451305389404296875 : max(_611, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _591) * step(_591, isnan(1024.0) ? _606 : (isnan(_606) ? 1024.0 : max(_606, 1024.0))));
            vec4 _620;
            _620.w = isnan(_616) ? _580 : (isnan(_580) ? _616 : max(_580, _616));
            _621 = _620;
            _622 = mix(_579, vec3(1.0), vec3(_616));
        }
        else
        {
            _621 = _581;
            _622 = _579;
        }
        _623 = _621;
        _624 = _622;
        break;
    } while(false);
    if ((dot(vec4(_624.x, _624.y, _624.z, _623.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_624.x, _624.y, _624.z, _623.w);
}

