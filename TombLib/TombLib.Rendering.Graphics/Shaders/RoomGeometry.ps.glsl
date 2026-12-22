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

vec4 _115;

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
    uint _127 = in_var_TEXCOORD4.z & 3u;
    vec2 _134 = vec2(float((in_var_TEXCOORD4.z >> 2u) & 1u), float((in_var_TEXCOORD4.z >> 3u) & 1u));
    vec2 _135 = abs(in_var_TEXCOORD1);
    vec2 _137 = abs(_135 - _134);
    float _139 = _137.y;
    float _140 = _137.x - _139;
    float _141 = 2.0 - _140;
    float _144 = (_141 * _141) - (8.0 * _139);
    float _148 = 0.5 * (_141 - sqrt(isnan(0.0) ? _144 : (isnan(_144) ? 0.0 : max(_144, 0.0))));
    float _164 = float((in_var_TEXCOORD4.z >> 20u) & 255u);
    vec2 _169 = (_135 - (vec2(float((in_var_TEXCOORD4.z >> 4u) & 255u), float((in_var_TEXCOORD4.z >> 12u) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2((isnan(1.0) ? _164 : (isnan(_164) ? 1.0 : max(_164, 1.0))) * 0.0039215688593685626983642578125);
    bool _170 = _127 == 2u;
    vec2 _175;
    if (_170)
    {
        _175 = clamp(_169, vec2(0.0), vec2(1.0));
    }
    else
    {
        _175 = abs(_134 - clamp(vec2(_148 + _140, _148), vec2(0.0), vec2(1.0)));
    }
    vec2 _196;
    if (_127 != 0u)
    {
        _196 = mix(vec2(float(in_var_TEXCOORD4.x & 65535u), float(in_var_TEXCOORD4.x >> 16u)), vec2(float(in_var_TEXCOORD4.y & 65535u), float(in_var_TEXCOORD4.y >> 16u)), _175) * vec2(1.525902189314365386962890625e-05);
    }
    else
    {
        _196 = in_var_TEXCOORD0;
    }
    bool _207;
    if (_170)
    {
        bool _206;
        if (!any(lessThan(_169, vec2(0.0))))
        {
            _206 = any(greaterThan(_169, vec2(1.0)));
        }
        else
        {
            _206 = true;
        }
        _207 = _206;
    }
    else
    {
        _207 = false;
    }
    bool _211 = ViewParams.LightingAndOutline.x < 0.5;
    vec4 _223;
    SPIRV_CROSS_BRANCH
    if (_211)
    {
        _223 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_196, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _223 = vec4(1.0);
    }
    vec3 _225 = _223.xyz * (_207 ? 0.0 : 1.0);
    vec4 _385;
    bool _386;
    if (ViewParams.GridEnabled < 0.5)
    {
        uint _261 = uint((in_var_COLOR.w * 255.0) + 0.5) & 15u;
        bvec3 _658 = isnan(in_var_COLOR.xyz);
        bvec3 _659 = isnan(vec3(1.0));
        vec3 _660 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _661 = vec3(_658.x ? vec3(1.0).x : _660.x, _658.y ? vec3(1.0).y : _660.y, _658.z ? vec3(1.0).z : _660.z);
        vec3 _266 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _663 = isnan(_266);
        bvec3 _664 = isnan(vec3(0.0));
        vec3 _665 = max(_266, vec3(0.0));
        vec3 _666 = vec3(_663.x ? vec3(0.0).x : _665.x, _663.y ? vec3(0.0).y : _665.y, _663.z ? vec3(0.0).z : _665.z);
        vec4 _275 = vec4(((_225.xyz * vec3(_659.x ? in_var_COLOR.xyz.x : _661.x, _659.y ? in_var_COLOR.xyz.y : _661.y, _659.z ? in_var_COLOR.xyz.z : _661.z)) + (vec3(_664.x ? _266.x : _666.x, _664.y ? _266.y : _666.y, _664.z ? _266.z : _666.z) * 0.37000000476837158203125)) * _223.w, _223.w);
        bool _276 = _261 >= 13u;
        vec4 _384;
        if (_276)
        {
            vec4 _357;
            if (_211)
            {
                _357 = vec4(_225.x, _225.y, _225.z, _223.w);
            }
            else
            {
                _357 = textureLod(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(_196, float(in_var_TEXCOORD3 & 63u)), 0.0);
            }
            vec4 _383;
            if (_261 == 15u)
            {
                _383 = vec4(0.0);
            }
            else
            {
                float _363 = float(_261 == 13u);
                vec3 _368 = clamp(in_var_COLOR.xyz + _357.xyz, vec3(0.0), vec3(1.0));
                vec3 _370 = clamp(in_var_COLOR.xyz - _357.xyz, vec3(0.0), vec3(1.0));
                bvec3 _372 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
                _383 = vec4(mix(_357.xyz * in_var_COLOR.xyz, vec3(_372.x ? _370.x : _368.x, _372.y ? _370.y : _368.y, _372.z ? _370.z : _368.z), vec3(_363)), mix(_357.w, 1.0, _363));
            }
            _384 = _383;
        }
        else
        {
            vec4 _344;
            if (_261 >= 2u)
            {
                vec4 _283 = _275;
                _283.w = 0.0;
                bool _290;
                if (ViewParams.ShowExtraBlendingModes > 0.5)
                {
                    _290 = _261 != 2u;
                }
                else
                {
                    _290 = false;
                }
                vec4 _343;
                if (_290)
                {
                    vec2 _295 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                    vec2 _296 = fwidth(_295);
                    bvec2 _668 = isnan(_296);
                    bvec2 _669 = isnan(vec2(9.9999997473787516355514526367188e-06));
                    vec2 _670 = max(_296, vec2(9.9999997473787516355514526367188e-06));
                    vec2 _671 = vec2(_668.x ? vec2(9.9999997473787516355514526367188e-06).x : _670.x, _668.y ? vec2(9.9999997473787516355514526367188e-06).y : _670.y);
                    vec2 _297 = vec2(_669.x ? _296.x : _671.x, _669.y ? _296.y : _671.y);
                    vec2 _301 = (smoothstep(-_297, _297, _295) * 2.0) - vec2(1.0);
                    float _305 = (0.5 * _301.x) * _301.y;
                    float _306 = _305 + 0.5;
                    vec4 _307 = _283;
                    _307.w = _223.w;
                    vec4 _342;
                    switch (_261)
                    {
                        case 5u:
                        {
                            vec3 _338 = _307.xyz * (1.0 - (_306 * 0.5));
                            vec4 _339 = vec4(_338.x, _338.y, _338.z, _307.w);
                            _339.w = _306 * 0.800000011920928955078125;
                            _342 = _339;
                            break;
                        }
                        case 8u:
                        {
                            vec3 _330 = abs(vec3(_306) - _307.xyz);
                            vec4 _331 = vec4(_330.x, _330.y, _330.z, _307.w);
                            _331.w = (0.5 - _305) * 0.5;
                            _342 = _331;
                            break;
                        }
                        case 9u:
                        {
                            vec3 _323 = _307.xyz * (1.0 - (_306 * 0.300000011920928955078125));
                            vec4 _324 = vec4(_323.x, _323.y, _323.z, _307.w);
                            _324.w = _306 * 0.800000011920928955078125;
                            _342 = _324;
                            break;
                        }
                        case 10u:
                        {
                            vec3 _316 = _307.xyz * (1.0 - (_306 * 0.20000000298023223876953125));
                            vec4 _317 = vec4(_316.x, _316.y, _316.z, _307.w);
                            _317.w = _306 * 0.5;
                            _342 = _317;
                            break;
                        }
                        default:
                        {
                            _342 = _307;
                            break;
                        }
                    }
                    _343 = _342;
                }
                else
                {
                    _343 = _283;
                }
                _344 = _343;
            }
            else
            {
                _344 = _275;
            }
            _384 = _344;
        }
        _385 = _384;
        _386 = _276;
    }
    else
    {
        float _236 = step(0.5, in_var_COLOR.w);
        vec3 _239 = _225.xyz;
        vec3 _241 = clamp(in_var_COLOR.xyz + _239, vec3(0.0), vec3(1.0));
        vec3 _243 = clamp(in_var_COLOR.xyz - _239, vec3(0.0), vec3(1.0));
        bvec3 _245 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
        _385 = vec4(mix(_239 * in_var_COLOR.xyz, vec3(_245.x ? _243.x : _241.x, _245.y ? _243.y : _241.y, _245.z ? _243.z : _241.z), vec3(_236)), mix(_223.w, 1.0, _236));
        _386 = false;
    }
    bool _388 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _401;
    vec3 _402;
    if (_388)
    {
        vec3 _399 = clamp(_385.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _385.w), vec3(0.0), vec3(1.0));
        _401 = vec4(_399.x, _399.y, _399.z, _385.w);
        _402 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _401 = _385;
        _402 = vec3(0.0);
    }
    vec4 _411;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _409 = clamp(_401.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _411 = vec4(_409.x, _409.y, _409.z, _401.w);
    }
    else
    {
        _411 = _401;
    }
    vec4 _468;
    if ((!((!(ViewParams.GridEnabled >= 0.5)) ? _388 : true)) ? _386 : true)
    {
        float _422 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _435 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _440 = _135.x;
        float _441 = 1.0 - _440;
        float _443 = _135.y;
        float _444 = 1.0 - _443;
        float _447 = abs(_435 + 1.0);
        float _448 = abs(_435);
        float _451 = ((isnan(_441) ? _440 : (isnan(_440) ? _441 : min(_440, _441))) / length(vec2(dFdx(in_var_TEXCOORD1.x), dFdy(in_var_TEXCOORD1.x)))) - _422;
        float _453 = ((isnan(_444) ? _443 : (isnan(_443) ? _444 : min(_443, _444))) / length(vec2(dFdx(in_var_TEXCOORD1.y), dFdy(in_var_TEXCOORD1.y)))) - _422;
        float _455 = ((isnan(_448) ? _447 : (isnan(_447) ? _448 : min(_447, _448))) / length(vec2(dFdx(_435), dFdy(_435)))) - _422;
        float _456 = isnan(_453) ? _451 : (isnan(_451) ? _453 : min(_451, _453));
        float _458 = clamp(isnan(_455) ? _456 : (isnan(_456) ? _455 : min(_456, _455)), 0.0, 1.0);
        vec3 _461 = mix(_402, _411.xyz, vec3(_458));
        vec4 _462 = vec4(_461.x, _461.y, _461.z, _411.w);
        _462.w = 1.0 - ((1.0 - _411.w) * _458);
        _468 = _462;
    }
    else
    {
        _468 = _411;
    }
    vec4 _471 = _468 * ViewParams.RoomAlpha;
    vec3 _472 = _471.xyz;
    vec3 _532;
    do
    {
        int _478 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_478 == 0)
        {
            _532 = _472;
            break;
        }
        float _485 = length(ViewParams.DofDirectionDistance.xyz);
        if (_485 <= 9.9999997473787516355514526367188e-05)
        {
            _532 = _472;
            break;
        }
        vec3 _490 = ViewParams.DofDirectionDistance.xyz / vec3(_485);
        float _499 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_490 * ViewParams.DofDirectionDistance.w)), _490);
        float _517;
        if (_478 == 2)
        {
            if (_499 >= 0.0)
            {
                _532 = _472;
                break;
            }
            _517 = -_499;
        }
        else
        {
            float _512;
            if (_478 == 3)
            {
                if (_499 <= 0.0)
                {
                    _532 = _472;
                    break;
                }
                _512 = _499;
            }
            else
            {
                _512 = abs(_499);
            }
            _517 = _512;
        }
        float _522 = clamp(_517 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_522 <= 0.0)
        {
            _532 = _472;
            break;
        }
        _532 = _472 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_522));
        break;
    } while(false);
    vec4 _637;
    vec3 _638;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _637 = vec4(_532.x, _532.y, _532.z, _471.w);
            _638 = _532.xyz;
            break;
        }
        vec2 _548 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _549 = ViewParams.BrushShape == 1;
        float _559;
        if (_549)
        {
            _559 = length(_548);
        }
        else
        {
            float _554 = abs(_548.x);
            float _556 = abs(_548.y);
            _559 = isnan(_556) ? _554 : (isnan(_554) ? _556 : max(_554, _556));
        }
        float _564 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _565 = 2048.0 * _564;
        float _566 = fwidth(_559);
        float _571 = step(_559, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _585 = _471.w;
        float _586 = isnan(_571) ? _585 : (isnan(_585) ? _571 : max(_585, _571));
        float _591 = clamp(1.0 - ((abs(_559 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _566 : (isnan(_566) ? 0.001000000047497451305389404296875 : max(_566, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _565 : (isnan(_565) ? 0.001000000047497451305389404296875 : max(_565, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _593 = mix(mix(_532.xyz, clamp(((_532.xyz + ViewParams.BrushColor.xyz) - ((_532.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_532.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_571)), vec3(1.0), vec3(_591));
        float _594 = isnan(_591) ? _586 : (isnan(_586) ? _591 : max(_586, _591));
        vec4 _595;
        _595.w = _594;
        vec4 _635;
        vec3 _636;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _601 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _602 = sin(_601);
            float _603 = cos(_601);
            float _605 = dot(_548, vec2(_602, _603));
            float _609 = abs(dot(_548, vec2(-_603, _602)));
            float _610 = fwidth(_609);
            float _620;
            if (_549)
            {
                _620 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _616 = abs(_602);
                float _617 = abs(_603);
                _620 = ViewParams.BrushCenter.w / (isnan(_617) ? _616 : (isnan(_616) ? _617 : max(_616, _617)));
            }
            float _625 = _564 * 1433.5999755859375;
            float _630 = clamp(1.0 - ((_609 / (isnan(0.001000000047497451305389404296875) ? _610 : (isnan(_610) ? 0.001000000047497451305389404296875 : max(_610, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _625 : (isnan(_625) ? 0.001000000047497451305389404296875 : max(_625, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _605) * step(_605, isnan(1024.0) ? _620 : (isnan(_620) ? 1024.0 : max(_620, 1024.0))));
            vec4 _634;
            _634.w = isnan(_630) ? _594 : (isnan(_594) ? _630 : max(_594, _630));
            _635 = _634;
            _636 = mix(_593, vec3(1.0), vec3(_630));
        }
        else
        {
            _635 = _595;
            _636 = _593;
        }
        _637 = _635;
        _638 = _636;
        break;
    } while(false);
    if ((dot(vec4(_638.x, _638.y, _638.z, _637.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_638.x, _638.y, _638.z, _637.w);
}
