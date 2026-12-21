#version 430
#ifdef GL_ARB_shader_draw_parameters
#extension GL_ARB_shader_draw_parameters : enable
#endif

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

layout(binding = 3, std430) readonly buffer type_StructuredBuffer_uint
{
    uint _m0[];
} SelectionMask;

layout(location = 0) in vec3 in_var_POSITION;
layout(location = 1) in vec4 in_var_COLOR;
layout(location = 2) in vec2 in_var_TEXCOORD0;
layout(location = 3) in vec2 in_var_TEXCOORD1;
layout(location = 4) in uint in_var_TEXCOORD2;
#ifdef GL_ARB_shader_draw_parameters
#define SPIRV_Cross_BaseInstance gl_BaseInstanceARB
#else
uniform int SPIRV_Cross_BaseInstance;
#endif
layout(location = 0) out vec4 out_var_COLOR;
layout(location = 1) out vec2 out_var_TEXCOORD0;
layout(location = 2) out vec2 out_var_TEXCOORD1;
layout(location = 3) out vec3 out_var_TEXCOORD2;
layout(location = 4) flat out uint out_var_TEXCOORD3;
layout(location = 5) flat out uvec3 out_var_TEXCOORD4;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec4 _144;
    if (ViewParams.RoomLightMode >= 0)
    {
        vec3 _128 = in_var_COLOR.xyz * 2.0;
        vec3 _142;
        if (ViewParams.RoomLightMode == 1)
        {
            _142 = floor(_128 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _141;
            if (ViewParams.RoomLightMode == 2)
            {
                _141 = vec3(dot(_128, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _141 = _128;
            }
            _142 = _141;
        }
        _144 = vec4(_142.x, _142.y, _142.z, in_var_COLOR.w);
    }
    else
    {
        _144 = in_var_COLOR;
    }
    uint _145 = in_var_TEXCOORD2 & 63u;
    uint _149 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _152 = ViewParams.GridEnabled >= 0.5;
    vec4 _158;
    if (_152)
    {
        vec4 _157 = _144;
        _157.w = float(_149 & 1u);
        _158 = _157;
    }
    else
    {
        _158 = _144;
    }
    vec4 _350;
    vec2 _351;
    uint _352;
    uvec3 _353;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _167 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _178;
        if (all(greaterThanEqual(_167, ViewParams.HighlightArea.xy)))
        {
            _178 = all(lessThanEqual(_167, ViewParams.HighlightArea.zw));
        }
        else
        {
            _178 = false;
        }
        uint _182;
        if (_178)
        {
            _182 = _145 | 64u;
        }
        else
        {
            _182 = _145;
        }
        uint _224;
        do
        {
            bool _196;
            if (!any(lessThan(_167, ViewParams.SelectionArea.xy)))
            {
                _196 = any(greaterThan(_167, ViewParams.SelectionArea.zw));
            }
            else
            {
                _196 = true;
            }
            if (_196)
            {
                _224 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _224 = 1u;
                break;
            }
            ivec2 _204 = _167 - ViewParams.SelectionArea.xy;
            uint _215 = uint((_204.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _204.x);
            _224 = (SelectionMask._m0[_215 >> 2u] >> (((_215 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _288;
        if (_224 != 0u)
        {
            bool _287;
            do
            {
                if ((_224 & 2u) == 0u)
                {
                    _287 = true;
                    break;
                }
                uint _273;
                if (_152)
                {
                    uint _237 = _149 >> 2u;
                    uint _238 = _237 - 28u;
                    uint _240 = (_238 >> 2u) & 3u;
                    uint _248;
                    if ((_237 & 2u) != 0u)
                    {
                        _248 = _240;
                    }
                    else
                    {
                        _248 = (_240 + 2u) & 3u;
                    }
                    uint _259;
                    if (_237 >= 28u)
                    {
                        _259 = (8u | (_238 >> 4u)) | (_248 << 1u);
                    }
                    else
                    {
                        _259 = (_237 >= 13u) ? 16u : 0u;
                    }
                    _273 = _259;
                }
                else
                {
                    uint _260 = _149 >> 4u;
                    uint _272;
                    if (_260 == 9u)
                    {
                        _272 = 16u;
                    }
                    else
                    {
                        uint _271;
                        if (_260 != 0u)
                        {
                            _271 = 8u | (_260 - 1u);
                        }
                        else
                        {
                            _271 = 0u;
                        }
                        _272 = _271;
                    }
                    _273 = _272;
                }
                bool _286;
                if (_273 != (8u | ((_224 >> 2u) & 7u)))
                {
                    bool _285;
                    if (_273 == 16u)
                    {
                        _285 = (_224 & 32u) != 0u;
                    }
                    else
                    {
                        _285 = false;
                    }
                    _286 = _285;
                }
                else
                {
                    _286 = true;
                }
                _287 = _286;
                break;
            } while(false);
            _288 = _287;
        }
        else
        {
            _288 = false;
        }
        vec4 _346;
        vec2 _347;
        uint _348;
        uvec3 _349;
        if (_288)
        {
            vec4 _342;
            vec2 _343;
            uint _344;
            uvec3 _345;
            if (_152)
            {
                uint _300;
                if ((_224 & 64u) != 0u)
                {
                    _300 = 0u;
                }
                else
                {
                    _300 = _149 >> 2u;
                }
                vec3 _332 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_149 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _333 = vec4(_332.x, _332.y, _332.z, _158.w);
                _333.w = float(ViewParams.Arrows[_300].w & 1u);
                _342 = _333;
                _343 = mix(vec2(float(ViewParams.Arrows[_300].x & 65535u), float(ViewParams.Arrows[_300].x >> 16u)), vec2(float(ViewParams.Arrows[_300].y & 65535u), float(ViewParams.Arrows[_300].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _344 = (_182 & 64u) | ViewParams.Arrows[_300].z;
                _345 = uvec3(ViewParams.Arrows[_300].xy, ViewParams.Arrows[_300].w >> 1u);
            }
            else
            {
                _342 = _158;
                _343 = in_var_TEXCOORD0;
                _344 = _182 | (in_var_TEXCOORD2 & 128u);
                _345 = uvec3(0u);
            }
            _346 = _342;
            _347 = _343;
            _348 = _344;
            _349 = _345;
        }
        else
        {
            _346 = _158;
            _347 = in_var_TEXCOORD0;
            _348 = _182;
            _349 = uvec3(0u);
        }
        _350 = _346;
        _351 = _347;
        _352 = _348;
        _353 = _349;
    }
    else
    {
        _350 = _158;
        _351 = in_var_TEXCOORD0;
        _352 = _145;
        _353 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _350;
    out_var_TEXCOORD0 = _351;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _352;
    out_var_TEXCOORD4 = _353;
}

