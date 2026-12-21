#version 430
#ifdef GL_ARB_shader_draw_parameters
#extension GL_ARB_shader_draw_parameters : enable
#endif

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
} _42;

layout(binding = 3, std430) readonly buffer SelectionMask
{
    uint _data[];
} SelectionMask_1;

layout(location = 0) in vec3 input_PositionWS;
layout(location = 1) in vec4 input_Color;
layout(location = 2) in vec2 input_Uv;
layout(location = 3) in vec2 input_GridUv;
layout(location = 4) in uint input_Layer;
#ifdef GL_ARB_shader_draw_parameters
#define SPIRV_Cross_BaseInstance gl_BaseInstanceARB
#else
uniform int SPIRV_Cross_BaseInstance;
#endif
layout(location = 0) out vec4 _entryPointOutput_Color;
layout(location = 1) out vec2 _entryPointOutput_Uv;
layout(location = 2) out vec2 _entryPointOutput_GridUv;
layout(location = 3) out vec3 _entryPointOutput_WorldPosition;
layout(location = 4) flat out uint _entryPointOutput_Layer;
layout(location = 5) flat out uvec3 _entryPointOutput_Arrow;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec4 _468 = input_Color;
    vec4 _1016;
    if (_42.RoomLightMode >= 0)
    {
        vec3 _568 = _468.xyz * 2.0;
        vec3 _1012;
        if (_42.RoomLightMode == 1)
        {
            _1012 = floor(_568 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _1013;
            if (_42.RoomLightMode == 2)
            {
                _1013 = vec3(dot(_568, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _1013 = _568;
            }
            _1012 = _1013;
        }
        vec4 _974 = _468;
        _974.x = _1012.x;
        _974.y = _1012.y;
        _974.z = _1012.z;
        _1016 = _974;
    }
    else
    {
        _1016 = _468;
    }
    uint _607 = input_Layer & 63u;
    uint _614 = uint((_468.w * 255.0) + 0.5);
    vec4 _1045;
    if (_42.GridEnabled >= 0.5)
    {
        vec4 _981 = _1016;
        _981.w = float(_614 & 1u);
        _1045 = _981;
    }
    else
    {
        _1045 = _1016;
    }
    uvec3 _1025;
    uint _1033;
    vec2 _1036;
    vec4 _1044;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _636 = ivec2(int((input_Layer >> uint(8)) & 4095u), int(input_Layer >> uint(20)));
        uint _1023;
        if (all(greaterThanEqual(_636, _42.HighlightArea.xy)) && all(lessThanEqual(_636, _42.HighlightArea.zw)))
        {
            _1023 = _607 | 64u;
        }
        else
        {
            _1023 = _607;
        }
        uint _1018;
        do
        {
            if (any(lessThan(_636, _42.SelectionArea.xy)) || any(greaterThan(_636, _42.SelectionArea.zw)))
            {
                _1018 = 0u;
                break;
            }
            if (_42.SelectionMasked == 0u)
            {
                _1018 = 1u;
                break;
            }
            ivec2 _792 = _636 - _42.SelectionArea.xy;
            uint _805 = uint((_792.y * ((_42.SelectionArea.z - _42.SelectionArea.x) + 1)) + _792.x);
            _1018 = (SelectionMask_1._data[_805 >> uint(2)] >> ((_805 & 3u) * 8u)) & 255u;
            break;
        } while(false);
        bool _1020;
        do
        {
            if ((_1018 & 2u) == 0u)
            {
                _1020 = true;
                break;
            }
            uint _1019;
            if (_42.GridEnabled >= 0.5)
            {
                uint _838 = _614 >> uint(2);
                uint _840 = _838 - 28u;
                uint _843 = (_840 >> uint(2)) & 3u;
                _1019 = (_838 >= 28u) ? ((8u | (_840 >> uint(4))) | ((((_840 & 2u) != 0u) ? _843 : ((_843 + 2u) & 3u)) << uint(1))) : ((_838 >= 13u) ? 16u : 0u);
            }
            else
            {
                uint _866 = _614 >> uint(4);
                _1019 = (_866 == 9u) ? 16u : ((_866 != 0u) ? (8u | (_866 - 1u)) : 0u);
            }
            _1020 = (_1019 == (8u | ((_1018 >> uint(2)) & 7u))) || ((_1019 == 16u) && ((_1018 & 32u) != 0u));
            break;
        } while(false);
        uvec3 _1027;
        uint _1034;
        vec2 _1038;
        vec4 _1046;
        if ((_1018 != 0u) && _1020)
        {
            uvec3 _1032;
            uint _1035;
            vec2 _1043;
            vec4 _1051;
            if (_42.GridEnabled >= 0.5)
            {
                uint _674 = ((_1018 & 64u) != 0u) ? 0u : (_614 >> uint(2));
                _1051 = vec4(floor((clamp(_42.LightingAndOutline.yzw * (((_614 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125), float(_42.Arrows[_674].w & 1u));
                _1043 = mix(vec2(float(_42.Arrows[_674].x & 65535u), float(_42.Arrows[_674].x >> uint(16))), vec2(float(_42.Arrows[_674].y & 65535u), float(_42.Arrows[_674].y >> uint(16))), abs(input_GridUv)) * vec2(1.525902189314365386962890625e-05);
                _1035 = (_1023 & 64u) | _42.Arrows[_674].z;
                _1032 = uvec3(_42.Arrows[_674].xy, _42.Arrows[_674].w >> uint(1));
            }
            else
            {
                _1051 = _1045;
                _1043 = input_Uv;
                _1035 = _1023 | (input_Layer & 128u);
                _1032 = uvec3(0u);
            }
            _1046 = _1051;
            _1038 = _1043;
            _1034 = _1035;
            _1027 = _1032;
        }
        else
        {
            _1046 = _1045;
            _1038 = input_Uv;
            _1034 = _1023;
            _1027 = uvec3(0u);
        }
        _1044 = _1046;
        _1036 = _1038;
        _1033 = _1034;
        _1025 = _1027;
    }
    else
    {
        _1044 = _1045;
        _1036 = input_Uv;
        _1033 = _607;
        _1025 = uvec3(0u);
    }
    gl_Position = vec4(input_PositionWS, 1.0) * spvWorkaroundRowMajor(_42.ViewProjection);
    _entryPointOutput_Color = _1044;
    _entryPointOutput_Uv = _1036;
    _entryPointOutput_GridUv = input_GridUv;
    _entryPointOutput_WorldPosition = input_PositionWS;
    _entryPointOutput_Layer = _1033;
    _entryPointOutput_Arrow = _1025;
}
