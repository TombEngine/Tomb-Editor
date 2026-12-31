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

vec4 _135;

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
    float MaxRoomLight;
    uint RoomPadding0;
    uint RoomPadding1;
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
layout(location = 6) in float in_var_TEXCOORD5;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    uint _148 = in_var_TEXCOORD4.z & 3u;
    vec2 _155 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _156 = abs(in_var_TEXCOORD1);
    vec2 _158 = abs(_156 - _155);
    float _160 = _158.y;
    float _161 = _158.x - _160;
    float _162 = 2.0 - _161;
    float _165 = (_162 * _162) - (8.0 * _160);
    float _169 = 0.5 * (_162 - sqrt(isnan(0.0) ? _165 : (isnan(_165) ? 0.0 : max(_165, 0.0))));
    float _185 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _190 = (_156 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _185 : (isnan(_185) ? 1.0 : max(_185, 1.0))) * 0.0039215688593685626983642578125);
    bool _191 = _148 == 2u;
    vec2 _196;
    if (_191)
    {
        _196 = clamp(_190, vec2(0.0), vec2(1.0));
    }
    else
    {
        _196 = abs(_155 - clamp(vec2(_169 + _161, _169), vec2(0.0), vec2(1.0)));
    }
    vec2 _217;
    if (_148 != 0u)
    {
        _217 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _196) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _217 = in_var_TEXCOORD0;
    }
    bool _228;
    if (_191)
    {
        bool _227;
        if (!any(lessThan(_190, vec2(0.0))))
        {
            _227 = any(greaterThan(_190, vec2(1.0)));
        }
        else
        {
            _227 = true;
        }
        _228 = _227;
    }
    else
    {
        _228 = false;
    }
    float _229 = _228 ? 0.0 : 1.0;
    vec4 _244;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _244 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_217, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _244 = vec4(1.0);
    }
    vec3 _246 = _244.xyz * _229;
    bool _249 = (in_var_TEXCOORD3 & 256u) != 0u;
    vec4 _642;
    if (_249)
    {
        vec4 _612;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _612 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_217, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_229, _229, _229, 1.0);
        }
        else
        {
            _612 = vec4(_246.x, _246.y, _246.z, _244.w);
        }
        vec4 _641;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _641 = vec4(0.0);
        }
        else
        {
            float _621 = step(0.5, in_var_COLOR.w);
            vec3 _626 = clamp(in_var_COLOR.xyz + _612.xyz, vec3(0.0), vec3(1.0));
            vec3 _628 = clamp(in_var_COLOR.xyz - _612.xyz, vec3(0.0), vec3(1.0));
            bvec3 _630 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _641 = vec4(mix(_612.xyz * in_var_COLOR.xyz, vec3(_630.x ? _628.x : _626.x, _630.y ? _628.y : _626.y, _630.z ? _628.z : _626.z), vec3(_621)), mix(_612.w, 1.0, _621));
        }
        _642 = _641;
    }
    else
    {
        uint _258 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        vec3 _264;
        if (_258 == 15u)
        {
            _264 = vec3(1.0);
        }
        else
        {
            _264 = _246.xyz;
        }
        bvec3 _1161 = isnan(in_var_COLOR.xyz);
        bvec3 _1162 = isnan(vec3(1.0));
        vec3 _1163 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _1164 = vec3(_1161.x ? vec3(1.0).x : _1163.x, _1161.y ? vec3(1.0).y : _1163.y, _1161.z ? vec3(1.0).z : _1163.z);
        vec3 _266 = vec3(_1162.x ? in_var_COLOR.xyz.x : _1164.x, _1162.y ? in_var_COLOR.xyz.y : _1164.y, _1162.z ? in_var_COLOR.xyz.z : _1164.z);
        vec3 _268 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _1166 = isnan(_268);
        bvec3 _1167 = isnan(vec3(0.0));
        vec3 _1168 = max(_268, vec3(0.0));
        vec3 _1169 = vec3(_1166.x ? vec3(0.0).x : _1168.x, _1166.y ? vec3(0.0).y : _1168.y, _1166.z ? vec3(0.0).z : _1168.z);
        vec3 _270 = vec3(_1167.x ? _268.x : _1169.x, _1167.y ? _268.y : _1169.y, _1167.z ? _268.z : _1169.z) * 0.37000000476837158203125;
        bool _281;
        if (ViewParams.FogBulbCount <= 0)
        {
            _281 = ViewParams.FogDistanceFormula != 0;
        }
        else
        {
            _281 = true;
        }
        vec3 _523;
        SPIRV_CROSS_BRANCH
        if (_281)
        {
            bool _288;
            if (_258 >= 2u)
            {
                _288 = _258 == 11u;
            }
            else
            {
                _288 = true;
            }
            int _297;
            if ((in_var_TEXCOORD3 & 1024u) != 0u)
            {
                _297 = ((in_var_TEXCOORD3 & 2048u) != 0u) ? 3 : 2;
            }
            else
            {
                _297 = _288 ? 0 : 1;
            }
            vec4 _299;
            _299 = vec4(0.0);
            vec4 _300;
            for (int _302 = 0; _302 < ViewParams.FogBulbCount; _299 = _300, _302++)
            {
                int _307 = _302 * 2;
                int _310 = _307 + 1;
                float _387;
                if (ViewParams.FogBulbFormula == 1)
                {
                    float _386;
                    do
                    {
                        vec3 _355 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        vec3 _357 = ViewParams.FogBulbs[_307].xyz - ViewParams.FogEye;
                        float _358 = length(_355);
                        float _359 = length(_357);
                        float _360 = isnan(0.001000000047497451305389404296875) ? _359 : (isnan(_359) ? 0.001000000047497451305389404296875 : max(_359, 0.001000000047497451305389404296875));
                        vec3 _366;
                        if (_358 > _360)
                        {
                            _366 = _355 * (_360 / _358);
                        }
                        else
                        {
                            _366 = _355;
                        }
                        vec3 _367 = _366 - _357;
                        vec3 _370 = _357 / vec3(-_360);
                        float _371 = dot(_367, _370);
                        if (_371 < (-ViewParams.FogBulbs[_307].w))
                        {
                            _386 = 0.0;
                            break;
                        }
                        vec3 _379 = _367 - (_370 * (isnan(0.0) ? _371 : (isnan(_371) ? 0.0 : max(_371, 0.0))));
                        _386 = ViewParams.FogBulbs[_310].w * clamp(1.0 - (dot(_379, _379) / (ViewParams.FogBulbs[_307].w * ViewParams.FogBulbs[_307].w)), 0.0, 1.0);
                        break;
                    } while(false);
                    _387 = _386;
                }
                else
                {
                    float _347;
                    do
                    {
                        vec3 _323 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        float _324 = length(_323);
                        float _325 = isnan(0.001000000047497451305389404296875) ? _324 : (isnan(_324) ? 0.001000000047497451305389404296875 : max(_324, 0.001000000047497451305389404296875));
                        vec3 _327 = ViewParams.FogBulbs[_307].xyz - ViewParams.FogEye;
                        float _330 = dot(_327, _323 / vec3(_325));
                        float _336 = (ViewParams.FogBulbs[_307].w * ViewParams.FogBulbs[_307].w) - (dot(_327, _327) - (_330 * _330));
                        if (_336 <= 0.0)
                        {
                            _347 = 0.0;
                            break;
                        }
                        float _340 = sqrt(_336);
                        float _341 = _330 + _340;
                        float _343 = _330 - _340;
                        float _345 = (isnan(_325) ? _341 : (isnan(_341) ? _325 : min(_341, _325))) - (isnan(0.0) ? _343 : (isnan(_343) ? 0.0 : max(_343, 0.0)));
                        _347 = isnan(0.0) ? _345 : (isnan(_345) ? 0.0 : max(_345, 0.0));
                        break;
                    } while(false);
                    _387 = _347 * ViewParams.FogBulbs[_310].w;
                }
                _300 = _299 + (vec4(ViewParams.FogBulbs[_310].xyz, 1.0) * _387);
            }
            bool _395 = ViewParams.FogBulbFormula == 1;
            bool _400;
            if (_395)
            {
                _400 = _299.w > 1.0;
            }
            else
            {
                _400 = false;
            }
            vec4 _408;
            if (_400)
            {
                vec3 _406 = _299.xyz / vec3(_299.w);
                _408 = vec4(_406.x, _406.y, _406.z, _299.w);
            }
            else
            {
                _408 = _299;
            }
            vec4 _409 = clamp(_408, vec4(0.0), vec4(1.0));
            float _414;
            if (_395)
            {
                _414 = 0.0;
            }
            else
            {
                _414 = _409.w;
            }
            float _453;
            float _454;
            if (ViewParams.FogDistanceFormula != 0)
            {
                float _434;
                if (ViewParams.FogDistanceFormula <= 2)
                {
                    _434 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
                }
                else
                {
                    _434 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
                }
                float _440 = ViewParams.FogEnd - ViewParams.FogStart;
                float _443 = clamp((_434 - ViewParams.FogStart) / (isnan(1.0) ? _440 : (isnan(_440) ? 1.0 : max(_440, 1.0))), 0.0, 1.0);
                bool _444 = ViewParams.FogDistanceFormula == 1;
                float _451;
                if (_444)
                {
                    float _448 = (_443 * 2.0) - in_var_TEXCOORD5;
                    _451 = _414 + (isnan(0.0) ? _448 : (isnan(_448) ? 0.0 : max(_448, 0.0)));
                }
                else
                {
                    _451 = _414;
                }
                _453 = _444 ? 0.0 : _443;
                _454 = _451;
            }
            else
            {
                _453 = 0.0;
                _454 = _414;
            }
            float _460;
            if (_297 >= 2)
            {
                float _458 = _454 - 1.0;
                _460 = isnan(0.0) ? _458 : (isnan(_458) ? 0.0 : max(_458, 0.0));
            }
            else
            {
                _460 = _454;
            }
            vec3 _462 = _266 - vec3(_460);
            bvec3 _1216 = isnan(_462);
            bvec3 _1217 = isnan(vec3(0.0));
            vec3 _1218 = max(_462, vec3(0.0));
            vec3 _1219 = vec3(_1216.x ? vec3(0.0).x : _1218.x, _1216.y ? vec3(0.0).y : _1218.y, _1216.z ? vec3(0.0).z : _1218.z);
            vec3 _465 = (_264 * vec3(_1217.x ? _462.x : _1219.x, _1217.y ? _462.y : _1219.y, _1217.z ? _462.z : _1219.z)) + _270;
            bool _470;
            if (_297 != 1)
            {
                _470 = _297 == 3;
            }
            else
            {
                _470 = true;
            }
            vec3 _491;
            if (!_395)
            {
                bool _478;
                if (_297 != 0)
                {
                    _478 = _297 == 1;
                }
                else
                {
                    _478 = true;
                }
                bool _483;
                if (_470)
                {
                    _483 = ViewParams.FogBulbFormula == 3;
                }
                else
                {
                    _483 = false;
                }
                float _487;
                if (_483)
                {
                    _487 = dot(_465, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
                }
                else
                {
                    _487 = float(_478);
                }
                _491 = _465 + (_409.xyz * _487);
            }
            else
            {
                _491 = _465;
            }
            bool _492 = _297 == 0;
            bool _497;
            if (_470)
            {
                _497 = ViewParams.FogDistanceFormula == 4;
            }
            else
            {
                _497 = false;
            }
            float _501;
            if (_497)
            {
                _501 = dot(_491, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _501 = float(_492);
            }
            vec3 _506 = mix(_491, ViewParams.FogColor * _501, vec3(_453));
            bool _510;
            if (_395)
            {
                _510 = !_470;
            }
            else
            {
                _510 = false;
            }
            vec3 _522;
            if (_510)
            {
                vec3 _520;
                if (_492)
                {
                    _520 = _409.xyz;
                }
                else
                {
                    _520 = vec3(0.0);
                }
                _522 = (_506 * (1.0 - _409.w)) + _520;
            }
            else
            {
                _522 = _506;
            }
            _523 = _522;
        }
        else
        {
            _523 = (_264 * _266) + _270;
        }
        vec4 _528 = vec4(_523 * _244.w, _244.w);
        vec4 _597;
        if (_258 >= 2u)
        {
            vec4 _532 = _528;
            _532.w = 0.0;
            bool _539;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _539 = _258 != 2u;
            }
            else
            {
                _539 = false;
            }
            bool _543;
            if (_539)
            {
                _543 = _258 != 15u;
            }
            else
            {
                _543 = false;
            }
            vec4 _596;
            if (_543)
            {
                vec2 _548 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _549 = fwidth(_548);
                bvec2 _1221 = isnan(_549);
                bvec2 _1222 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _1223 = max(_549, vec2(9.9999997473787516355514526367188e-06));
                vec2 _1224 = vec2(_1221.x ? vec2(9.9999997473787516355514526367188e-06).x : _1223.x, _1221.y ? vec2(9.9999997473787516355514526367188e-06).y : _1223.y);
                vec2 _550 = vec2(_1222.x ? _549.x : _1224.x, _1222.y ? _549.y : _1224.y);
                vec2 _554 = (smoothstep(-_550, _550, _548) * 2.0) - vec2(1.0);
                float _558 = (0.5 * _554.x) * _554.y;
                float _559 = _558 + 0.5;
                vec4 _560 = _532;
                _560.w = _244.w;
                vec4 _595;
                switch (_258)
                {
                    case 5u:
                    {
                        vec3 _591 = _560.xyz * (1.0 - (_559 * 0.5));
                        vec4 _592 = vec4(_591.x, _591.y, _591.z, _560.w);
                        _592.w = _559 * 0.800000011920928955078125;
                        _595 = _592;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _583 = abs(vec3(_559) - _560.xyz);
                        vec4 _584 = vec4(_583.x, _583.y, _583.z, _560.w);
                        _584.w = (0.5 - _558) * 0.5;
                        _595 = _584;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _576 = _560.xyz * (1.0 - (_559 * 0.300000011920928955078125));
                        vec4 _577 = vec4(_576.x, _576.y, _576.z, _560.w);
                        _577.w = _559 * 0.800000011920928955078125;
                        _595 = _577;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _569 = _560.xyz * (1.0 - (_559 * 0.20000000298023223876953125));
                        vec4 _570 = vec4(_569.x, _569.y, _569.z, _560.w);
                        _570.w = _559 * 0.5;
                        _595 = _570;
                        break;
                    }
                    default:
                    {
                        _595 = _560;
                        break;
                    }
                }
                _596 = _595;
            }
            else
            {
                _596 = _532;
            }
            _597 = _596;
        }
        else
        {
            _597 = _528;
        }
        _642 = _597;
    }
    bool _644 = (in_var_TEXCOORD3 & 128u) != 0u;
    bool _646 = (in_var_TEXCOORD3 & 1024u) != 0u;
    vec4 _655;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _653 = clamp(_642.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _655 = vec4(_653.x, _653.y, _653.z, _642.w);
    }
    else
    {
        _655 = _642;
    }
    vec4 _909;
    vec3 _910;
    if (_644)
    {
        vec4 _908;
        if (_646)
        {
            vec3 _681 = _246.xyz;
            bool _690;
            if (ViewParams.FogBulbCount <= 0)
            {
                _690 = ViewParams.FogDistanceFormula != 0;
            }
            else
            {
                _690 = true;
            }
            vec3 _874;
            SPIRV_CROSS_BRANCH
            if (_690)
            {
                vec4 _694;
                _694 = vec4(0.0);
                vec4 _695;
                for (int _697 = 0; _697 < ViewParams.FogBulbCount; _694 = _695, _697++)
                {
                    int _702 = _697 * 2;
                    int _705 = _702 + 1;
                    float _782;
                    if (ViewParams.FogBulbFormula == 1)
                    {
                        float _781;
                        do
                        {
                            vec3 _750 = in_var_TEXCOORD2 - ViewParams.FogEye;
                            vec3 _752 = ViewParams.FogBulbs[_702].xyz - ViewParams.FogEye;
                            float _753 = length(_750);
                            float _754 = length(_752);
                            float _755 = isnan(0.001000000047497451305389404296875) ? _754 : (isnan(_754) ? 0.001000000047497451305389404296875 : max(_754, 0.001000000047497451305389404296875));
                            vec3 _761;
                            if (_753 > _755)
                            {
                                _761 = _750 * (_755 / _753);
                            }
                            else
                            {
                                _761 = _750;
                            }
                            vec3 _762 = _761 - _752;
                            vec3 _765 = _752 / vec3(-_755);
                            float _766 = dot(_762, _765);
                            if (_766 < (-ViewParams.FogBulbs[_702].w))
                            {
                                _781 = 0.0;
                                break;
                            }
                            vec3 _774 = _762 - (_765 * (isnan(0.0) ? _766 : (isnan(_766) ? 0.0 : max(_766, 0.0))));
                            _781 = ViewParams.FogBulbs[_705].w * clamp(1.0 - (dot(_774, _774) / (ViewParams.FogBulbs[_702].w * ViewParams.FogBulbs[_702].w)), 0.0, 1.0);
                            break;
                        } while(false);
                        _782 = _781;
                    }
                    else
                    {
                        float _742;
                        do
                        {
                            vec3 _718 = in_var_TEXCOORD2 - ViewParams.FogEye;
                            float _719 = length(_718);
                            float _720 = isnan(0.001000000047497451305389404296875) ? _719 : (isnan(_719) ? 0.001000000047497451305389404296875 : max(_719, 0.001000000047497451305389404296875));
                            vec3 _722 = ViewParams.FogBulbs[_702].xyz - ViewParams.FogEye;
                            float _725 = dot(_722, _718 / vec3(_720));
                            float _731 = (ViewParams.FogBulbs[_702].w * ViewParams.FogBulbs[_702].w) - (dot(_722, _722) - (_725 * _725));
                            if (_731 <= 0.0)
                            {
                                _742 = 0.0;
                                break;
                            }
                            float _735 = sqrt(_731);
                            float _736 = _725 + _735;
                            float _738 = _725 - _735;
                            float _740 = (isnan(_720) ? _736 : (isnan(_736) ? _720 : min(_736, _720))) - (isnan(0.0) ? _738 : (isnan(_738) ? 0.0 : max(_738, 0.0)));
                            _742 = isnan(0.0) ? _740 : (isnan(_740) ? 0.0 : max(_740, 0.0));
                            break;
                        } while(false);
                        _782 = _742 * ViewParams.FogBulbs[_705].w;
                    }
                    _695 = _694 + (vec4(ViewParams.FogBulbs[_705].xyz, 1.0) * _782);
                }
                bool _790 = ViewParams.FogBulbFormula == 1;
                bool _795;
                if (_790)
                {
                    _795 = _694.w > 1.0;
                }
                else
                {
                    _795 = false;
                }
                vec4 _803;
                if (_795)
                {
                    vec3 _801 = _694.xyz / vec3(_694.w);
                    _803 = vec4(_801.x, _801.y, _801.z, _694.w);
                }
                else
                {
                    _803 = _694;
                }
                vec4 _804 = clamp(_803, vec4(0.0), vec4(1.0));
                float _809;
                if (_790)
                {
                    _809 = 0.0;
                }
                else
                {
                    _809 = _804.w;
                }
                float _848;
                float _849;
                if (ViewParams.FogDistanceFormula != 0)
                {
                    float _829;
                    if (ViewParams.FogDistanceFormula <= 2)
                    {
                        _829 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
                    }
                    else
                    {
                        _829 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
                    }
                    float _835 = ViewParams.FogEnd - ViewParams.FogStart;
                    float _838 = clamp((_829 - ViewParams.FogStart) / (isnan(1.0) ? _835 : (isnan(_835) ? 1.0 : max(_835, 1.0))), 0.0, 1.0);
                    bool _839 = ViewParams.FogDistanceFormula == 1;
                    float _846;
                    if (_839)
                    {
                        float _843 = (_838 * 2.0) - in_var_TEXCOORD5;
                        _846 = _809 + (isnan(0.0) ? _843 : (isnan(_843) ? 0.0 : max(_843, 0.0)));
                    }
                    else
                    {
                        _846 = _809;
                    }
                    _848 = _839 ? 0.0 : _838;
                    _849 = _846;
                }
                else
                {
                    _848 = 0.0;
                    _849 = _809;
                }
                vec3 _851 = vec3(1.0) - vec3(_849);
                bvec3 _1266 = isnan(_851);
                bvec3 _1267 = isnan(vec3(0.0));
                vec3 _1268 = max(_851, vec3(0.0));
                vec3 _1269 = vec3(_1266.x ? vec3(0.0).x : _1268.x, _1266.y ? vec3(0.0).y : _1268.y, _1266.z ? vec3(0.0).z : _1268.z);
                vec3 _853 = _681 * vec3(_1267.x ? _851.x : _1269.x, _1267.y ? _851.y : _1269.y, _1267.z ? _851.z : _1269.z);
                vec3 _860;
                if (!_790)
                {
                    _860 = _853 + (_804.xyz * 1.0);
                }
                else
                {
                    _860 = _853;
                }
                vec3 _865 = mix(_860, ViewParams.FogColor * 1.0, vec3(_848));
                vec3 _873;
                if (_790)
                {
                    _873 = (_865 * (1.0 - _804.w)) + _804.xyz;
                }
                else
                {
                    _873 = _865;
                }
                _874 = _873;
            }
            else
            {
                _874 = _681;
            }
            vec3 _876 = _874 * _244.w;
            vec3 _878 = (ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _244.w;
            vec3 _882 = clamp(_876 + _655.xyz, vec3(0.0), vec3(1.0)) + _878;
            float _883 = _882.x;
            float _884 = _882.y;
            float _885 = isnan(_884) ? _883 : (isnan(_883) ? _884 : max(_883, _884));
            float _886 = _882.z;
            float _888 = (isnan(_886) ? _885 : (isnan(_885) ? _886 : max(_885, _886))) - 1.0;
            vec3 _894 = clamp(_876, vec3(0.0), vec3(1.0)) + _878;
            float _895 = _894.x;
            float _896 = _894.y;
            float _897 = isnan(_896) ? _895 : (isnan(_895) ? _896 : max(_895, _896));
            float _898 = _894.z;
            float _900 = (isnan(_898) ? _897 : (isnan(_897) ? _898 : max(_897, _898))) - 1.0;
            vec3 _905 = clamp(_882 - vec3(isnan(0.0) ? _888 : (isnan(_888) ? 0.0 : max(_888, 0.0))), vec3(0.0), vec3(1.0)) - clamp(_894 - vec3(isnan(0.0) ? _900 : (isnan(_900) ? 0.0 : max(_900, 0.0))), vec3(0.0), vec3(1.0));
            bvec3 _1301 = isnan(_905);
            bvec3 _1302 = isnan(vec3(0.0));
            vec3 _1303 = max(_905, vec3(0.0));
            vec3 _1304 = vec3(_1301.x ? vec3(0.0).x : _1303.x, _1301.y ? vec3(0.0).y : _1303.y, _1301.z ? vec3(0.0).z : _1303.z);
            vec3 _906 = vec3(_1302.x ? _905.x : _1304.x, _1302.y ? _905.y : _1304.y, _1302.z ? _905.z : _1304.z);
            _908 = vec4(_906.x, _906.y, _906.z, _655.w);
        }
        else
        {
            vec3 _669 = clamp(_655.xyz, vec3(0.0), vec3(1.0)) + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _655.w);
            float _670 = _669.x;
            float _671 = _669.y;
            float _672 = isnan(_671) ? _670 : (isnan(_670) ? _671 : max(_670, _671));
            float _673 = _669.z;
            float _675 = (isnan(_673) ? _672 : (isnan(_672) ? _673 : max(_672, _673))) - 1.0;
            vec3 _679 = clamp(_669 - vec3(isnan(0.0) ? _675 : (isnan(_675) ? 0.0 : max(_675, 0.0))), vec3(0.0), vec3(1.0));
            _908 = vec4(_679.x, _679.y, _679.z, _655.w);
        }
        _909 = _908;
        _910 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _909 = _655;
        _910 = vec3(0.0);
    }
    vec4 _971;
    if ((!_249) ? _644 : true)
    {
        float _919 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _922 = dFdx(in_var_TEXCOORD1.x);
        float _923 = dFdy(in_var_TEXCOORD1.x);
        float _928 = dFdx(in_var_TEXCOORD1.y);
        float _929 = dFdy(in_var_TEXCOORD1.y);
        float _932 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _933 = dFdx(_932);
        float _934 = dFdy(_932);
        float _937 = _156.x;
        float _938 = 1.0 - _937;
        float _940 = _156.y;
        float _941 = 1.0 - _940;
        float _944 = abs(_932 + 1.0);
        float _945 = abs(_932);
        float _948 = ((isnan(_938) ? _937 : (isnan(_937) ? _938 : min(_937, _938))) / length(vec2(_922, _923))) - _919;
        float _950 = ((isnan(_941) ? _940 : (isnan(_940) ? _941 : min(_940, _941))) / length(vec2(_928, _929))) - _919;
        float _952 = ((isnan(_945) ? _944 : (isnan(_944) ? _945 : min(_944, _945))) / length(vec2(_933, _934))) - _919;
        float _953 = isnan(_950) ? _948 : (isnan(_948) ? _950 : min(_948, _950));
        float _955 = clamp(isnan(_952) ? _953 : (isnan(_953) ? _952 : min(_953, _952)), 0.0, 1.0);
        bvec3 _956 = bvec3(_646);
        vec3 _960 = mix(vec3(_956.x ? vec3(0.0).x : _910.x, _956.y ? vec3(0.0).y : _910.y, _956.z ? vec3(0.0).z : _910.z), _909.xyz, vec3(_955));
        vec4 _961 = vec4(_960.x, _960.y, _960.z, _909.w);
        float _969;
        if (_646)
        {
            _969 = 0.0;
        }
        else
        {
            _969 = 1.0 - ((1.0 - _909.w) * _955);
        }
        _961.w = _969;
        _971 = _961;
    }
    else
    {
        _971 = _909;
    }
    vec4 _974 = _971 * ViewParams.RoomAlpha;
    vec3 _975 = _974.xyz;
    vec3 _1035;
    do
    {
        int _981 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_981 == 0)
        {
            _1035 = _975;
            break;
        }
        float _988 = length(ViewParams.DofDirectionDistance.xyz);
        if (_988 <= 9.9999997473787516355514526367188e-05)
        {
            _1035 = _975;
            break;
        }
        vec3 _993 = ViewParams.DofDirectionDistance.xyz / vec3(_988);
        float _1002 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_993 * ViewParams.DofDirectionDistance.w)), _993);
        float _1020;
        if (_981 == 2)
        {
            if (_1002 >= 0.0)
            {
                _1035 = _975;
                break;
            }
            _1020 = -_1002;
        }
        else
        {
            float _1015;
            if (_981 == 3)
            {
                if (_1002 <= 0.0)
                {
                    _1035 = _975;
                    break;
                }
                _1015 = _1002;
            }
            else
            {
                _1015 = abs(_1002);
            }
            _1020 = _1015;
        }
        float _1025 = clamp(_1020 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_1025 <= 0.0)
        {
            _1035 = _975;
            break;
        }
        _1035 = _975 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_1025));
        break;
    } while(false);
    vec4 _1140;
    vec3 _1141;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _1140 = vec4(_1035.x, _1035.y, _1035.z, _974.w);
            _1141 = _1035.xyz;
            break;
        }
        vec2 _1051 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _1052 = ViewParams.BrushShape == 1;
        float _1062;
        if (_1052)
        {
            _1062 = length(_1051);
        }
        else
        {
            float _1057 = abs(_1051.x);
            float _1059 = abs(_1051.y);
            _1062 = isnan(_1059) ? _1057 : (isnan(_1057) ? _1059 : max(_1057, _1059));
        }
        float _1067 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _1068 = 2048.0 * _1067;
        float _1069 = fwidth(_1062);
        float _1074 = step(_1062, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _1088 = _974.w;
        float _1089 = isnan(_1074) ? _1088 : (isnan(_1088) ? _1074 : max(_1088, _1074));
        float _1094 = clamp(1.0 - ((abs(_1062 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _1069 : (isnan(_1069) ? 0.001000000047497451305389404296875 : max(_1069, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _1068 : (isnan(_1068) ? 0.001000000047497451305389404296875 : max(_1068, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _1096 = mix(mix(_1035.xyz, clamp(((_1035.xyz + ViewParams.BrushColor.xyz) - ((_1035.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_1035.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_1074)), vec3(1.0), vec3(_1094));
        float _1097 = isnan(_1094) ? _1089 : (isnan(_1089) ? _1094 : max(_1089, _1094));
        vec4 _1098;
        _1098.w = _1097;
        vec4 _1138;
        vec3 _1139;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _1104 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _1105 = sin(_1104);
            float _1106 = cos(_1104);
            float _1108 = dot(_1051, vec2(_1105, _1106));
            float _1112 = abs(dot(_1051, vec2(-_1106, _1105)));
            float _1113 = fwidth(_1112);
            float _1123;
            if (_1052)
            {
                _1123 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _1119 = abs(_1105);
                float _1120 = abs(_1106);
                _1123 = ViewParams.BrushCenter.w / (isnan(_1120) ? _1119 : (isnan(_1119) ? _1120 : max(_1119, _1120)));
            }
            float _1128 = _1067 * 1433.5999755859375;
            float _1133 = clamp(1.0 - ((_1112 / (isnan(0.001000000047497451305389404296875) ? _1113 : (isnan(_1113) ? 0.001000000047497451305389404296875 : max(_1113, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _1128 : (isnan(_1128) ? 0.001000000047497451305389404296875 : max(_1128, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _1108) * step(_1108, isnan(1024.0) ? _1123 : (isnan(_1123) ? 1024.0 : max(_1123, 1024.0))));
            vec4 _1137;
            _1137.w = isnan(_1133) ? _1097 : (isnan(_1097) ? _1133 : max(_1097, _1133));
            _1138 = _1137;
            _1139 = mix(_1096, vec3(1.0), vec3(_1133));
        }
        else
        {
            _1138 = _1098;
            _1139 = _1096;
        }
        _1140 = _1138;
        _1141 = _1139;
        break;
    } while(false);
    if ((dot(vec4(_1141.x, _1141.y, _1141.z, _1140.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_1141.x, _1141.y, _1141.z, _1140.w);
}
