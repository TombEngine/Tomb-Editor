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

vec4 _95;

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
    uvec4 Arrows[28];
} ViewParams;

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec4 in_var_COLOR;
layout(location = 1) in vec2 in_var_TEXCOORD0;
layout(location = 2) in vec2 in_var_TEXCOORD1;
layout(location = 3) in vec3 in_var_TEXCOORD2;
layout(location = 4) flat in uint in_var_TEXCOORD3;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _119;
    SPIRV_CROSS_BRANCH
    if (ViewParams.LightingAndOutline.x < 0.5)
    {
        _119 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD3 & 63u)));
    }
    else
    {
        _119 = vec4(1.0);
    }
    vec4 _233;
    if (ViewParams.GridEnabled < 0.5)
    {
        uint _153 = uint((in_var_COLOR.w * 255.0) + 0.5);
        bvec3 _494 = isnan(in_var_COLOR.xyz);
        bvec3 _495 = isnan(vec3(1.0));
        vec3 _496 = min(in_var_COLOR.xyz, vec3(1.0));
        vec3 _497 = vec3(_494.x ? vec3(1.0).x : _496.x, _494.y ? vec3(1.0).y : _496.y, _494.z ? vec3(1.0).z : _496.z);
        vec3 _158 = in_var_COLOR.xyz - vec3(1.0);
        bvec3 _499 = isnan(_158);
        bvec3 _500 = isnan(vec3(0.0));
        vec3 _501 = max(_158, vec3(0.0));
        vec3 _502 = vec3(_499.x ? vec3(0.0).x : _501.x, _499.y ? vec3(0.0).y : _501.y, _499.z ? vec3(0.0).z : _501.z);
        vec4 _167 = vec4(((_119.xyz * vec3(_495.x ? in_var_COLOR.xyz.x : _497.x, _495.y ? in_var_COLOR.xyz.y : _497.y, _495.z ? in_var_COLOR.xyz.z : _497.z)) + (vec3(_500.x ? _158.x : _502.x, _500.y ? _158.y : _502.y, _500.z ? _158.z : _502.z) * 0.37000000476837158203125)) * _119.w, _119.w);
        vec4 _232;
        if (_153 >= 2u)
        {
            vec4 _171 = _167;
            _171.w = 0.0;
            bool _178;
            if (ViewParams.ShowExtraBlendingModes > 0.5)
            {
                _178 = _153 != 2u;
            }
            else
            {
                _178 = false;
            }
            vec4 _231;
            if (_178)
            {
                vec2 _183 = sin((in_var_TEXCOORD1 * 8.0) * 3.1400001049041748046875);
                vec2 _184 = fwidth(_183);
                bvec2 _504 = isnan(_184);
                bvec2 _505 = isnan(vec2(9.9999997473787516355514526367188e-06));
                vec2 _506 = max(_184, vec2(9.9999997473787516355514526367188e-06));
                vec2 _507 = vec2(_504.x ? vec2(9.9999997473787516355514526367188e-06).x : _506.x, _504.y ? vec2(9.9999997473787516355514526367188e-06).y : _506.y);
                vec2 _185 = vec2(_505.x ? _184.x : _507.x, _505.y ? _184.y : _507.y);
                vec2 _189 = (smoothstep(-_185, _185, _183) * 2.0) - vec2(1.0);
                float _193 = (0.5 * _189.x) * _189.y;
                float _194 = _193 + 0.5;
                vec4 _195 = _171;
                _195.w = _119.w;
                vec4 _230;
                switch (_153)
                {
                    case 5u:
                    {
                        vec3 _226 = _195.xyz * (1.0 - (_194 * 0.5));
                        vec4 _227 = vec4(_226.x, _226.y, _226.z, _195.w);
                        _227.w = _194 * 0.800000011920928955078125;
                        _230 = _227;
                        break;
                    }
                    case 8u:
                    {
                        vec3 _218 = abs(vec3(_194) - _195.xyz);
                        vec4 _219 = vec4(_218.x, _218.y, _218.z, _195.w);
                        _219.w = (0.5 - _193) * 0.5;
                        _230 = _219;
                        break;
                    }
                    case 9u:
                    {
                        vec3 _211 = _195.xyz * (1.0 - (_194 * 0.300000011920928955078125));
                        vec4 _212 = vec4(_211.x, _211.y, _211.z, _195.w);
                        _212.w = _194 * 0.800000011920928955078125;
                        _230 = _212;
                        break;
                    }
                    case 10u:
                    {
                        vec3 _204 = _195.xyz * (1.0 - (_194 * 0.20000000298023223876953125));
                        vec4 _205 = vec4(_204.x, _204.y, _204.z, _195.w);
                        _205.w = _194 * 0.5;
                        _230 = _205;
                        break;
                    }
                    default:
                    {
                        _230 = _195;
                        break;
                    }
                }
                _231 = _230;
            }
            else
            {
                _231 = _171;
            }
            _232 = _231;
        }
        else
        {
            _232 = _167;
        }
        _233 = _232;
    }
    else
    {
        vec3 _131 = clamp(in_var_COLOR.xyz + _119.xyz, vec3(0.0), vec3(1.0));
        vec3 _133 = clamp(in_var_COLOR.xyz - _119.xyz, vec3(0.0), vec3(1.0));
        bvec3 _135 = bvec3(dot(in_var_COLOR.xyz * in_var_COLOR.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
        float _140 = step(0.5, in_var_COLOR.w);
        _233 = vec4(mix(_119.xyz * in_var_COLOR.xyz, vec3(_135.x ? _133.x : _131.x, _135.y ? _133.y : _131.y, _135.z ? _133.z : _131.z), vec3(_140)), mix(_119.w, 1.0, _140));
    }
    bool _235 = (in_var_TEXCOORD3 & 128u) != 0u;
    vec4 _248;
    vec3 _249;
    if (_235)
    {
        vec3 _246 = clamp(_233.xyz + ((ViewParams.LightingAndOutline.yzw * 0.100000001490116119384765625) * _233.w), vec3(0.0), vec3(1.0));
        _248 = vec4(_246.x, _246.y, _246.z, _233.w);
        _249 = ViewParams.LightingAndOutline.yzw;
    }
    else
    {
        _248 = _233;
        _249 = vec3(0.0);
    }
    vec4 _258;
    if ((in_var_TEXCOORD3 & 64u) != 0u)
    {
        vec3 _256 = clamp(_248.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        _258 = vec4(_256.x, _256.y, _256.z, _248.w);
    }
    else
    {
        _258 = _248;
    }
    vec4 _314;
    if ((!(ViewParams.GridEnabled >= 0.5)) ? _235 : true)
    {
        vec2 _263 = abs(in_var_TEXCOORD1);
        float _268 = (1024.0 * (ViewParams.GridLineWidth * gl_FragCoord.w)) - 0.5;
        float _281 = in_var_TEXCOORD1.x + in_var_TEXCOORD1.y;
        float _286 = _263.x;
        float _287 = 1.0 - _286;
        float _289 = _263.y;
        float _290 = 1.0 - _289;
        float _293 = abs(_281 + 1.0);
        float _294 = abs(_281);
        float _297 = ((isnan(_287) ? _286 : (isnan(_286) ? _287 : min(_286, _287))) / length(vec2(dFdx(in_var_TEXCOORD1.x), dFdy(in_var_TEXCOORD1.x)))) - _268;
        float _299 = ((isnan(_290) ? _289 : (isnan(_289) ? _290 : min(_289, _290))) / length(vec2(dFdx(in_var_TEXCOORD1.y), dFdy(in_var_TEXCOORD1.y)))) - _268;
        float _301 = ((isnan(_294) ? _293 : (isnan(_293) ? _294 : min(_293, _294))) / length(vec2(dFdx(_281), dFdy(_281)))) - _268;
        float _302 = isnan(_299) ? _297 : (isnan(_297) ? _299 : min(_297, _299));
        float _304 = clamp(isnan(_301) ? _302 : (isnan(_302) ? _301 : min(_302, _301)), 0.0, 1.0);
        vec3 _307 = mix(_249, _258.xyz, vec3(_304));
        vec4 _308 = vec4(_307.x, _307.y, _307.z, _258.w);
        _308.w = 1.0 - ((1.0 - _258.w) * _304);
        _314 = _308;
    }
    else
    {
        _314 = _258;
    }
    vec4 _317 = _314 * ViewParams.RoomAlpha;
    vec3 _318 = _317.xyz;
    vec3 _378;
    do
    {
        int _324 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_324 == 0)
        {
            _378 = _318;
            break;
        }
        float _331 = length(ViewParams.DofDirectionDistance.xyz);
        if (_331 <= 9.9999997473787516355514526367188e-05)
        {
            _378 = _318;
            break;
        }
        vec3 _336 = ViewParams.DofDirectionDistance.xyz / vec3(_331);
        float _345 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_336 * ViewParams.DofDirectionDistance.w)), _336);
        float _363;
        if (_324 == 2)
        {
            if (_345 >= 0.0)
            {
                _378 = _318;
                break;
            }
            _363 = -_345;
        }
        else
        {
            float _358;
            if (_324 == 3)
            {
                if (_345 <= 0.0)
                {
                    _378 = _318;
                    break;
                }
                _358 = _345;
            }
            else
            {
                _358 = abs(_345);
            }
            _363 = _358;
        }
        float _368 = clamp(_363 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_368 <= 0.0)
        {
            _378 = _318;
            break;
        }
        _378 = _318 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_368));
        break;
    } while(false);
    vec4 _483;
    vec3 _484;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _483 = vec4(_378.x, _378.y, _378.z, _317.w);
            _484 = _378.xyz;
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
        float _417 = step(_405, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w;
        float _431 = _317.w;
        float _432 = isnan(_417) ? _431 : (isnan(_431) ? _417 : max(_431, _417));
        float _437 = clamp(1.0 - ((abs(_405 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _412 : (isnan(_412) ? 0.001000000047497451305389404296875 : max(_412, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _411 : (isnan(_411) ? 0.001000000047497451305389404296875 : max(_411, 0.001000000047497451305389404296875)))), 0.0, 1.0);
        vec3 _439 = mix(mix(_378.xyz, clamp(((_378.xyz + ViewParams.BrushColor.xyz) - ((_378.xyz * 2.0) * ViewParams.BrushColor.xyz)) + abs(_378.xyz - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_417)), vec3(1.0), vec3(_437));
        float _440 = isnan(_437) ? _432 : (isnan(_432) ? _437 : max(_432, _437));
        vec4 _441;
        _441.w = _440;
        vec4 _481;
        vec3 _482;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _447 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _448 = sin(_447);
            float _449 = cos(_447);
            float _451 = dot(_394, vec2(_448, _449));
            float _455 = abs(dot(_394, vec2(-_449, _448)));
            float _456 = fwidth(_455);
            float _466;
            if (_395)
            {
                _466 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _462 = abs(_448);
                float _463 = abs(_449);
                _466 = ViewParams.BrushCenter.w / (isnan(_463) ? _462 : (isnan(_462) ? _463 : max(_462, _463)));
            }
            float _471 = _410 * 1433.5999755859375;
            float _476 = clamp(1.0 - ((_455 / (isnan(0.001000000047497451305389404296875) ? _456 : (isnan(_456) ? 0.001000000047497451305389404296875 : max(_456, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _471 : (isnan(_471) ? 0.001000000047497451305389404296875 : max(_471, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _451) * step(_451, isnan(1024.0) ? _466 : (isnan(_466) ? 1024.0 : max(_466, 1024.0))));
            vec4 _480;
            _480.w = isnan(_476) ? _440 : (isnan(_440) ? _476 : max(_440, _476));
            _481 = _480;
            _482 = mix(_439, vec3(1.0), vec3(_476));
        }
        else
        {
            _481 = _441;
            _482 = _439;
        }
        _483 = _481;
        _484 = _482;
        break;
    } while(false);
    if ((dot(vec4(_484.x, _484.y, _484.z, _483.w), vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    out_var_SV_Target = vec4(_484.x, _484.y, _484.z, _483.w);
}

