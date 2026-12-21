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
    uvec4 Arrows[28];
} ViewParams;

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

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    vec4 _124;
    if (ViewParams.RoomLightMode >= 0)
    {
        vec3 _108 = in_var_COLOR.xyz * 2.0;
        vec3 _122;
        if (ViewParams.RoomLightMode == 1)
        {
            _122 = floor(_108 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _121;
            if (ViewParams.RoomLightMode == 2)
            {
                _121 = vec3(dot(_108, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _121 = _108;
            }
            _122 = _121;
        }
        _124 = vec4(_122.x, _122.y, _122.z, in_var_COLOR.w);
    }
    else
    {
        _124 = in_var_COLOR;
    }
    uint _125 = in_var_TEXCOORD2 & 63u;
    uint _129 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _132 = ViewParams.GridEnabled >= 0.5;
    vec4 _138;
    if (_132)
    {
        vec4 _137 = _124;
        _137.w = float(_129 & 1u);
        _138 = _137;
    }
    else
    {
        _138 = _124;
    }
    vec4 _224;
    vec2 _225;
    uint _226;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _147 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _158;
        if (all(greaterThanEqual(_147, ViewParams.HighlightArea.xy)))
        {
            _158 = all(lessThanEqual(_147, ViewParams.HighlightArea.zw));
        }
        else
        {
            _158 = false;
        }
        uint _162;
        if (_158)
        {
            _162 = _125 | 64u;
        }
        else
        {
            _162 = _125;
        }
        bool _173;
        if (all(greaterThanEqual(_147, ViewParams.SelectionArea.xy)))
        {
            _173 = all(lessThanEqual(_147, ViewParams.SelectionArea.zw));
        }
        else
        {
            _173 = false;
        }
        vec4 _221;
        vec2 _222;
        uint _223;
        if (_173)
        {
            vec4 _218;
            vec2 _219;
            uint _220;
            if (_132)
            {
                uint _179 = _129 >> 2u;
                vec3 _211 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_129 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _212 = vec4(_211.x, _211.y, _211.z, _138.w);
                _212.w = float(ViewParams.Arrows[_179].w);
                _218 = _212;
                _219 = mix(vec2(float(ViewParams.Arrows[_179].x & 65535u), float(ViewParams.Arrows[_179].x >> 16u)), vec2(float(ViewParams.Arrows[_179].y & 65535u), float(ViewParams.Arrows[_179].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _220 = (_162 & 64u) | ViewParams.Arrows[_179].z;
            }
            else
            {
                _218 = _138;
                _219 = in_var_TEXCOORD0;
                _220 = _162 | (in_var_TEXCOORD2 & 128u);
            }
            _221 = _218;
            _222 = _219;
            _223 = _220;
        }
        else
        {
            _221 = _138;
            _222 = in_var_TEXCOORD0;
            _223 = _162;
        }
        _224 = _221;
        _225 = _222;
        _226 = _223;
    }
    else
    {
        _224 = _138;
        _225 = in_var_TEXCOORD0;
        _226 = _125;
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _224;
    out_var_TEXCOORD0 = _225;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _226;
}

