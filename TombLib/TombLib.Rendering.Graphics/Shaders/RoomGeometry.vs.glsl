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
    uint _127 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _129 = (in_var_TEXCOORD2 & 128u) == 0u;
    bool _131 = (in_var_TEXCOORD2 & 64u) != 0u;
    bool _138;
    if (ViewParams.RoomLightMode >= 0)
    {
        _138 = !_129;
    }
    else
    {
        _138 = false;
    }
    vec4 _158;
    if (_138)
    {
        vec3 _142 = in_var_COLOR.xyz * 2.0;
        vec3 _156;
        if (ViewParams.RoomLightMode == 1)
        {
            _156 = floor(_142 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _155;
            if (ViewParams.RoomLightMode == 2)
            {
                _155 = vec3(dot(_142, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _155 = _142;
            }
            _156 = _155;
        }
        _158 = vec4(_156.x, _156.y, _156.z, in_var_COLOR.w);
    }
    else
    {
        _158 = in_var_COLOR;
    }
    uint _163 = ((in_var_TEXCOORD2 & 63u) | (_129 ? 256u : 0u)) | (_131 ? 512u : 0u);
    vec4 _169;
    if (_129)
    {
        vec4 _168 = _158;
        _168.w = float(_127 & 1u);
        _169 = _168;
    }
    else
    {
        _169 = _158;
    }
    vec4 _364;
    vec2 _365;
    uint _366;
    uvec3 _367;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _178 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _189;
        if (all(greaterThanEqual(_178, ViewParams.HighlightArea.xy)))
        {
            _189 = all(lessThanEqual(_178, ViewParams.HighlightArea.zw));
        }
        else
        {
            _189 = false;
        }
        uint _193;
        if (_189)
        {
            _193 = _163 | 64u;
        }
        else
        {
            _193 = _163;
        }
        uint _235;
        do
        {
            bool _207;
            if (!any(lessThan(_178, ViewParams.SelectionArea.xy)))
            {
                _207 = any(greaterThan(_178, ViewParams.SelectionArea.zw));
            }
            else
            {
                _207 = true;
            }
            if (_207)
            {
                _235 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _235 = 1u;
                break;
            }
            ivec2 _215 = _178 - ViewParams.SelectionArea.xy;
            uint _226 = uint((_215.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _215.x);
            _235 = (SelectionMask._m0[_226 >> 2u] >> (((_226 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _299;
        if (_235 != 0u)
        {
            bool _298;
            do
            {
                if ((_235 & 2u) == 0u)
                {
                    _298 = true;
                    break;
                }
                uint _284;
                if (_129)
                {
                    uint _248 = _127 >> 2u;
                    uint _249 = _248 - 28u;
                    uint _251 = (_249 >> 2u) & 3u;
                    uint _259;
                    if ((_248 & 2u) != 0u)
                    {
                        _259 = _251;
                    }
                    else
                    {
                        _259 = (_251 + 2u) & 3u;
                    }
                    uint _270;
                    if (_248 >= 28u)
                    {
                        _270 = (8u | (_249 >> 4u)) | (_259 << 1u);
                    }
                    else
                    {
                        _270 = (_248 >= 13u) ? 16u : 0u;
                    }
                    _284 = _270;
                }
                else
                {
                    uint _271 = _127 >> 4u;
                    uint _283;
                    if (_271 == 9u)
                    {
                        _283 = 16u;
                    }
                    else
                    {
                        uint _282;
                        if (_271 != 0u)
                        {
                            _282 = 8u | (_271 - 1u);
                        }
                        else
                        {
                            _282 = 0u;
                        }
                        _283 = _282;
                    }
                    _284 = _283;
                }
                bool _297;
                if (_284 != (8u | ((_235 >> 2u) & 7u)))
                {
                    bool _296;
                    if (_284 == 16u)
                    {
                        _296 = (_235 & 32u) != 0u;
                    }
                    else
                    {
                        _296 = false;
                    }
                    _297 = _296;
                }
                else
                {
                    _297 = true;
                }
                _298 = _297;
                break;
            } while(false);
            _299 = _298;
        }
        else
        {
            _299 = false;
        }
        vec4 _360;
        vec2 _361;
        uint _362;
        uvec3 _363;
        if (_299)
        {
            bool _305;
            if (_129)
            {
                _305 = !_131;
            }
            else
            {
                _305 = false;
            }
            vec4 _356;
            vec2 _357;
            uint _358;
            uvec3 _359;
            if (_305)
            {
                uint _315;
                if ((_235 & 64u) != 0u)
                {
                    _315 = 0u;
                }
                else
                {
                    _315 = _127 >> 2u;
                }
                vec3 _347 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_127 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _348 = vec4(_347.x, _347.y, _347.z, _169.w);
                _348.w = float(ViewParams.Arrows[_315].w & 1u);
                _356 = _348;
                _357 = mix(vec2(float(ViewParams.Arrows[_315].x & 65535u), float(ViewParams.Arrows[_315].x >> 16u)), vec2(float(ViewParams.Arrows[_315].y & 65535u), float(ViewParams.Arrows[_315].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _358 = (_193 & 4294967232u) | ViewParams.Arrows[_315].z;
                _359 = uvec3(ViewParams.Arrows[_315].xy, ViewParams.Arrows[_315].w >> 1u);
            }
            else
            {
                _356 = _169;
                _357 = in_var_TEXCOORD0;
                _358 = _193 | 128u;
                _359 = uvec3(0u);
            }
            _360 = _356;
            _361 = _357;
            _362 = _358;
            _363 = _359;
        }
        else
        {
            _360 = _169;
            _361 = in_var_TEXCOORD0;
            _362 = _193;
            _363 = uvec3(0u);
        }
        _364 = _360;
        _365 = _361;
        _366 = _362;
        _367 = _363;
    }
    else
    {
        _364 = _169;
        _365 = in_var_TEXCOORD0;
        _366 = _163;
        _367 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _364;
    out_var_TEXCOORD0 = _365;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _366;
    out_var_TEXCOORD4 = _367;
}
