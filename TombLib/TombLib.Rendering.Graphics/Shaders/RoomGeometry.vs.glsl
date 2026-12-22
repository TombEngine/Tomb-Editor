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
    uint _126 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _134;
    if (ViewParams.RoomLightMode >= 0)
    {
        _134 = (_126 & 15u) < 13u;
    }
    else
    {
        _134 = false;
    }
    vec4 _154;
    if (_134)
    {
        vec3 _138 = in_var_COLOR.xyz * 2.0;
        vec3 _152;
        if (ViewParams.RoomLightMode == 1)
        {
            _152 = floor(_138 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _151;
            if (ViewParams.RoomLightMode == 2)
            {
                _151 = vec3(dot(_138, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _151 = _138;
            }
            _152 = _151;
        }
        _154 = vec4(_152.x, _152.y, _152.z, in_var_COLOR.w);
    }
    else
    {
        _154 = in_var_COLOR;
    }
    uint _155 = in_var_TEXCOORD2 & 63u;
    bool _158 = ViewParams.GridEnabled >= 0.5;
    vec4 _164;
    if (_158)
    {
        vec4 _163 = _154;
        _163.w = float(_126 & 1u);
        _164 = _163;
    }
    else
    {
        _164 = _154;
    }
    vec4 _356;
    vec2 _357;
    uint _358;
    uvec3 _359;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _173 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _184;
        if (all(greaterThanEqual(_173, ViewParams.HighlightArea.xy)))
        {
            _184 = all(lessThanEqual(_173, ViewParams.HighlightArea.zw));
        }
        else
        {
            _184 = false;
        }
        uint _188;
        if (_184)
        {
            _188 = _155 | 64u;
        }
        else
        {
            _188 = _155;
        }
        uint _230;
        do
        {
            bool _202;
            if (!any(lessThan(_173, ViewParams.SelectionArea.xy)))
            {
                _202 = any(greaterThan(_173, ViewParams.SelectionArea.zw));
            }
            else
            {
                _202 = true;
            }
            if (_202)
            {
                _230 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _230 = 1u;
                break;
            }
            ivec2 _210 = _173 - ViewParams.SelectionArea.xy;
            uint _221 = uint((_210.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _210.x);
            _230 = (SelectionMask._m0[_221 >> 2u] >> (((_221 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _294;
        if (_230 != 0u)
        {
            bool _293;
            do
            {
                if ((_230 & 2u) == 0u)
                {
                    _293 = true;
                    break;
                }
                uint _279;
                if (_158)
                {
                    uint _243 = _126 >> 2u;
                    uint _244 = _243 - 28u;
                    uint _246 = (_244 >> 2u) & 3u;
                    uint _254;
                    if ((_243 & 2u) != 0u)
                    {
                        _254 = _246;
                    }
                    else
                    {
                        _254 = (_246 + 2u) & 3u;
                    }
                    uint _265;
                    if (_243 >= 28u)
                    {
                        _265 = (8u | (_244 >> 4u)) | (_254 << 1u);
                    }
                    else
                    {
                        _265 = (_243 >= 13u) ? 16u : 0u;
                    }
                    _279 = _265;
                }
                else
                {
                    uint _266 = _126 >> 4u;
                    uint _278;
                    if (_266 == 9u)
                    {
                        _278 = 16u;
                    }
                    else
                    {
                        uint _277;
                        if (_266 != 0u)
                        {
                            _277 = 8u | (_266 - 1u);
                        }
                        else
                        {
                            _277 = 0u;
                        }
                        _278 = _277;
                    }
                    _279 = _278;
                }
                bool _292;
                if (_279 != (8u | ((_230 >> 2u) & 7u)))
                {
                    bool _291;
                    if (_279 == 16u)
                    {
                        _291 = (_230 & 32u) != 0u;
                    }
                    else
                    {
                        _291 = false;
                    }
                    _292 = _291;
                }
                else
                {
                    _292 = true;
                }
                _293 = _292;
                break;
            } while(false);
            _294 = _293;
        }
        else
        {
            _294 = false;
        }
        vec4 _352;
        vec2 _353;
        uint _354;
        uvec3 _355;
        if (_294)
        {
            vec4 _348;
            vec2 _349;
            uint _350;
            uvec3 _351;
            if (_158)
            {
                uint _306;
                if ((_230 & 64u) != 0u)
                {
                    _306 = 0u;
                }
                else
                {
                    _306 = _126 >> 2u;
                }
                vec3 _338 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_126 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _339 = vec4(_338.x, _338.y, _338.z, _164.w);
                _339.w = float(ViewParams.Arrows[_306].w & 1u);
                _348 = _339;
                _349 = mix(vec2(float(ViewParams.Arrows[_306].x & 65535u), float(ViewParams.Arrows[_306].x >> 16u)), vec2(float(ViewParams.Arrows[_306].y & 65535u), float(ViewParams.Arrows[_306].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _350 = (_188 & 64u) | ViewParams.Arrows[_306].z;
                _351 = uvec3(ViewParams.Arrows[_306].xy, ViewParams.Arrows[_306].w >> 1u);
            }
            else
            {
                _348 = _164;
                _349 = in_var_TEXCOORD0;
                _350 = _188 | (in_var_TEXCOORD2 & 128u);
                _351 = uvec3(0u);
            }
            _352 = _348;
            _353 = _349;
            _354 = _350;
            _355 = _351;
        }
        else
        {
            _352 = _164;
            _353 = in_var_TEXCOORD0;
            _354 = _188;
            _355 = uvec3(0u);
        }
        _356 = _352;
        _357 = _353;
        _358 = _354;
        _359 = _355;
    }
    else
    {
        _356 = _164;
        _357 = in_var_TEXCOORD0;
        _358 = _155;
        _359 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _356;
    out_var_TEXCOORD0 = _357;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _358;
    out_var_TEXCOORD4 = _359;
}
