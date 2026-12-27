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
    bool _133 = (in_var_TEXCOORD2 & 64u) != 0u;
    bool _140;
    if (ViewParams.RoomLightMode >= 0)
    {
        _140 = !_131;
    }
    else
    {
        _140 = false;
    }
    vec4 _160;
    if (_140)
    {
        vec3 _144 = in_var_COLOR.xyz * 2.0;
        vec3 _158;
        if (ViewParams.RoomLightMode == 1)
        {
            _158 = floor(_144 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _157;
            if (ViewParams.RoomLightMode == 2)
            {
                _157 = vec3(dot(_144, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _157 = _144;
            }
            _158 = _157;
        }
        _160 = vec4(_158.x, _158.y, _158.z, in_var_COLOR.w);
    }
    else
    {
        _160 = in_var_COLOR;
    }
    uint _165 = ((in_var_TEXCOORD2 & 63u) | (_131 ? 256u : 0u)) | (_133 ? 512u : 0u);
    uint _171;
    if ((in_var_TEXCOORD2 & 524288u) != 0u)
    {
        _171 = _165 | 1024u;
    }
    else
    {
        _171 = _165;
    }
    vec4 _177;
    if (_131)
    {
        vec4 _176 = _160;
        _176.w = float(_129 & 1u);
        _177 = _176;
    }
    else
    {
        _177 = _160;
    }
    vec4 _372;
    vec2 _373;
    uint _374;
    uvec3 _375;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _186 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 2047u), int(in_var_TEXCOORD2 >> 20u));
        bool _197;
        if (all(greaterThanEqual(_186, ViewParams.HighlightArea.xy)))
        {
            _197 = all(lessThanEqual(_186, ViewParams.HighlightArea.zw));
        }
        else
        {
            _197 = false;
        }
        uint _201;
        if (_197)
        {
            _201 = _171 | 64u;
        }
        else
        {
            _201 = _171;
        }
        uint _243;
        do
        {
            bool _215;
            if (!any(lessThan(_186, ViewParams.SelectionArea.xy)))
            {
                _215 = any(greaterThan(_186, ViewParams.SelectionArea.zw));
            }
            else
            {
                _215 = true;
            }
            if (_215)
            {
                _243 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _243 = 1u;
                break;
            }
            ivec2 _223 = _186 - ViewParams.SelectionArea.xy;
            uint _234 = uint((_223.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _223.x);
            _243 = (SelectionMask._m0[_234 >> 2u] >> (((_234 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _307;
        if (_243 != 0u)
        {
            bool _306;
            do
            {
                if ((_243 & 2u) == 0u)
                {
                    _306 = true;
                    break;
                }
                uint _292;
                if (_131)
                {
                    uint _256 = _129 >> 2u;
                    uint _257 = _256 - 28u;
                    uint _259 = (_257 >> 2u) & 3u;
                    uint _267;
                    if ((_256 & 2u) != 0u)
                    {
                        _267 = _259;
                    }
                    else
                    {
                        _267 = (_259 + 2u) & 3u;
                    }
                    uint _278;
                    if (_256 >= 28u)
                    {
                        _278 = (8u | (_257 >> 4u)) | (_267 << 1u);
                    }
                    else
                    {
                        _278 = (_256 >= 13u) ? 16u : 0u;
                    }
                    _292 = _278;
                }
                else
                {
                    uint _279 = _129 >> 4u;
                    uint _291;
                    if (_279 == 9u)
                    {
                        _291 = 16u;
                    }
                    else
                    {
                        uint _290;
                        if (_279 != 0u)
                        {
                            _290 = 8u | (_279 - 1u);
                        }
                        else
                        {
                            _290 = 0u;
                        }
                        _291 = _290;
                    }
                    _292 = _291;
                }
                bool _305;
                if (_292 != (8u | ((_243 >> 2u) & 7u)))
                {
                    bool _304;
                    if (_292 == 16u)
                    {
                        _304 = (_243 & 32u) != 0u;
                    }
                    else
                    {
                        _304 = false;
                    }
                    _305 = _304;
                }
                else
                {
                    _305 = true;
                }
                _306 = _305;
                break;
            } while(false);
            _307 = _306;
        }
        else
        {
            _307 = false;
        }
        vec4 _368;
        vec2 _369;
        uint _370;
        uvec3 _371;
        if (_307)
        {
            bool _313;
            if (_131)
            {
                _313 = !_133;
            }
            else
            {
                _313 = false;
            }
            vec4 _364;
            vec2 _365;
            uint _366;
            uvec3 _367;
            if (_313)
            {
                uint _323;
                if ((_243 & 64u) != 0u)
                {
                    _323 = 0u;
                }
                else
                {
                    _323 = _129 >> 2u;
                }
                vec3 _355 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_129 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _356 = vec4(_355.x, _355.y, _355.z, _177.w);
                _356.w = float(ViewParams.Arrows[_323].w & 1u);
                _364 = _356;
                _365 = mix(vec2(float(ViewParams.Arrows[_323].x & 65535u), float(ViewParams.Arrows[_323].x >> 16u)), vec2(float(ViewParams.Arrows[_323].y & 65535u), float(ViewParams.Arrows[_323].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _366 = (_201 & 4294967232u) | ViewParams.Arrows[_323].z;
                _367 = uvec3(ViewParams.Arrows[_323].xy, ViewParams.Arrows[_323].w >> 1u);
            }
            else
            {
                _364 = _177;
                _365 = in_var_TEXCOORD0;
                _366 = _201 | 128u;
                _367 = uvec3(0u);
            }
            _368 = _364;
            _369 = _365;
            _370 = _366;
            _371 = _367;
        }
        else
        {
            _368 = _177;
            _369 = in_var_TEXCOORD0;
            _370 = _201;
            _371 = uvec3(0u);
        }
        _372 = _368;
        _373 = _369;
        _374 = _370;
        _375 = _371;
    }
    else
    {
        _372 = _177;
        _373 = in_var_TEXCOORD0;
        _374 = _171;
        _375 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _372;
    out_var_TEXCOORD0 = _373;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _374;
    out_var_TEXCOORD4 = _375;
}

