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

vec4 _2223;

layout(binding = 0, std140) uniform ViewParams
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
} _65;

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec4 input_Color;
layout(location = 1) in vec2 input_Uv;
layout(location = 2) in vec2 input_GridUv;
layout(location = 3) in vec3 input_WorldPosition;
layout(location = 4) flat in uint input_Layer;
layout(location = 5) flat in uvec3 input_Arrow;
layout(location = 0) out vec4 _entryPointOutput;

void main()
{
    float _1050 = 1.0 / gl_FragCoord.w;
    uint _1579 = input_Arrow.z & 3u;
    vec2 _1590 = vec2(float((input_Arrow.z >> uint(2)) & 1u), float((input_Arrow.z >> uint(3)) & 1u));
    vec2 _1595 = abs(abs(input_GridUv) - _1590);
    float _1600 = _1595.x - _1595.y;
    float _1616 = 0.5 * ((2.0 - _1600) - sqrt(max(((2.0 - _1600) * (2.0 - _1600)) - (8.0 * _1595.y), 0.0)));
    vec2 _1627 = abs(_1590 - clamp(vec2(_1616 + _1600, _1616), vec2(0.0), vec2(1.0)));
    vec2 _1654 = (abs(input_GridUv) - (vec2(float((input_Arrow.z >> uint(4)) & 255u), float((input_Arrow.z >> uint(12)) & 255u)) * vec2(0.0039215688593685626983642578125))) / vec2(max(float((input_Arrow.z >> uint(20)) & 255u), 1.0) * 0.0039215688593685626983642578125);
    vec2 _1660 = clamp(_1654, vec2(0.0), vec2(1.0));
    bvec2 _1662 = bvec2(_1579 == 2u);
    vec2 _1689 = mix(vec2(float(input_Arrow.x & 65535u), float(input_Arrow.x >> uint(16))), vec2(float(input_Arrow.y & 65535u), float(input_Arrow.y >> uint(16))), vec2(_1662.x ? _1660.x : _1627.x, _1662.y ? _1660.y : _1627.y)) * vec2(1.525902189314365386962890625e-05);
    bvec2 _1691 = bvec2(_1579 != 0u);
    vec4 _2197;
    SPIRV_CROSS_BRANCH
    if (_65.LightingAndOutline.x < 0.5)
    {
        _2197 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(vec2(_1691.x ? _1689.x : input_Uv.x, _1691.y ? _1689.y : input_Uv.y), float(input_Layer & 63u)));
    }
    else
    {
        _2197 = vec4(1.0);
    }
    vec3 _1173 = _2197.xyz * (((_1579 == 2u) && (any(lessThan(_1654, vec2(0.0))) || any(greaterThan(_1654, vec2(1.0))))) ? 0.0 : 1.0);
    vec4 _2078;
    _2078.x = _1173.x;
    _2078.y = _1173.y;
    _2078.z = _1173.z;
    vec4 _2198;
    if (_65.GridEnabled < 0.5)
    {
        uint _1189 = uint((input_Color.w * 255.0) + 0.5) & 15u;
        vec4 _1214 = vec4(((_2078.xyz * min(input_Color.xyz, vec3(1.0))) + (max(input_Color.xyz - vec3(1.0), vec3(0.0)) * 0.37000000476837158203125)) * _2197.w, _2197.w);
        vec4 _2199;
        if (_1189 >= 2u)
        {
            vec4 _2086 = _1214;
            _2086.w = 0.0;
            vec4 _2200;
            if ((_65.ShowExtraBlendingModes > 0.5) && (_1189 != 2u))
            {
                vec2 _1230 = sin((input_GridUv * 8.0) * 3.1400001049041748046875);
                vec2 _1232 = fwidth(_1230);
                vec2 _1233 = max(_1232, vec2(9.9999997473787516355514526367188e-06));
                vec2 _1241 = (smoothstep(-_1233, _1233, _1230) * 2.0) - vec2(1.0);
                float _1247 = (0.5 * _1241.x) * _1241.y;
                float _1248 = _1247 + 0.5;
                vec4 _2090 = _2086;
                _2090.w = _2197.w;
                vec4 _2201;
                switch (_1189)
                {
                    case 5u:
                    {
                        _2201 = vec4(_2090.xyz * (1.0 - (_1248 * 0.5)), _1248 * 0.800000011920928955078125);
                        break;
                    }
                    case 8u:
                    {
                        _2201 = vec4(abs(vec3(_1248) - _2090.xyz), (0.5 - _1247) * 0.5);
                        break;
                    }
                    case 9u:
                    {
                        _2201 = vec4(_2090.xyz * (1.0 - (_1248 * 0.300000011920928955078125)), _1248 * 0.800000011920928955078125);
                        break;
                    }
                    case 10u:
                    {
                        _2201 = vec4(_2090.xyz * (1.0 - (_1248 * 0.20000000298023223876953125)), _1248 * 0.5);
                        break;
                    }
                    default:
                    {
                        _2201 = _2090;
                        break;
                    }
                }
                _2200 = _2201;
            }
            else
            {
                _2200 = _2086;
            }
            _2199 = _2200;
        }
        else
        {
            _2199 = _1214;
        }
        _2198 = _2199;
    }
    else
    {
        vec3 _1337 = clamp(input_Color.xyz + _2078.xyz, vec3(0.0), vec3(1.0));
        vec3 _1346 = clamp(input_Color.xyz - _2078.xyz, vec3(0.0), vec3(1.0));
        bvec3 _1351 = bvec3(dot(input_Color.xyz * input_Color.xyz, vec3(0.2989999949932098388671875, 0.58700001239776611328125, 0.114000000059604644775390625)) > 0.63999998569488525390625);
        float _1361 = step(0.5, input_Color.w);
        _2198 = vec4(mix(_2078.xyz * input_Color.xyz, vec3(_1351.x ? _1346.x : _1337.x, _1351.y ? _1346.y : _1337.y, _1351.z ? _1346.z : _1337.z), vec3(_1361)), mix(_2197.w, 1.0, _1361));
    }
    bool _1381 = (input_Layer & 128u) != 0u;
    vec4 _2202;
    vec3 _2204;
    if (_1381)
    {
        vec3 _1397 = clamp(_2198.xyz + ((_65.LightingAndOutline.yzw * 0.100000001490116119384765625) * _2198.w), vec3(0.0), vec3(1.0));
        vec4 _2127 = _2198;
        _2127.x = _1397.x;
        _2127.y = _1397.y;
        _2127.z = _1397.z;
        _2204 = _65.LightingAndOutline.yzw;
        _2202 = _2127;
    }
    else
    {
        _2204 = vec3(0.0);
        _2202 = _2198;
    }
    vec4 _2205;
    if ((input_Layer & 64u) != 0u)
    {
        vec3 _1416 = clamp(_2202.xyz + vec3(0.20000000298023223876953125), vec3(0.0), vec3(1.0));
        vec4 _2133 = _2202;
        _2133.x = _1416.x;
        _2133.y = _1416.y;
        _2133.z = _1416.z;
        _2205 = _2133;
    }
    else
    {
        _2205 = _2202;
    }
    vec4 _2206;
    if ((_65.GridEnabled >= 0.5) || _1381)
    {
        vec2 _1432 = abs(input_GridUv);
        float _1439 = ((_65.GridLineWidth * 1024.0) / _1050) - 0.5;
        float _1450 = input_GridUv.x + input_GridUv.y;
        float _1498 = clamp(min(min((min(_1432.x, 1.0 - _1432.x) / length(vec2(dFdx(input_GridUv.x), dFdy(input_GridUv.x)))) - _1439, (min(_1432.y, 1.0 - _1432.y) / length(vec2(dFdx(input_GridUv.y), dFdy(input_GridUv.y)))) - _1439), (min(abs((input_GridUv.x + input_GridUv.y) + 1.0), abs(input_GridUv.x + input_GridUv.y)) / length(vec2(dFdx(_1450), dFdy(_1450)))) - _1439), 0.0, 1.0);
        _2206 = vec4(mix(_2204, _2205.xyz, vec3(_1498)), 1.0 - ((1.0 - _2205.w) * _1498));
    }
    else
    {
        _2206 = _2205;
    }
    vec4 _1522 = _2206 * _65.RoomAlpha;
    vec3 _1524 = _1522.xyz;
    vec3 _2209;
    do
    {
        int _1742 = int(roundEven(_65.DofColorStrength.w));
        if (_1742 == 0)
        {
            _2209 = _1524;
            break;
        }
        float _1752 = length(_65.DofDirectionDistance.xyz);
        if (_1752 <= 9.9999997473787516355514526367188e-05)
        {
            _2209 = _1524;
            break;
        }
        vec3 _1761 = _65.DofDirectionDistance.xyz / vec3(_1752);
        float _1774 = dot(input_WorldPosition - (_65.DofCenterRange.xyz + (_1761 * _65.DofDirectionDistance.w)), _1761);
        float _2207;
        if (_1742 == 2)
        {
            if (_1774 >= 0.0)
            {
                _2209 = _1524;
                break;
            }
            _2207 = -_1774;
        }
        else
        {
            float _2208;
            if (_1742 == 3)
            {
                if (_1774 <= 0.0)
                {
                    _2209 = _1524;
                    break;
                }
                _2208 = _1774;
            }
            else
            {
                _2208 = abs(_1774);
            }
            _2207 = _2208;
        }
        float _1804 = clamp(_2207 / max(_65.DofCenterRange.w, 1.0), 0.0, 1.0);
        if (_1804 <= 0.0)
        {
            _2209 = _1524;
            break;
        }
        _2209 = _1524 * mix(vec3(1.0), _65.DofColorStrength.xyz, vec3(_1804));
        break;
    } while(false);
    vec4 _2161;
    _2161.x = _2209.x;
    _2161.y = _2209.y;
    _2161.z = _2209.z;
    float _1537 = _1522.w;
    vec3 _2219;
    float _2221;
    do
    {
        if (_65.BrushShape == 0)
        {
            _2221 = _1537;
            _2219 = _2161.xyz;
            break;
        }
        vec2 _1853 = input_WorldPosition.xz - _65.BrushCenter.xz;
        float _2213;
        if (_65.BrushShape == 1)
        {
            _2213 = length(_1853);
        }
        else
        {
            _2213 = max(abs(_1853.x), abs(_1853.y));
        }
        float _1878 = (_65.GridLineWidth * 2048.0) / _1050;
        float _1880 = fwidth(_2213);
        float _1888 = step(_2213, _65.BrushCenter.w) * _65.BrushColor.w;
        float _1932 = clamp(1.0 - ((abs(_2213 - _65.BrushCenter.w) / max(_1880, 0.001000000047497451305389404296875)) / max(_1878, 0.001000000047497451305389404296875)), 0.0, 1.0);
        vec3 _1936 = mix(mix(_2161.xyz, clamp(((_2161.xyz + _65.BrushColor.xyz) - ((_2161.xyz * 2.0) * _65.BrushColor.xyz)) + abs(_2161.xyz - _65.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(_1888)), vec3(1.0), vec3(_1932));
        float _1941 = max(max(_1537, _1888), _1932);
        vec3 _2220;
        float _2222;
        if (_65.BrushRotation >= 0.0)
        {
            float _1950 = _65.BrushRotation * 0.0174532942473888397216796875;
            float _1952 = sin(_1950);
            float _1954 = cos(_1950);
            float _1958 = dot(_1853, vec2(_1952, _1954));
            float _1967 = abs(dot(_1853, vec2(-_1954, _1952)));
            float _1969 = fwidth(_1967);
            float _2216;
            if (_65.BrushShape == 1)
            {
                _2216 = _65.BrushCenter.w;
            }
            else
            {
                _2216 = _65.BrushCenter.w / max(abs(_1952), abs(_1954));
            }
            float _2008 = clamp(1.0 - ((_1967 / max(_1969, 0.001000000047497451305389404296875)) / max(_1878 * 0.699999988079071044921875, 0.001000000047497451305389404296875)), 0.0, 1.0) * (step(0.0, _1958) * step(_1958, max(_2216, 1024.0)));
            _2222 = max(_1941, _2008);
            _2220 = mix(_1936, vec3(1.0), vec3(_2008));
        }
        else
        {
            _2222 = _1941;
            _2220 = _1936;
        }
        _2221 = _2222;
        _2219 = _2220;
        break;
    } while(false);
    vec4 _2196 = vec4(_2219, _2221);
    if ((dot(_2196, vec4(1.0)) - 0.0199999995529651641845703125) < 0.0)
    {
        discard;
    }
    _entryPointOutput = _2196;
}
