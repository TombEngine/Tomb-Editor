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
    uint _133 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _135 = (in_var_TEXCOORD2 & 128u) == 0u;
    bool _137 = (in_var_TEXCOORD2 & 192u) == 192u;
    bool _138 = !_137;
    bool _143;
    if (_138)
    {
        _143 = (in_var_TEXCOORD2 & 64u) != 0u;
    }
    else
    {
        _143 = false;
    }
    bool _150;
    if (ViewParams.RoomLightMode >= 0)
    {
        _150 = !_135;
    }
    else
    {
        _150 = false;
    }
    vec4 _170;
    if (_150)
    {
        vec3 _154 = in_var_COLOR.xyz * 2.0;
        vec3 _168;
        if (ViewParams.RoomLightMode == 1)
        {
            _168 = floor(_154 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _167;
            if (ViewParams.RoomLightMode == 2)
            {
                _167 = vec3(dot(_154, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _167 = _154;
            }
            _168 = _167;
        }
        _170 = vec4(_168.x, _168.y, _168.z, in_var_COLOR.w);
    }
    else
    {
        _170 = in_var_COLOR;
    }
    uint _177 = (((in_var_TEXCOORD2 & 63u) | (_135 ? 256u : 0u)) | (_143 ? 512u : 0u)) | (_137 ? 1024u : 0u);
    bool _182;
    if (_137)
    {
        _182 = (in_var_TEXCOORD2 & 4294967040u) == 4294967040u;
    }
    else
    {
        _182 = false;
    }
    bool _186;
    if (_182)
    {
        _186 = _133 > 15u;
    }
    else
    {
        _186 = false;
    }
    uint _190;
    if (_186)
    {
        _190 = _177 | 2048u;
    }
    else
    {
        _190 = _177;
    }
    vec4 _196;
    if (_135)
    {
        vec4 _195 = _170;
        _195.w = float(_133 & 1u);
        _196 = _195;
    }
    else
    {
        _196 = _170;
    }
    vec4 _396;
    vec2 _397;
    uint _398;
    uvec3 _399;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _205 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _213;
        if (_138)
        {
            _213 = all(greaterThanEqual(_205, ViewParams.HighlightArea.xy));
        }
        else
        {
            _213 = false;
        }
        bool _221;
        if (_213)
        {
            _221 = all(lessThanEqual(_205, ViewParams.HighlightArea.zw));
        }
        else
        {
            _221 = false;
        }
        uint _225;
        if (_221)
        {
            _225 = _190 | 64u;
        }
        else
        {
            _225 = _190;
        }
        uint _267;
        do
        {
            bool _239;
            if (!any(lessThan(_205, ViewParams.SelectionArea.xy)))
            {
                _239 = any(greaterThan(_205, ViewParams.SelectionArea.zw));
            }
            else
            {
                _239 = true;
            }
            if (_239)
            {
                _267 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _267 = 1u;
                break;
            }
            ivec2 _247 = _205 - ViewParams.SelectionArea.xy;
            uint _258 = uint((_247.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _247.x);
            _267 = (SelectionMask._m0[_258 >> 2u] >> (((_258 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _331;
        if (_267 != 0u)
        {
            bool _330;
            do
            {
                if ((_267 & 2u) == 0u)
                {
                    _330 = true;
                    break;
                }
                uint _316;
                if (_135)
                {
                    uint _280 = _133 >> 2u;
                    uint _281 = _280 - 28u;
                    uint _283 = (_281 >> 2u) & 3u;
                    uint _291;
                    if ((_280 & 2u) != 0u)
                    {
                        _291 = _283;
                    }
                    else
                    {
                        _291 = (_283 + 2u) & 3u;
                    }
                    uint _302;
                    if (_280 >= 28u)
                    {
                        _302 = (8u | (_281 >> 4u)) | (_291 << 1u);
                    }
                    else
                    {
                        _302 = (_280 >= 13u) ? 16u : 0u;
                    }
                    _316 = _302;
                }
                else
                {
                    uint _303 = _133 >> 4u;
                    uint _315;
                    if (_303 == 9u)
                    {
                        _315 = 16u;
                    }
                    else
                    {
                        uint _314;
                        if (_303 != 0u)
                        {
                            _314 = 8u | (_303 - 1u);
                        }
                        else
                        {
                            _314 = 0u;
                        }
                        _315 = _314;
                    }
                    _316 = _315;
                }
                bool _329;
                if (_316 != (8u | ((_267 >> 2u) & 7u)))
                {
                    bool _328;
                    if (_316 == 16u)
                    {
                        _328 = (_267 & 32u) != 0u;
                    }
                    else
                    {
                        _328 = false;
                    }
                    _329 = _328;
                }
                else
                {
                    _329 = true;
                }
                _330 = _329;
                break;
            } while(false);
            _331 = _330;
        }
        else
        {
            _331 = false;
        }
        vec4 _392;
        vec2 _393;
        uint _394;
        uvec3 _395;
        if (_331)
        {
            bool _337;
            if (_135)
            {
                _337 = !_143;
            }
            else
            {
                _337 = false;
            }
            vec4 _388;
            vec2 _389;
            uint _390;
            uvec3 _391;
            if (_337)
            {
                uint _347;
                if ((_267 & 64u) != 0u)
                {
                    _347 = 0u;
                }
                else
                {
                    _347 = _133 >> 2u;
                }
                vec3 _379 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_133 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _380 = vec4(_379.x, _379.y, _379.z, _196.w);
                _380.w = float(ViewParams.Arrows[_347].w & 1u);
                _388 = _380;
                _389 = mix(vec2(float(ViewParams.Arrows[_347].x & 65535u), float(ViewParams.Arrows[_347].x >> 16u)), vec2(float(ViewParams.Arrows[_347].y & 65535u), float(ViewParams.Arrows[_347].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _390 = (_225 & 4294967232u) | ViewParams.Arrows[_347].z;
                _391 = uvec3(ViewParams.Arrows[_347].xy, ViewParams.Arrows[_347].w >> 1u);
            }
            else
            {
                _388 = _196;
                _389 = in_var_TEXCOORD0;
                _390 = _225 | 128u;
                _391 = uvec3(0u);
            }
            _392 = _388;
            _393 = _389;
            _394 = _390;
            _395 = _391;
        }
        else
        {
            _392 = _196;
            _393 = in_var_TEXCOORD0;
            _394 = _225;
            _395 = uvec3(0u);
        }
        _396 = _392;
        _397 = _393;
        _398 = _394;
        _399 = _395;
    }
    else
    {
        _396 = _196;
        _397 = in_var_TEXCOORD0;
        _398 = _190;
        _399 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _396;
    out_var_TEXCOORD0 = _397;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _398;
    out_var_TEXCOORD4 = _399;
}
