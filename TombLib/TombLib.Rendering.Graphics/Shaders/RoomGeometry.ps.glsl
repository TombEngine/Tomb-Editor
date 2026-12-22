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

vec4 _113;

layout(binding = 0, std140) uniform type_ViewParams
{
    layout(row_major) mat4 ViewProjection;
    float GridLineWidth;
    float GridEnabled;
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
    uint _125 = in_var_TEXCOORD4.z & 3u;
    vec2 _132 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _133 = abs(in_var_TEXCOORD1);
    vec2 _135 = abs(_133 - _132);
    float _137 = _135.y;
    float _138 = _135.x - _137;
    float _139 = 2.0 - _138;
    float _142 = (_139 * _139) - (8.0 * _137);
    float _146 = 0.5 * (_139 - sqrt(isnan(0.0) ? _142 : (isnan(_142) ? 0.0 : max(_142, 0.0))));
    float _162 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _167 = (_133 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _162 : (isnan(_162) ? 1.0 : max(_162, 1.0))) * 0.0039215688593685626983642578125);
    bool _168 = _125 == 2u;
    vec2 _173;
    if (_168)
    {
        _173 = clamp(_167, vec2(0.0), vec2(1.0));
    }
    else
    {
        _173 = abs(_132 - clamp(vec2(_146 + _138, _146), vec2(0.0), vec2(1.0)));
    }
    vec2 _194;
    if (_125 != 0u)
    {
        _194 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _173) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _194 = in_var_TEXCOORD0;
    }
    bool _205;
    if (_168)
    {
        bool _204;
        if (!any(lessThan(_167, vec2(0.0))))
        {
            _204 = any(greaterThan(_167, vec2(1.0)));
        }
        else
        {
            _204 = true;
        }
        _205 = _204;
    }
    else
    {
        _205 = false;
    }
    vec4 _221;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _221 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_194, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _221 = vec4(1.0);
    }
    vec3 _223 = _221.xyz * (_205 ? 0.0 : 1.0);
    vec4 _338;
    if (ViewParams.GridEnabled < 0.5)
    {
        uint _258 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        bvec3 _608 = isnan(in_var_COLOR.xyz);
        bvec3 _609 = isnan(vec3(1.0));
        vec3 _610 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _611 = vec3(_608.x ? vec3(1.0).x : _610.x, _608.y ? vec3(1.0).y : _610.y, _608.z ? vec3(1.0).z : _610.z);
        vec3 _263 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _613 = isnan(_263);
        bvec3 _614 = isnan(vec3(0.0));
        vec3 _615 = max(_263, vec3(0.0));
        vec3 _616 = vec3(_613.x ? vec3(0.0).x : _615.x, _613.y ? vec3(0.0).y : _615.y, _613.z ? vec3(0.0).z : _615.z);
        vec4 _272 = vec4(((_223.xyz * vec3(_609.x ? in_var_COLOR.xyz.x : _611.x, _609.y ? in_var_COLOR.xyz.y : _611.y, _609.z ? in_var_COLOR.xyz.z : _611.z)) + (vec3(_614.x ? _263.x : _616.x, _614.y ? _263.y : _616.y, _614.z ? _263.z : _616.z) * 0.37000000476837158203125)) * _221.w, _221.w);
        vec4 _337;
        if (_258 >= 2u)
        {
            vec4 _276 = _272;
            _276.w = 0.0;
            bool _283;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _283 = _258 != 2u;
            }
            else
            {
                _283 = false;
            }
            vec4 _336;
            if (_283)
            {
                vec2 _288 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _289 = fwidth(_288);
                bvec2 _618 = isnan(_289);
                bvec2 _619 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _620 = max(_289, vec2(9.9999997473787516355514526367188e-06));
                vec2 _621 = vec2(_618.x ? vec2(9.9999997473787516355514526367188e-06).x : _620.x, _618.y ? vec2(9.9999997473787516355514526367188e-06).y : _620.y);
                vec2 _290 = vec2(_619.x ? _289.x : _621.x, _619.y ? _289.y : _621.y);
                vec2 _294 = (smoothstep(-_290, _290, _288) * 2.0) - vec2(1.0);
                float _298 = (0.5 * _294.x) * _294.y;
                float _299 = _298 + 0.5;
                vec4 _300 = _276;
                _300.w = _221.w;
                vec4 _335;
                switch (_258)
                {
                    case 5u:
                    {
                        vec3 _331 = _300.xyz * (1.0 - (_299 * 0.5));
                        vec4 _332 = vec4(_331.x, _331.y, _331.z, _300.w);
                        _332.w = _299 * 0.800000011920928955078125;
                        _335 = _332;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _323 = abs(vec3(_299) - _300.xyz);
                        vec4 _324 = vec4(_323.x, _323.y, _323.z, _300.w);
                        _324.w = (0.5 - _298) * 0.5;
                        _335 = _324;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _316 = _300.xyz * (1.0 - (_299 * 0.300000011920928955078125));
                        vec4 _317 = vec4(_316.x, _316.y, _316.z, _300.w);
                        _317.w = _299 * 0.800000011920928955078125;
                        _335 = _317;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _309 = _300.xyz * (1.0 - (_299 * 0.20000000298023223876953125));
                        vec4 _310 = vec4(_309.x, _309.y, _309.z, _300.w);
                        _310.w = _299 * 0.5;
                        _335 = _310;
                        break;
                    }
                    default:
                    {
                        _335 = _300;
                        break;
                    }
                }
                _336 = _335;
            }
            else
            {
                _336 = _276;
            }
            _337 = _336;
        }
        else
        {
            _337 = _272;
        }
        _338 = _337;
    }
    else
    {
        vec3 _233 = _223.xyz;
        vec3 _235 = clamp(in_var_COLOR.xyz + _233, vec3(0.0), vec3(1.0));
        vec3 _237 = clamp(in_var_COLOR.xyz - _233, vec3(0.0), vec3(1.0));
        bvec3 _239 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
        float _244 = step(0.5, in_var_COLOR.w);
        _338 = vec4(mix(_233 * in_var_COLOR.xyz, vec3(_239.x ? _237.x : _235.x, _239.y ? _237.y : _235.y, _239.z ? _237.z : _235.z), vec3(_244)), mix(_221.w, 1.0, _244));
    }
    bool _340 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _353;
    vec3 _354;
    if (_340)
    {
        vec3 _351 = clamp(_338.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _338.w), vec3(0.0), vec3(1.0));
        _353 = vec4(_351.x, _351.y, _351.z, _338.w);
        _354 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _353 = _338;
        _354 = vec3(0.0);
    }
    vec4 _363;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _361 = clamp(_353.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _363 = vec4(_361.x, _361.y, _361.z, _353.w);
    }
    else
    {
        _363 = _353;
    }
    vec4 _418;
    if ((!(ViewParams.GridEnabled >= 0.5)) ? _340 : true)
    {
        float _372 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _375 = dFdx(in_var_TEXCOORD1.x);
        float _376 = dFdy(in_var_TEXCOORD1.x);
        float _381 = dFdx(in_var_TEXCOORD1.y);
        float _382 = dFdy(in_var_TEXCOORD1.y);
        float _385 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _386 = dFdx(_385);
        float _387 = dFdy(_385);
        float _390 = _133.x;
        float _391 = 1.0 - _390;
        float _393 = _133.y;
        float _394 = 1.0 - _393;
        float _397 = abs(_385 + 1.0);
        float _398 = abs(_385);
        float _401 = ((isnan(_391) ? _390 : (isnan(_390) ? _391 : min(_390, _391))) / length(vec2(_375, _376))) - _372;
        float _403 = ((isnan(_394) ? _393 : (isnan(_393) ? _394 : min(_393, _394))) / length(vec2(_381, _382))) - _372;
        float _405 = ((isnan(_398) ? _397 : (isnan(_397) ? _398 : min(_397, _398))) / length(vec2(_386, _387))) - _372;
        float _406 = isnan(_403) ? _401 : (isnan(_401) ? _403 : min(_401, _403));
        float _408 = clamp(isnan(_405) ? _406 : (isnan(_406) ? _405 : min(_406, _405)), 0.0, 1.0);
        vec3 _411 = mix(_354, _363.xyz, vec3(_408));
        vec4 _412 = vec4(_411.x, _411.y, _411.z, _363.w);
        _412.w = 1.0 - ((1.0 - _363.w) * _408);
        _418 = _412;
    }
    else
    {
        _418 = _363;
    }
    vec4 _421 = _418 * ViewParams.RoomAlpha;
    vec3 _422 = _421.xyz;
    vec3 _482;
    do
    {
        int _428 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_428 == 0)
        {
            _482 = _422;
            break;
        }
        float _435 = length(ViewParams.DofDirectionDistance.xyz);
        if (_435 <= 9.9999997473787516355514526367188e-05)
        {
            _482 = _422;
            break;
        }
        vec3 _440 = ViewParams.DofDirectionDistance.xyz / vec3(_435);
        float _449 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_440 * ViewParams.DofDirectionDistance.w)), _440);
        float _467;
        if (_428 == 2)
        {
            if (_449 >= 0.0)
            {
                _482 = _422;
                break;
            }
            _467 = -_449;
        }
        else
        {
            float _462;
            if (_428 == 3)
            {
                if (_449 <= 0.0)
                {
                    _482 = _422;
                    break;
                }
                _462 = _449;
            }
            else
            {
                _462 = abs(_449);
            }
            _467 = _462;
        }
        float _472 = clamp(_467 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_472 <= 0.0)
        {
            _482 = _422;
            break;
        }
        _482 = _422 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_472));
        break;
    } while(false);
    vec4 _587;
    vec3 _588;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _587 = vec4(_482.x, _482.y, _482.z, _421.w);
            _588 = _482.xyz;
            break;
        }
        vec2 _498 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _499 = ViewParams.BrushShape == 1;
        float _509;
        if (_499)
        {
            _509 = length(_498);
        }
        else
        {
            float _504 = abs(_498.x);
            float _506 = abs(_498.y);
            _509 = isnan(_506) ? _504 : (isnan(_504) ? _506 : max(_504, _506));
        }
        float _514 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _515 = 2048.0 * _514;
        float _516 = fwidth(_509);
        float _521 = step(_509, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _535 = _421.w;
        float _536 = isnan(_521) ? _535 : (isnan(_535) ? _521 : max(_535, _521));
        float _541 = clamp(1.0 - ((abs(_509 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _516 : (isnan(_516) ? 0.001000000047497451305389404296875 : max(_516, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _515 : (isnan(_515) ? 0.001000000047497451305389404296875 : max(_515, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _543 = mix(mix(_482.xyz, clamp(((_482.xyz + ViewParams.BrushColor.xyz) - ((_482.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_482.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_521)), vec3(1.0), vec3(_541));
        float _544 = isnan(_541) ? _536 : (isnan(_536) ? _541 : max(_536, _541));
        vec4 _545;
        _545.w = _544;
        vec4 _585;
        vec3 _586;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _551 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _552 = sin(_551);
            float _553 = cos(_551);
            float _555 = dot(_498, vec2(_552, _553));
            float _559 = abs(dot(_498, vec2(-_553, _552)));
            float _560 = fwidth(_559);
            float _570;
            if (_499)
            {
                _570 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _566 = abs(_552);
                float _567 = abs(_553);
                _570 = ViewParams.BrushCenter.w / (isnan(_567) ? _566 : (isnan(_566) ? _567 : max(_566, _567)));
            }
            float _575 = _514 * 1433.5999755859375;
            float _580 = clamp(1.0 - ((_559 / (isnan(0.001000000047497451305389404296875) ? _560 : (isnan(_560) ? 0.001000000047497451305389404296875 : max(_560, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _575 : (isnan(_575) ? 0.001000000047497451305389404296875 : max(_575, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _555) * step(_555, isnan(1024.0) ? _570 : (isnan(_570) ? 1024.0 : max(_570, 1024.0))));
            vec4 _584;
            _584.w = isnan(_580) ? _544 : (isnan(_544) ? _580 : max(_544, _580));
            _585 = _584;
            _586 = mix(_543, vec3(1.0), vec3(_580));
        }
        else
        {
            _585 = _545;
            _586 = _543;
        }
        _587 = _585;
        _588 = _586;
        break;
    } while(false);
    if ((dot(vec4(_588.x, _588.y, _588.z, _587.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_588.x, _588.y, _588.z, _587.w);
}

