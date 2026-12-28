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

vec4 _117;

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
    uint _129 = in_var_TEXCOORD4.z & 3u;
    vec2 _136 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _137 = abs(in_var_TEXCOORD1);
    vec2 _139 = abs(_137 - _136);
    float _141 = _139.y;
    float _142 = _139.x - _141;
    float _143 = 2.0 - _142;
    float _146 = (_143 * _143) - (8.0 * _141);
    float _150 = 0.5 * (_143 - sqrt(isnan(0.0) ? _146 : (isnan(_146) ? 0.0 : max(_146, 0.0))));
    float _166 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _171 = (_137 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _166 : (isnan(_166) ? 1.0 : max(_166, 1.0))) * 0.0039215688593685626983642578125);
    bool _172 = _129 == 2u;
    vec2 _177;
    if (_172)
    {
        _177 = clamp(_171, vec2(0.0), vec2(1.0));
    }
    else
    {
        _177 = abs(_136 - clamp(vec2(_150 + _142, _150), vec2(0.0), vec2(1.0)));
    }
    vec2 _198;
    if (_129 != 0u)
    {
        _198 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _177) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _198 = in_var_TEXCOORD0;
    }
    bool _209;
    if (_172)
    {
        bool _208;
        if (!any(lessThan(_171, vec2(0.0))))
        {
            _208 = any(greaterThan(_171, vec2(1.0)));
        }
        else
        {
            _208 = true;
        }
        _209 = _208;
    }
    else
    {
        _209 = false;
    }
    float _210 = _209 ? 0.0 : 1.0;
    vec4 _225;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _225 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_198, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _225 = vec4(1.0);
    }
    vec3 _227 = _225.xyz * _210;
    bool _230 = (in_var_TEXCOORD3 & 256u) != 0u;
    vec4 _372;
    if (_230)
    {
        vec4 _342;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _342 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_198, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_210, _210, _210, 1.0);
        }
        else
        {
            _342 = vec4(_227.x, _227.y, _227.z, _225.w);
        }
        vec4 _371;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _371 = vec4(0.0);
        }
        else
        {
            float _351 = step(0.5, in_var_COLOR.w);
            vec3 _356 = clamp(in_var_COLOR.xyz + _342.xyz, vec3(0.0), vec3(1.0));
            vec3 _358 = clamp(in_var_COLOR.xyz - _342.xyz, vec3(0.0), vec3(1.0));
            bvec3 _360 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _371 = vec4(mix(_342.xyz * in_var_COLOR.xyz, vec3(_360.x ? _358.x : _356.x, _360.y ? _358.y : _356.y, _360.z ? _358.z : _356.z), vec3(_351)), mix(_342.w, 1.0, _351));
        }
        _372 = _371;
    }
    else
    {
        uint _239 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        vec3 _245;
        if (_239 == 15u)
        {
            _245 = vec3(1.0);
        }
        else
        {
            _245 = _227.xyz;
        }
        bvec3 _698 = isnan(in_var_COLOR.xyz);
        bvec3 _699 = isnan(vec3(1.0));
        vec3 _700 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _701 = vec3(_698.x ? vec3(1.0).x : _700.x, _698.y ? vec3(1.0).y : _700.y, _698.z ? vec3(1.0).z : _700.z);
        vec3 _249 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _703 = isnan(_249);
        bvec3 _704 = isnan(vec3(0.0));
        vec3 _705 = max(_249, vec3(0.0));
        vec3 _706 = vec3(_703.x ? vec3(0.0).x : _705.x, _703.y ? vec3(0.0).y : _705.y, _703.z ? vec3(0.0).z : _705.z);
        vec4 _258 = vec4(((_245 * vec3(_699.x ? in_var_COLOR.xyz.x : _701.x, _699.y ? in_var_COLOR.xyz.y : _701.y, _699.z ? in_var_COLOR.xyz.z : _701.z)) + (vec3(_704.x ? _249.x : _706.x, _704.y ? _249.y : _706.y, _704.z ? _249.z : _706.z) * 0.37000000476837158203125)) * _225.w, _225.w);
        vec4 _327;
        if (_239 >= 2u)
        {
            vec4 _262 = _258;
            _262.w = 0.0;
            bool _269;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _269 = _239 != 2u;
            }
            else
            {
                _269 = false;
            }
            bool _273;
            if (_269)
            {
                _273 = _239 != 15u;
            }
            else
            {
                _273 = false;
            }
            vec4 _326;
            if (_273)
            {
                vec2 _278 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _279 = fwidth(_278);
                bvec2 _708 = isnan(_279);
                bvec2 _709 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _710 = max(_279, vec2(9.9999997473787516355514526367188e-06));
                vec2 _711 = vec2(_708.x ? vec2(9.9999997473787516355514526367188e-06).x : _710.x, _708.y ? vec2(9.9999997473787516355514526367188e-06).y : _710.y);
                vec2 _280 = vec2(_709.x ? _279.x : _711.x, _709.y ? _279.y : _711.y);
                vec2 _284 = (smoothstep(-_280, _280, _278) * 2.0) - vec2(1.0);
                float _288 = (0.5 * _284.x) * _284.y;
                float _289 = _288 + 0.5;
                vec4 _290 = _262;
                _290.w = _225.w;
                vec4 _325;
                switch (_239)
                {
                    case 5u:
                    {
                        vec3 _321 = _290.xyz * (1.0 - (_289 * 0.5));
                        vec4 _322 = vec4(_321.x, _321.y, _321.z, _290.w);
                        _322.w = _289 * 0.800000011920928955078125;
                        _325 = _322;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _313 = abs(vec3(_289) - _290.xyz);
                        vec4 _314 = vec4(_313.x, _313.y, _313.z, _290.w);
                        _314.w = (0.5 - _288) * 0.5;
                        _325 = _314;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _306 = _290.xyz * (1.0 - (_289 * 0.300000011920928955078125));
                        vec4 _307 = vec4(_306.x, _306.y, _306.z, _290.w);
                        _307.w = _289 * 0.800000011920928955078125;
                        _325 = _307;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _299 = _290.xyz * (1.0 - (_289 * 0.20000000298023223876953125));
                        vec4 _300 = vec4(_299.x, _299.y, _299.z, _290.w);
                        _300.w = _289 * 0.5;
                        _325 = _300;
                        break;
                    }
                    default:
                    {
                        _325 = _290;
                        break;
                    }
                }
                _326 = _325;
            }
            else
            {
                _326 = _262;
            }
            _327 = _326;
        }
        else
        {
            _327 = _258;
        }
        _372 = _327;
    }
    bool _374 = (in_var_TEXCOORD3 & 128u) != 0u;
    bool _376 = (in_var_TEXCOORD3 & 1024u) != 0u;
    vec4 _385;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _383 = clamp(_372.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _385 = vec4(_383.x, _383.y, _383.z, _372.w);
    }
    else
    {
        _385 = _372;
    }
    vec4 _446;
    vec3 _447;
    if (_374)
    {
        vec4 _445;
        if (_376)
        {
            vec3 _413 = _227.xyz * _225.w;
            vec3 _415 = (ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _225.w;
            vec3 _419 = clamp(_413 + _385.xyz, vec3(0.0), vec3(1.0)) + _415;
            float _420 = _419.x;
            float _421 = _419.y;
            float _422 = isnan(_421) ? _420 : (isnan(_420) ? _421 : max(_420, _421));
            float _423 = _419.z;
            float _425 = (isnan(_423) ? _422 : (isnan(_422) ? _423 : max(_422, _423))) - 1.0;
            vec3 _431 = clamp(_413, vec3(0.0), vec3(1.0)) + _415;
            float _432 = _431.x;
            float _433 = _431.y;
            float _434 = isnan(_433) ? _432 : (isnan(_432) ? _433 : max(_432, _433));
            float _435 = _431.z;
            float _437 = (isnan(_435) ? _434 : (isnan(_434) ? _435 : max(_434, _435))) - 1.0;
            vec3 _442 = clamp(_419 - vec3(isnan(0.0) ? _425 : (isnan(_425) ? 0.0 : max(_425, 0.0))), vec3(0.0), vec3(1.0)) - clamp(_431 - vec3(isnan(0.0) ? _437 : (isnan(_437) ? 0.0 : max(_437, 0.0))), vec3(0.0), vec3(1.0));
            bvec3 _743 = isnan(_442);
            bvec3 _744 = isnan(vec3(0.0));
            vec3 _745 = max(_442, vec3(0.0));
            vec3 _746 = vec3(_743.x ? vec3(0.0).x : _745.x, _743.y ? vec3(0.0).y : _745.y, _743.z ? vec3(0.0).z : _745.z);
            vec3 _443 = vec3(_744.x ? _442.x : _746.x, _744.y ? _442.y : _746.y, _744.z ? _442.z : _746.z);
            _445 = vec4(_443.x, _443.y, _443.z, _385.w);
        }
        else
        {
            vec3 _399 = clamp(_385.xyz, vec3(0.0), vec3(1.0)) + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _385.w);
            float _400 = _399.x;
            float _401 = _399.y;
            float _402 = isnan(_401) ? _400 : (isnan(_400) ? _401 : max(_400, _401));
            float _403 = _399.z;
            float _405 = (isnan(_403) ? _402 : (isnan(_402) ? _403 : max(_402, _403))) - 1.0;
            vec3 _409 = clamp(_399 - vec3(isnan(0.0) ? _405 : (isnan(_405) ? 0.0 : max(_405, 0.0))), vec3(0.0), vec3(1.0));
            _445 = vec4(_409.x, _409.y, _409.z, _385.w);
        }
        _446 = _445;
        _447 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _446 = _385;
        _447 = vec3(0.0);
    }
    vec4 _508;
    if ((!_230) ? _374 : true)
    {
        float _456 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _459 = dFdx(in_var_TEXCOORD1.x);
        float _460 = dFdy(in_var_TEXCOORD1.x);
        float _465 = dFdx(in_var_TEXCOORD1.y);
        float _466 = dFdy(in_var_TEXCOORD1.y);
        float _469 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _470 = dFdx(_469);
        float _471 = dFdy(_469);
        float _474 = _137.x;
        float _475 = 1.0 - _474;
        float _477 = _137.y;
        float _478 = 1.0 - _477;
        float _481 = abs(_469 + 1.0);
        float _482 = abs(_469);
        float _485 = ((isnan(_475) ? _474 : (isnan(_474) ? _475 : min(_474, _475))) / length(vec2(_459, _460))) - _456;
        float _487 = ((isnan(_478) ? _477 : (isnan(_477) ? _478 : min(_477, _478))) / length(vec2(_465, _466))) - _456;
        float _489 = ((isnan(_482) ? _481 : (isnan(_481) ? _482 : min(_481, _482))) / length(vec2(_470, _471))) - _456;
        float _490 = isnan(_487) ? _485 : (isnan(_485) ? _487 : min(_485, _487));
        float _492 = clamp(isnan(_489) ? _490 : (isnan(_490) ? _489 : min(_490, _489)), 0.0, 1.0);
        bvec3 _493 = bvec3(_376);
        vec3 _497 = mix(vec3(_493.x ? vec3(0.0).x : _447.x, _493.y ? vec3(0.0).y : _447.y, _493.z ? vec3(0.0).z : _447.z), _446.xyz, vec3(_492));
        vec4 _498 = vec4(_497.x, _497.y, _497.z, _446.w);
        float _506;
        if (_376)
        {
            _506 = 0.0;
        }
        else
        {
            _506 = 1.0 - ((1.0 - _446.w) * _492);
        }
        _498.w = _506;
        _508 = _498;
    }
    else
    {
        _508 = _446;
    }
    vec4 _511 = _508 * ViewParams.RoomAlpha;
    vec3 _512 = _511.xyz;
    vec3 _572;
    do
    {
        int _518 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_518 == 0)
        {
            _572 = _512;
            break;
        }
        float _525 = length(ViewParams.DofDirectionDistance.xyz);
        if (_525 <= 9.9999997473787516355514526367188e-05)
        {
            _572 = _512;
            break;
        }
        vec3 _530 = ViewParams.DofDirectionDistance.xyz / vec3(_525);
        float _539 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_530 * ViewParams.DofDirectionDistance.w)), _530);
        float _557;
        if (_518 == 2)
        {
            if (_539 >= 0.0)
            {
                _572 = _512;
                break;
            }
            _557 = -_539;
        }
        else
        {
            float _552;
            if (_518 == 3)
            {
                if (_539 <= 0.0)
                {
                    _572 = _512;
                    break;
                }
                _552 = _539;
            }
            else
            {
                _552 = abs(_539);
            }
            _557 = _552;
        }
        float _562 = clamp(_557 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_562 <= 0.0)
        {
            _572 = _512;
            break;
        }
        _572 = _512 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_562));
        break;
    } while(false);
    vec4 _677;
    vec3 _678;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _677 = vec4(_572.x, _572.y, _572.z, _511.w);
            _678 = _572.xyz;
            break;
        }
        vec2 _588 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _589 = ViewParams.BrushShape == 1;
        float _599;
        if (_589)
        {
            _599 = length(_588);
        }
        else
        {
            float _594 = abs(_588.x);
            float _596 = abs(_588.y);
            _599 = isnan(_596) ? _594 : (isnan(_594) ? _596 : max(_594, _596));
        }
        float _604 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _605 = 2048.0 * _604;
        float _606 = fwidth(_599);
        float _611 = step(_599, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _625 = _511.w;
        float _626 = isnan(_611) ? _625 : (isnan(_625) ? _611 : max(_625, _611));
        float _631 = clamp(1.0 - ((abs(_599 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _606 : (isnan(_606) ? 0.001000000047497451305389404296875 : max(_606, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _605 : (isnan(_605) ? 0.001000000047497451305389404296875 : max(_605, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _633 = mix(mix(_572.xyz, clamp(((_572.xyz + ViewParams.BrushColor.xyz) - ((_572.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_572.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_611)), vec3(1.0), vec3(_631));
        float _634 = isnan(_631) ? _626 : (isnan(_626) ? _631 : max(_626, _631));
        vec4 _635;
        _635.w = _634;
        vec4 _675;
        vec3 _676;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _641 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _642 = sin(_641);
            float _643 = cos(_641);
            float _645 = dot(_588, vec2(_642, _643));
            float _649 = abs(dot(_588, vec2(-_643, _642)));
            float _650 = fwidth(_649);
            float _660;
            if (_589)
            {
                _660 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _656 = abs(_642);
                float _657 = abs(_643);
                _660 = ViewParams.BrushCenter.w / (isnan(_657) ? _656 : (isnan(_656) ? _657 : max(_656, _657)));
            }
            float _665 = _604 * 1433.5999755859375;
            float _670 = clamp(1.0 - ((_649 / (isnan(0.001000000047497451305389404296875) ? _650 : (isnan(_650) ? 0.001000000047497451305389404296875 : max(_650, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _665 : (isnan(_665) ? 0.001000000047497451305389404296875 : max(_665, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _645) * step(_645, isnan(1024.0) ? _660 : (isnan(_660) ? 1024.0 : max(_660, 1024.0))));
            vec4 _674;
            _674.w = isnan(_670) ? _634 : (isnan(_634) ? _670 : max(_634, _670));
            _675 = _674;
            _676 = mix(_633, vec3(1.0), vec3(_670));
        }
        else
        {
            _675 = _635;
            _676 = _633;
        }
        _677 = _675;
        _678 = _676;
        break;
    } while(false);
    if ((dot(vec4(_678.x, _678.y, _678.z, _677.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_678.x, _678.y, _678.z, _677.w);
}
