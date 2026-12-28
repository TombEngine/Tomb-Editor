#version 430
#ifdef GL_ARB_shader_draw_parameters
#extension GL_ARB_shader_draw_parameters : enable
#endif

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
    uint _129 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _131 = (in_var_TEXCOORD2 & 128u) == 0u;
    bool _133 = (in_var_TEXCOORD2 & 192u) == 192u;
    bool _134 = !_133;
    bool _139;
    if (_134)
    {
        _139 = (in_var_TEXCOORD2 & 64u) != 0u;
    }
    else
    {
        _139 = false;
    }
    bool _146;
    if (ViewParams.RoomLightMode >= 0)
    {
        _146 = !_131;
    }
    else
    {
        _146 = false;
    }
    vec4 _166;
    if (_146)
    {
        vec3 _150 = in_var_COLOR.xyz * 2.0;
        vec3 _164;
        if (ViewParams.RoomLightMode == 1)
        {
            _164 = floor(_150 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _163;
            if (ViewParams.RoomLightMode == 2)
            {
                _163 = vec3(dot(_150, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _163 = _150;
            }
            _164 = _163;
        }
        _166 = vec4(_164.x, _164.y, _164.z, in_var_COLOR.w);
    }
    else
    {
        _166 = in_var_COLOR;
    }
    uint _173 = (((in_var_TEXCOORD2 & 63u) | (_131 ? 256u : 0u)) | (_139 ? 512u : 0u)) | (_133 ? 1024u : 0u);
    vec4 _179;
    if (_131)
    {
        vec4 _178 = _166;
        _178.w = float(_129 & 1u);
        _179 = _178;
    }
    else
    {
        _179 = _166;
    }
    vec4 _379;
    vec2 _380;
    uint _381;
    uvec3 _382;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _188 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _196;
        if (_134)
        {
            _196 = all(greaterThanEqual(_188, ViewParams.HighlightArea.xy));
        }
        else
        {
            _196 = false;
        }
        bool _204;
        if (_196)
        {
            _204 = all(lessThanEqual(_188, ViewParams.HighlightArea.zw));
        }
        else
        {
            _204 = false;
        }
        uint _208;
        if (_204)
        {
            _208 = _173 | 64u;
        }
        else
        {
            _208 = _173;
        }
        uint _250;
        do
        {
            bool _222;
            if (!any(lessThan(_188, ViewParams.SelectionArea.xy)))
            {
                _222 = any(greaterThan(_188, ViewParams.SelectionArea.zw));
            }
            else
            {
                _222 = true;
            }
            if (_222)
            {
                _250 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _250 = 1u;
                break;
            }
            ivec2 _230 = _188 - ViewParams.SelectionArea.xy;
            uint _241 = uint((_230.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _230.x);
            _250 = (SelectionMask._m0[_241 >> 2u] >> (((_241 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _314;
        if (_250 != 0u)
        {
            bool _313;
            do
            {
                if ((_250 & 2u) == 0u)
                {
                    _313 = true;
                    break;
                }
                uint _299;
                if (_131)
                {
                    uint _263 = _129 >> 2u;
                    uint _264 = _263 - 28u;
                    uint _266 = (_264 >> 2u) & 3u;
                    uint _274;
                    if ((_263 & 2u) != 0u)
                    {
                        _274 = _266;
                    }
                    else
                    {
                        _274 = (_266 + 2u) & 3u;
                    }
                    uint _285;
                    if (_263 >= 28u)
                    {
                        _285 = (8u | (_264 >> 4u)) | (_274 << 1u);
                    }
                    else
                    {
                        _285 = (_263 >= 13u) ? 16u : 0u;
                    }
                    _299 = _285;
                }
                else
                {
                    uint _286 = _129 >> 4u;
                    uint _298;
                    if (_286 == 9u)
                    {
                        _298 = 16u;
                    }
                    else
                    {
                        uint _297;
                        if (_286 != 0u)
                        {
                            _297 = 8u | (_286 - 1u);
                        }
                        else
                        {
                            _297 = 0u;
                        }
                        _298 = _297;
                    }
                    _299 = _298;
                }
                bool _312;
                if (_299 != (8u | ((_250 >> 2u) & 7u)))
                {
                    bool _311;
                    if (_299 == 16u)
                    {
                        _311 = (_250 & 32u) != 0u;
                    }
                    else
                    {
                        _311 = false;
                    }
                    _312 = _311;
                }
                else
                {
                    _312 = true;
                }
                _313 = _312;
                break;
            } while(false);
            _314 = _313;
        }
        else
        {
            _314 = false;
        }
        vec4 _375;
        vec2 _376;
        uint _377;
        uvec3 _378;
        if (_314)
        {
            bool _320;
            if (_131)
            {
                _320 = !_139;
            }
            else
            {
                _320 = false;
            }
            vec4 _371;
            vec2 _372;
            uint _373;
            uvec3 _374;
            if (_320)
            {
                uint _330;
                if ((_250 & 64u) != 0u)
                {
                    _330 = 0u;
                }
                else
                {
                    _330 = _129 >> 2u;
                }
                vec3 _362 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_129 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _363 = vec4(_362.x, _362.y, _362.z, _179.w);
                _363.w = float(ViewParams.Arrows[_330].w & 1u);
                _371 = _363;
                _372 = mix(vec2(float(ViewParams.Arrows[_330].x & 65535u), float(ViewParams.Arrows[_330].x >> 16u)), vec2(float(ViewParams.Arrows[_330].y & 65535u), float(ViewParams.Arrows[_330].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _373 = (_208 & 4294967232u) | ViewParams.Arrows[_330].z;
                _374 = uvec3(ViewParams.Arrows[_330].xy, ViewParams.Arrows[_330].w >> 1u);
            }
            else
            {
                _371 = _179;
                _372 = in_var_TEXCOORD0;
                _373 = _208 | 128u;
                _374 = uvec3(0u);
            }
            _375 = _371;
            _376 = _372;
            _377 = _373;
            _378 = _374;
        }
        else
        {
            _375 = _179;
            _376 = in_var_TEXCOORD0;
            _377 = _208;
            _378 = uvec3(0u);
        }
        _379 = _375;
        _380 = _376;
        _381 = _377;
        _382 = _378;
    }
    else
    {
        _379 = _179;
        _380 = in_var_TEXCOORD0;
        _381 = _173;
        _382 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _379;
    out_var_TEXCOORD0 = _380;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _381;
    out_var_TEXCOORD4 = _382;
}
