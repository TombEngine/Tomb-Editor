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
    vec4 _638;
    if (_247)
    {
        vec4 _608;
        if (ViewParams.LightingAndOutline.x >= 0.5)
        {
            _608 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_215, float(in_var_TEXCOORD3 & 63u)), 0.0) * vec4(_227, _227, _227, 1.0);
        }
        else
        {
            _608 = vec4(_244.x, _244.y, _244.z, _242.w);
        }
        vec4 _637;
        if ((in_var_TEXCOORD3 & 512u) != 0u)
        {
            _637 = vec4(0.0);
        }
        else
        {
            float _617 = step(0.5, in_var_COLOR.w);
            vec3 _622 = clamp(in_var_COLOR.xyz + _608.xyz, vec3(0.0), vec3(1.0));
            vec3 _624 = clamp(in_var_COLOR.xyz - _608.xyz, vec3(0.0), vec3(1.0));
            bvec3 _626 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
            _637 = vec4(mix(_608.xyz * in_var_COLOR.xyz, vec3(_626.x ? _624.x : _622.x, _626.y ? _624.y : _622.y, _626.z ? _624.z : _622.z), vec3(_617)), mix(_608.w, 1.0, _617));
        }
        _638 = _637;
    }
    else
    {
        uint _256 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        vec3 _262;
        if (_256 == 15u)
        {
            _262 = vec3(1.0);
        }
        else
        {
            _262 = _244.xyz;
        }
        bvec3 _1155 = isnan(in_var_COLOR.xyz);
        bvec3 _1156 = isnan(vec3(1.0));
        vec3 _1157 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _1158 = vec3(_1155.x ? vec3(1.0).x : _1157.x, _1155.y ? vec3(1.0).y : _1157.y, _1155.z ? vec3(1.0).z : _1157.z);
        vec3 _264 = vec3(_1156.x ? in_var_COLOR.xyz.x : _1158.x, _1156.y ? in_var_COLOR.xyz.y : _1158.y, _1156.z ? in_var_COLOR.xyz.z : _1158.z);
        vec3 _266 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _1160 = isnan(_266);
        bvec3 _1161 = isnan(vec3(0.0));
        vec3 _1162 = max(_266, vec3(0.0));
        vec3 _1163 = vec3(_1160.x ? vec3(0.0).x : _1162.x, _1160.y ? vec3(0.0).y : _1162.y, _1160.z ? vec3(0.0).z : _1162.z);
        vec3 _268 = vec3(_1161.x ? _266.x : _1163.x, _1161.y ? _266.y : _1163.y, _1161.z ? _266.z : _1163.z) * 0.37000000476837158203125;
        bool _279;
        if (ViewParams.FogBulbCount <= 0)
        {
            _279 = ViewParams.FogDistanceFormula != 0;
        }
        else
        {
            _279 = true;
        }
        vec3 _519;
        SPIRV_CROSS_BRANCH
        if (_279)
        {
            bool _286;
            if (_256 >= 2u)
            {
                _286 = _256 == 11u;
            }
            else
            {
                _286 = true;
            }
            int _295;
            if ((in_var_TEXCOORD3 & 1024u) != 0u)
            {
                _295 = ((in_var_TEXCOORD3 & 2048u) != 0u) ? 3 : 2;
            }
            else
            {
                _295 = _286 ? 0 : 1;
            }
            vec4 _297;
            _297 = vec4(0.0);
            vec4 _298;
            for (int _300 = 0; _300 < ViewParams.FogBulbCount; _297 = _298, _300++)
            {
                int _305 = _300 * 2;
                int _308 = _305 + 1;
                float _385;
                if (ViewParams.FogBulbFormula == 1)
                {
                    float _384;
                    do
                    {
                        vec3 _353 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        vec3 _355 = ViewParams.FogBulbs[_305].xyz - ViewParams.FogEye;
                        float _356 = length(_353);
                        float _357 = length(_355);
                        float _358 = isnan(0.001000000047497451305389404296875) ? _357 : (isnan(_357) ? 0.001000000047497451305389404296875 : max(_357, 0.001000000047497451305389404296875));
                        vec3 _364;
                        if (_356 > _358)
                        {
                            _364 = _353 * (_358 / _356);
                        }
                        else
                        {
                            _364 = _353;
                        }
                        vec3 _365 = _364 - _355;
                        vec3 _368 = _355 / vec3(-_358);
                        float _369 = dot(_365, _368);
                        if (_369 < (-ViewParams.FogBulbs[_305].w))
                        {
                            _384 = 0.0;
                            break;
                        }
                        vec3 _377 = _365 - (_368 * (isnan(0.0) ? _369 : (isnan(_369) ? 0.0 : max(_369, 0.0))));
                        _384 = ViewParams.FogBulbs[_308].w * clamp(1.0 - (dot(_377, _377) / (ViewParams.FogBulbs[_305].w * ViewParams.FogBulbs[_305].w)), 0.0, 1.0);
                        break;
                    } while(false);
                    _385 = _384;
                }
                else
                {
                    float _345;
                    do
                    {
                        vec3 _321 = in_var_TEXCOORD2 - ViewParams.FogEye;
                        float _322 = length(_321);
                        float _323 = isnan(0.001000000047497451305389404296875) ? _322 : (isnan(_322) ? 0.001000000047497451305389404296875 : max(_322, 0.001000000047497451305389404296875));
                        vec3 _325 = ViewParams.FogBulbs[_305].xyz - ViewParams.FogEye;
                        float _328 = dot(_325, _321 / vec3(_323));
                        float _334 = (ViewParams.FogBulbs[_305].w * ViewParams.FogBulbs[_305].w) - (dot(_325, _325) - (_328 * _328));
                        if (_334 <= 0.0)
                        {
                            _345 = 0.0;
                            break;
                        }
                        float _338 = sqrt(_334);
                        float _339 = _328 + _338;
                        float _341 = _328 - _338;
                        float _343 = (isnan(_323) ? _339 : (isnan(_339) ? _323 : min(_339, _323))) - (isnan(0.0) ? _341 : (isnan(_341) ? 0.0 : max(_341, 0.0)));
                        _345 = isnan(0.0) ? _343 : (isnan(_343) ? 0.0 : max(_343, 0.0));
                        break;
                    } while(false);
                    _385 = _345 * ViewParams.FogBulbs[_308].w;
                }
                _298 = _297 + (vec4(ViewParams.FogBulbs[_308].xyz, 1.0) * _385);
            }
            bool _393 = ViewParams.FogBulbFormula == 1;
            bool _398;
            if (_393)
            {
                _398 = _297.w > 1.0;
            }
            else
            {
                _398 = false;
            }
            vec4 _406;
            if (_398)
            {
                vec3 _404 = _297.xyz / vec3(_297.w);
                _406 = vec4(_404.x, _404.y, _404.z, _297.w);
            }
            else
            {
                _406 = _297;
            }
            vec4 _407 = clamp(_406, vec4(0.0), vec4(1.0));
            float _412;
            if (_393)
            {
                _412 = 0.0;
            }
            else
            {
                _412 = _407.w;
            }
            float _449;
            float _450;
            if (ViewParams.FogDistanceFormula != 0)
            {
                float _432;
                if (ViewParams.FogDistanceFormula <= 2)
                {
                    _432 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
                }
                else
                {
                    _432 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
                }
                float _438 = ViewParams.FogEnd - ViewParams.FogStart;
                float _441 = clamp((_432 - ViewParams.FogStart) / (isnan(1.0) ? _438 : (isnan(_438) ? 1.0 : max(_438, 1.0))), 0.0, 1.0);
                bool _442 = ViewParams.FogDistanceFormula == 1;
                float _447;
                if (_442)
                {
                    _447 = _412 + (_441 * 2.0);
                }
                else
                {
                    _447 = _412;
                }
                _449 = _442 ? 0.0 : _441;
                _450 = _447;
            }
            else
            {
                _449 = 0.0;
                _450 = _412;
            }
            float _456;
            if (_295 >= 2)
            {
                float _454 = _450 - 1.0;
                _456 = isnan(0.0) ? _454 : (isnan(_454) ? 0.0 : max(_454, 0.0));
            }
            else
            {
                _456 = _450;
            }
            vec3 _458 = _264 - vec3(_456);
            bvec3 _1205 = isnan(_458);
            bvec3 _1206 = isnan(vec3(0.0));
            vec3 _1207 = max(_458, vec3(0.0));
            vec3 _1208 = vec3(_1205.x ? vec3(0.0).x : _1207.x, _1205.y ? vec3(0.0).y : _1207.y, _1205.z ? vec3(0.0).z : _1207.z);
            vec3 _461 = (_262 * vec3(_1206.x ? _458.x : _1208.x, _1206.y ? _458.y : _1208.y, _1206.z ? _458.z : _1208.z)) + _268;
            bool _466;
            if (_295 != 1)
            {
                _466 = _295 == 3;
            }
            else
            {
                _466 = true;
            }
            vec3 _487;
            if (!_393)
            {
                bool _474;
                if (_295 != 0)
                {
                    _474 = _295 == 1;
                }
                else
                {
                    _474 = true;
                }
                bool _479;
                if (_466)
                {
                    _479 = ViewParams.FogBulbFormula == 3;
                }
                else
                {
                    _479 = false;
                }
                float _483;
                if (_479)
                {
                    _483 = dot(_461, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
                }
                else
                {
                    _483 = float(_474);
                }
                _487 = _461 + (_407.xyz * _483);
            }
            else
            {
                _487 = _461;
            }
            bool _488 = _295 == 0;
            bool _493;
            if (_466)
            {
                _493 = ViewParams.FogDistanceFormula == 4;
            }
            else
            {
                _493 = false;
            }
            float _497;
            if (_493)
            {
                _497 = dot(_487, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _497 = float(_488);
            }
            vec3 _502 = mix(_487, ViewParams.FogColor * _497, vec3(_449));
            bool _506;
            if (_393)
            {
                _506 = !_466;
            }
            else
            {
                _506 = false;
            }
            vec3 _518;
            if (_506)
            {
                vec3 _516;
                if (_488)
                {
                    _516 = _407.xyz;
                }
                else
                {
                    _516 = vec3(0.0);
                }
                _518 = (_502 * (1.0 - _407.w)) + _516;
            }
            else
            {
                _518 = _502;
            }
            _519 = _518;
        }
        else
        {
            _519 = (_262 * _264) + _268;
        }
        vec4 _524 = vec4(_519 * _242.w, _242.w);
        vec4 _593;
        if (_256 >= 2u)
        {
            vec4 _528 = _524;
            _528.w = 0.0;
            bool _535;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _535 = _256 != 2u;
            }
            else
            {
                _535 = false;
            }
            bool _539;
            if (_535)
            {
                _539 = _256 != 15u;
            }
            else
            {
                _539 = false;
            }
            vec4 _592;
            if (_539)
            {
                vec2 _544 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _545 = fwidth(_544);
                bvec2 _1210 = isnan(_545);
                bvec2 _1211 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _1212 = max(_545, vec2(9.9999997473787516355514526367188e-06));
                vec2 _1213 = vec2(_1210.x ? vec2(9.9999997473787516355514526367188e-06).x : _1212.x, _1210.y ? vec2(9.9999997473787516355514526367188e-06).y : _1212.y);
                vec2 _546 = vec2(_1211.x ? _545.x : _1213.x, _1211.y ? _545.y : _1213.y);
                vec2 _550 = (smoothstep(-_546, _546, _544) * 2.0) - vec2(1.0);
                float _554 = (0.5 * _550.x) * _550.y;
                float _555 = _554 + 0.5;
                vec4 _556 = _528;
                _556.w = _242.w;
                vec4 _591;
                switch (_256)
                {
                    case 5u:
                    {
                        vec3 _587 = _556.xyz * (1.0 - (_555 * 0.5));
                        vec4 _588 = vec4(_587.x, _587.y, _587.z, _556.w);
                        _588.w = _555 * 0.800000011920928955078125;
                        _591 = _588;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _579 = abs(vec3(_555) - _556.xyz);
                        vec4 _580 = vec4(_579.x, _579.y, _579.z, _556.w);
                        _580.w = (0.5 - _554) * 0.5;
                        _591 = _580;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _572 = _556.xyz * (1.0 - (_555 * 0.300000011920928955078125));
                        vec4 _573 = vec4(_572.x, _572.y, _572.z, _556.w);
                        _573.w = _555 * 0.800000011920928955078125;
                        _591 = _573;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _565 = _556.xyz * (1.0 - (_555 * 0.20000000298023223876953125));
                        vec4 _566 = vec4(_565.x, _565.y, _565.z, _556.w);
                        _566.w = _555 * 0.5;
                        _591 = _566;
                        break;
                    }
                    default:
                    {
                        _591 = _556;
                        break;
                    }
                }
                _592 = _591;
            }
            else
            {
                _592 = _528;
            }
            _593 = _592;
        }
        else
        {
            _593 = _524;
        }
        _638 = _593;
    }
    bool _640 = (in_var_TEXCOORD3 & 128u) != 0u;
    bool _642 = (in_var_TEXCOORD3 & 1024u) != 0u;
    vec4 _651;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _649 = clamp(_638.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _651 = vec4(_649.x, _649.y, _649.z, _638.w);
    }
    else
    {
        _651 = _638;
    }
    vec4 _903;
    vec3 _904;
    if (_640)
    {
        vec4 _902;
        if (_642)
        {
            vec3 _677 = _244.xyz;
            bool _686;
            if (ViewParams.FogBulbCount <= 0)
            {
                _686 = ViewParams.FogDistanceFormula != 0;
            }
            else
            {
                _686 = true;
            }
            vec3 _868;
            SPIRV_CROSS_BRANCH
            if (_686)
            {
                vec4 _690;
                _690 = vec4(0.0);
                vec4 _691;
                for (int _693 = 0; _693 < ViewParams.FogBulbCount; _690 = _691, _693++)
                {
                    int _698 = _693 * 2;
                    int _701 = _698 + 1;
                    float _778;
                    if (ViewParams.FogBulbFormula == 1)
                    {
                        float _777;
                        do
                        {
                            vec3 _746 = in_var_TEXCOORD2 - ViewParams.FogEye;
                            vec3 _748 = ViewParams.FogBulbs[_698].xyz - ViewParams.FogEye;
                            float _749 = length(_746);
                            float _750 = length(_748);
                            float _751 = isnan(0.001000000047497451305389404296875) ? _750 : (isnan(_750) ? 0.001000000047497451305389404296875 : max(_750, 0.001000000047497451305389404296875));
                            vec3 _757;
                            if (_749 > _751)
                            {
                                _757 = _746 * (_751 / _749);
                            }
                            else
                            {
                                _757 = _746;
                            }
                            vec3 _758 = _757 - _748;
                            vec3 _761 = _748 / vec3(-_751);
                            float _762 = dot(_758, _761);
                            if (_762 < (-ViewParams.FogBulbs[_698].w))
                            {
                                _777 = 0.0;
                                break;
                            }
                            vec3 _770 = _758 - (_761 * (isnan(0.0) ? _762 : (isnan(_762) ? 0.0 : max(_762, 0.0))));
                            _777 = ViewParams.FogBulbs[_701].w * clamp(1.0 - (dot(_770, _770) / (ViewParams.FogBulbs[_698].w * ViewParams.FogBulbs[_698].w)), 0.0, 1.0);
                            break;
                        } while(false);
                        _778 = _777;
                    }
                    else
                    {
                        float _738;
                        do
                        {
                            vec3 _714 = in_var_TEXCOORD2 - ViewParams.FogEye;
                            float _715 = length(_714);
                            float _716 = isnan(0.001000000047497451305389404296875) ? _715 : (isnan(_715) ? 0.001000000047497451305389404296875 : max(_715, 0.001000000047497451305389404296875));
                            vec3 _718 = ViewParams.FogBulbs[_698].xyz - ViewParams.FogEye;
                            float _721 = dot(_718, _714 / vec3(_716));
                            float _727 = (ViewParams.FogBulbs[_698].w * ViewParams.FogBulbs[_698].w) - (dot(_718, _718) - (_721 * _721));
                            if (_727 <= 0.0)
                            {
                                _738 = 0.0;
                                break;
                            }
                            float _731 = sqrt(_727);
                            float _732 = _721 + _731;
                            float _734 = _721 - _731;
                            float _736 = (isnan(_716) ? _732 : (isnan(_732) ? _716 : min(_732, _716))) - (isnan(0.0) ? _734 : (isnan(_734) ? 0.0 : max(_734, 0.0)));
                            _738 = isnan(0.0) ? _736 : (isnan(_736) ? 0.0 : max(_736, 0.0));
                            break;
                        } while(false);
                        _778 = _738 * ViewParams.FogBulbs[_701].w;
                    }
                    _691 = _690 + (vec4(ViewParams.FogBulbs[_701].xyz, 1.0) * _778);
                }
                bool _786 = ViewParams.FogBulbFormula == 1;
                bool _791;
                if (_786)
                {
                    _791 = _690.w > 1.0;
                }
                else
                {
                    _791 = false;
                }
                vec4 _799;
                if (_791)
                {
                    vec3 _797 = _690.xyz / vec3(_690.w);
                    _799 = vec4(_797.x, _797.y, _797.z, _690.w);
                }
                else
                {
                    _799 = _690;
                }
                vec4 _800 = clamp(_799, vec4(0.0), vec4(1.0));
                float _805;
                if (_786)
                {
                    _805 = 0.0;
                }
                else
                {
                    _805 = _800.w;
                }
                float _842;
                float _843;
                if (ViewParams.FogDistanceFormula != 0)
                {
                    float _825;
                    if (ViewParams.FogDistanceFormula <= 2)
                    {
                        _825 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
                    }
                    else
                    {
                        _825 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
                    }
                    float _831 = ViewParams.FogEnd - ViewParams.FogStart;
                    float _834 = clamp((_825 - ViewParams.FogStart) / (isnan(1.0) ? _831 : (isnan(_831) ? 1.0 : max(_831, 1.0))), 0.0, 1.0);
                    bool _835 = ViewParams.FogDistanceFormula == 1;
                    float _840;
                    if (_835)
                    {
                        _840 = _805 + (_834 * 2.0);
                    }
                    else
                    {
                        _840 = _805;
                    }
                    _842 = _835 ? 0.0 : _834;
                    _843 = _840;
                }
                else
                {
                    _842 = 0.0;
                    _843 = _805;
                }
                vec3 _845 = vec3(1.0) - vec3(_843);
                bvec3 _1250 = isnan(_845);
                bvec3 _1251 = isnan(vec3(0.0));
                vec3 _1252 = max(_845, vec3(0.0));
                vec3 _1253 = vec3(_1250.x ? vec3(0.0).x : _1252.x, _1250.y ? vec3(0.0).y : _1252.y, _1250.z ? vec3(0.0).z : _1252.z);
                vec3 _847 = _677 * vec3(_1251.x ? _845.x : _1253.x, _1251.y ? _845.y : _1253.y, _1251.z ? _845.z : _1253.z);
                vec3 _854;
                if (!_786)
                {
                    _854 = _847 + (_800.xyz * 1.0);
                }
                else
                {
                    _854 = _847;
                }
                vec3 _859 = mix(_854, ViewParams.FogColor * 1.0, vec3(_842));
                vec3 _867;
                if (_786)
                {
                    _867 = (_859 * (1.0 - _800.w)) + _800.xyz;
                }
                else
                {
                    _867 = _859;
                }
                _868 = _867;
            }
            else
            {
                _868 = _677;
            }
            vec3 _870 = _868 * _242.w;
            vec3 _872 = (ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _242.w;
            vec3 _876 = clamp(_870 + _651.xyz, vec3(0.0), vec3(1.0)) + _872;
            float _877 = _876.x;
            float _878 = _876.y;
            float _879 = isnan(_878) ? _877 : (isnan(_877) ? _878 : max(_877, _878));
            float _880 = _876.z;
            float _882 = (isnan(_880) ? _879 : (isnan(_879) ? _880 : max(_879, _880))) - 1.0;
            vec3 _888 = clamp(_870, vec3(0.0), vec3(1.0)) + _872;
            float _889 = _888.x;
            float _890 = _888.y;
            float _891 = isnan(_890) ? _889 : (isnan(_889) ? _890 : max(_889, _890));
            float _892 = _888.z;
            float _894 = (isnan(_892) ? _891 : (isnan(_891) ? _892 : max(_891, _892))) - 1.0;
            vec3 _899 = clamp(_876 - vec3(isnan(0.0) ? _882 : (isnan(_882) ? 0.0 : max(_882, 0.0))), vec3(0.0), vec3(1.0)) - clamp(_888 - vec3(isnan(0.0) ? _894 : (isnan(_894) ? 0.0 : max(_894, 0.0))), vec3(0.0), vec3(1.0));
            bvec3 _1285 = isnan(_899);
            bvec3 _1286 = isnan(vec3(0.0));
            vec3 _1287 = max(_899, vec3(0.0));
            vec3 _1288 = vec3(_1285.x ? vec3(0.0).x : _1287.x, _1285.y ? vec3(0.0).y : _1287.y, _1285.z ? vec3(0.0).z : _1287.z);
            vec3 _900 = vec3(_1286.x ? _899.x : _1288.x, _1286.y ? _899.y : _1288.y, _1286.z ? _899.z : _1288.z);
            _902 = vec4(_900.x, _900.y, _900.z, _651.w);
        }
        else
        {
            vec3 _665 = clamp(_651.xyz, vec3(0.0), vec3(1.0)) + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _651.w);
            float _666 = _665.x;
            float _667 = _665.y;
            float _668 = isnan(_667) ? _666 : (isnan(_666) ? _667 : max(_666, _667));
            float _669 = _665.z;
            float _671 = (isnan(_669) ? _668 : (isnan(_668) ? _669 : max(_668, _669))) - 1.0;
            vec3 _675 = clamp(_665 - vec3(isnan(0.0) ? _671 : (isnan(_671) ? 0.0 : max(_671, 0.0))), vec3(0.0), vec3(1.0));
            _902 = vec4(_675.x, _675.y, _675.z, _651.w);
        }
        _903 = _902;
        _904 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _903 = _651;
        _904 = vec3(0.0);
    }
    vec4 _965;
    if ((!_247) ? _640 : true)
    {
        float _913 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _916 = dFdx(in_var_TEXCOORD1.x);
        float _917 = dFdy(in_var_TEXCOORD1.x);
        float _922 = dFdx(in_var_TEXCOORD1.y);
        float _923 = dFdy(in_var_TEXCOORD1.y);
        float _926 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _927 = dFdx(_926);
        float _928 = dFdy(_926);
        float _931 = _154.x;
        float _932 = 1.0 - _931;
        float _934 = _154.y;
        float _935 = 1.0 - _934;
        float _938 = abs(_926 + 1.0);
        float _939 = abs(_926);
        float _942 = ((isnan(_932) ? _931 : (isnan(_931) ? _932 : min(_931, _932))) / length(vec2(_916, _917))) - _913;
        float _944 = ((isnan(_935) ? _934 : (isnan(_934) ? _935 : min(_934, _935))) / length(vec2(_922, _923))) - _913;
        float _946 = ((isnan(_939) ? _938 : (isnan(_938) ? _939 : min(_938, _939))) / length(vec2(_927, _928))) - _913;
        float _947 = isnan(_944) ? _942 : (isnan(_942) ? _944 : min(_942, _944));
        float _949 = clamp(isnan(_946) ? _947 : (isnan(_947) ? _946 : min(_947, _946)), 0.0, 1.0);
        bvec3 _950 = bvec3(_642);
        vec3 _954 = mix(vec3(_950.x ? vec3(0.0).x : _904.x, _950.y ? vec3(0.0).y : _904.y, _950.z ? vec3(0.0).z : _904.z), _903.xyz, vec3(_949));
        vec4 _955 = vec4(_954.x, _954.y, _954.z, _903.w);
        float _963;
        if (_642)
        {
            _963 = 0.0;
        }
        else
        {
            _963 = 1.0 - ((1.0 - _903.w) * _949);
        }
        _955.w = _963;
        _965 = _955;
    }
    else
    {
        _965 = _903;
    }
    vec4 _968 = _965 * ViewParams.RoomAlpha;
    vec3 _969 = _968.xyz;
    vec3 _1029;
    do
    {
        int _975 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_975 == 0)
        {
            _1029 = _969;
            break;
        }
        float _982 = length(ViewParams.DofDirectionDistance.xyz);
        if (_982 <= 9.9999997473787516355514526367188e-05)
        {
            _1029 = _969;
            break;
        }
        vec3 _987 = ViewParams.DofDirectionDistance.xyz / vec3(_982);
        float _996 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_987 * ViewParams.DofDirectionDistance.w)), _987);
        float _1014;
        if (_975 == 2)
        {
            if (_996 >= 0.0)
            {
                _1029 = _969;
                break;
            }
            _1014 = -_996;
        }
        else
        {
            float _1009;
            if (_975 == 3)
            {
                if (_996 <= 0.0)
                {
                    _1029 = _969;
                    break;
                }
                _1009 = _996;
            }
            else
            {
                _1009 = abs(_996);
            }
            _1014 = _1009;
        }
        float _1019 = clamp(_1014 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_1019 <= 0.0)
        {
            _1029 = _969;
            break;
        }
        _1029 = _969 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_1019));
        break;
    } while(false);
    vec4 _1134;
    vec3 _1135;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _1134 = vec4(_1029.x, _1029.y, _1029.z, _968.w);
            _1135 = _1029.xyz;
            break;
        }
        vec2 _1045 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _1046 = ViewParams.BrushShape == 1;
        float _1056;
        if (_1046)
        {
            _1056 = length(_1045);
        }
        else
        {
            float _1051 = abs(_1045.x);
            float _1053 = abs(_1045.y);
            _1056 = isnan(_1053) ? _1051 : (isnan(_1051) ? _1053 : max(_1051, _1053));
        }
        float _1061 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _1062 = 2048.0 * _1061;
        float _1063 = fwidth(_1056);
        float _1068 = step(_1056, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _1082 = _968.w;
        float _1083 = isnan(_1068) ? _1082 : (isnan(_1082) ? _1068 : max(_1082, _1068));
        float _1088 = clamp(1.0 - ((abs(_1056 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _1063 : (isnan(_1063) ? 0.001000000047497451305389404296875 : max(_1063, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _1062 : (isnan(_1062) ? 0.001000000047497451305389404296875 : max(_1062, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _1090 = mix(mix(_1029.xyz, clamp(((_1029.xyz + ViewParams.BrushColor.xyz) - ((_1029.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_1029.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_1068)), vec3(1.0), vec3(_1088));
        float _1091 = isnan(_1088) ? _1083 : (isnan(_1083) ? _1088 : max(_1083, _1088));
        vec4 _1092;
        _1092.w = _1091;
        vec4 _1132;
        vec3 _1133;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _1098 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _1099 = sin(_1098);
            float _1100 = cos(_1098);
            float _1102 = dot(_1045, vec2(_1099, _1100));
            float _1106 = abs(dot(_1045, vec2(-_1100, _1099)));
            float _1107 = fwidth(_1106);
            float _1117;
            if (_1046)
            {
                _1117 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _1113 = abs(_1099);
                float _1114 = abs(_1100);
                _1117 = ViewParams.BrushCenter.w / (isnan(_1114) ? _1113 : (isnan(_1113) ? _1114 : max(_1113, _1114)));
            }
            float _1122 = _1061 * 1433.5999755859375;
            float _1127 = clamp(1.0 - ((_1106 / (isnan(0.001000000047497451305389404296875) ? _1107 : (isnan(_1107) ? 0.001000000047497451305389404296875 : max(_1107, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _1122 : (isnan(_1122) ? 0.001000000047497451305389404296875 : max(_1122, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _1102) * step(_1102, isnan(1024.0) ? _1117 : (isnan(_1117) ? 1024.0 : max(_1117, 1024.0))));
            vec4 _1131;
            _1131.w = isnan(_1127) ? _1091 : (isnan(_1091) ? _1127 : max(_1091, _1127));
            _1132 = _1131;
            _1133 = mix(_1090, vec3(1.0), vec3(_1127));
        }
        else
        {
            _1132 = _1092;
            _1133 = _1090;
        }
        _1134 = _1132;
        _1135 = _1133;
        break;
    } while(false);
    if ((dot(vec4(_1135.x, _1135.y, _1135.z, _1134.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_1135.x, _1135.y, _1135.z, _1134.w);
}
