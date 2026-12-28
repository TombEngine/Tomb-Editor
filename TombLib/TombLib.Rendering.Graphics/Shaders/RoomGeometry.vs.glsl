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
    uint _130 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _132 = (in_var_TEXCOORD2 & 128u) == 0u;
    bool _134 = (in_var_TEXCOORD2 & 64u) != 0u;
    bool _141;
    if (ViewParams.RoomLightMode >= 0)
    {
        _141 = !_132;
    }
    else
    {
        _141 = false;
    }
    vec4 _161;
    if (_141)
    {
        vec3 _145 = in_var_COLOR.xyz * 2.0;
        vec3 _159;
        if (ViewParams.RoomLightMode == 1)
        {
            _159 = floor(_145 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _158;
            if (ViewParams.RoomLightMode == 2)
            {
                _158 = vec3(dot(_145, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _158 = _145;
            }
            _159 = _158;
        }
        _161 = vec4(_159.x, _159.y, _159.z, in_var_COLOR.w);
    }
    else
    {
        _161 = in_var_COLOR;
    }
    uint _166 = ((in_var_TEXCOORD2 & 63u) | (_132 ? 256u : 0u)) | (_134 ? 512u : 0u);
    uint _172;
    if ((in_var_TEXCOORD2 & 4294967040u) == 4294967040u)
    {
        _172 = _166 | 1024u;
    }
    else
    {
        _172 = _166;
    }
    vec4 _178;
    if (_132)
    {
        vec4 _177 = _161;
        _177.w = float(_130 & 1u);
        _178 = _177;
    }
    else
    {
        _178 = _161;
    }
    vec4 _373;
    vec2 _374;
    uint _375;
    uvec3 _376;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _187 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _198;
        if (all(greaterThanEqual(_187, ViewParams.HighlightArea.xy)))
        {
            _198 = all(lessThanEqual(_187, ViewParams.HighlightArea.zw));
        }
        else
        {
            _198 = false;
        }
        uint _202;
        if (_198)
        {
            _202 = _172 | 64u;
        }
        else
        {
            _202 = _172;
        }
        uint _244;
        do
        {
            bool _216;
            if (!any(lessThan(_187, ViewParams.SelectionArea.xy)))
            {
                _216 = any(greaterThan(_187, ViewParams.SelectionArea.zw));
            }
            else
            {
                _216 = true;
            }
            if (_216)
            {
                _244 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _244 = 1u;
                break;
            }
            ivec2 _224 = _187 - ViewParams.SelectionArea.xy;
            uint _235 = uint((_224.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _224.x);
            _244 = (SelectionMask._m0[_235 >> 2u] >> (((_235 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _308;
        if (_244 != 0u)
        {
            bool _307;
            do
            {
                if ((_244 & 2u) == 0u)
                {
                    _307 = true;
                    break;
                }
                uint _293;
                if (_132)
                {
                    uint _257 = _130 >> 2u;
                    uint _258 = _257 - 28u;
                    uint _260 = (_258 >> 2u) & 3u;
                    uint _268;
                    if ((_257 & 2u) != 0u)
                    {
                        _268 = _260;
                    }
                    else
                    {
                        _268 = (_260 + 2u) & 3u;
                    }
                    uint _279;
                    if (_257 >= 28u)
                    {
                        _279 = (8u | (_258 >> 4u)) | (_268 << 1u);
                    }
                    else
                    {
                        _279 = (_257 >= 13u) ? 16u : 0u;
                    }
                    _293 = _279;
                }
                else
                {
                    uint _280 = _130 >> 4u;
                    uint _292;
                    if (_280 == 9u)
                    {
                        _292 = 16u;
                    }
                    else
                    {
                        uint _291;
                        if (_280 != 0u)
                        {
                            _291 = 8u | (_280 - 1u);
                        }
                        else
                        {
                            _291 = 0u;
                        }
                        _292 = _291;
                    }
                    _293 = _292;
                }
                bool _306;
                if (_293 != (8u | ((_244 >> 2u) & 7u)))
                {
                    bool _305;
                    if (_293 == 16u)
                    {
                        _305 = (_244 & 32u) != 0u;
                    }
                    else
                    {
                        _305 = false;
                    }
                    _306 = _305;
                }
                else
                {
                    _306 = true;
                }
                _307 = _306;
                break;
            } while(false);
            _308 = _307;
        }
        else
        {
            _308 = false;
        }
        vec4 _369;
        vec2 _370;
        uint _371;
        uvec3 _372;
        if (_308)
        {
            bool _314;
            if (_132)
            {
                _314 = !_134;
            }
            else
            {
                _314 = false;
            }
            vec4 _365;
            vec2 _366;
            uint _367;
            uvec3 _368;
            if (_314)
            {
                uint _324;
                if ((_244 & 64u) != 0u)
                {
                    _324 = 0u;
                }
                else
                {
                    _324 = _130 >> 2u;
                }
                vec3 _356 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_130 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _357 = vec4(_356.x, _356.y, _356.z, _178.w);
                _357.w = float(ViewParams.Arrows[_324].w & 1u);
                _365 = _357;
                _366 = mix(vec2(float(ViewParams.Arrows[_324].x & 65535u), float(ViewParams.Arrows[_324].x >> 16u)), vec2(float(ViewParams.Arrows[_324].y & 65535u), float(ViewParams.Arrows[_324].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _367 = (_202 & 4294967232u) | ViewParams.Arrows[_324].z;
                _368 = uvec3(ViewParams.Arrows[_324].xy, ViewParams.Arrows[_324].w >> 1u);
            }
            else
            {
                _365 = _178;
                _366 = in_var_TEXCOORD0;
                _367 = _202 | 128u;
                _368 = uvec3(0u);
            }
            _369 = _365;
            _370 = _366;
            _371 = _367;
            _372 = _368;
        }
        else
        {
            _369 = _178;
            _370 = in_var_TEXCOORD0;
            _371 = _202;
            _372 = uvec3(0u);
        }
        _373 = _369;
        _374 = _370;
        _375 = _371;
        _376 = _372;
    }
    else
    {
        _373 = _178;
        _374 = in_var_TEXCOORD0;
        _375 = _172;
        _376 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _373;
    out_var_TEXCOORD0 = _374;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _375;
    out_var_TEXCOORD4 = _376;
}
