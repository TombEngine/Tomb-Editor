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
    float MaxRoomLight;
    uint RoomPadding0;
    uint RoomPadding1;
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
layout(location = 6) out float out_var_TEXCOORD5;

mat4 spvWorkaroundRowMajor(mat4 wrap) { return wrap; }

void main()
{
    uint _137 = uint((in_var_COLOR.w * 255.0) + 0.5);
    bool _139 = (in_var_TEXCOORD2 & 128u) == 0u;
    bool _141 = (in_var_TEXCOORD2 & 192u) == 192u;
    bool _142 = !_141;
    bool _147;
    if (_142)
    {
        _147 = (in_var_TEXCOORD2 & 64u) != 0u;
    }
    else
    {
        _147 = false;
    }
    bool _154;
    if (ViewParams.RoomLightMode >= 0)
    {
        _154 = !_139;
    }
    else
    {
        _154 = false;
    }
    float _192;
    vec4 _193;
    if (_154)
    {
        vec3 _158 = in_var_COLOR.xyz * 2.0;
        vec3 _172;
        if (ViewParams.RoomLightMode == 1)
        {
            _172 = floor(_158 * 32.0) * vec3(0.03125);
        }
        else
        {
            vec3 _171;
            if (ViewParams.RoomLightMode == 2)
            {
                _171 = vec3(dot(_158, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
            }
            else
            {
                _171 = _158;
            }
            _172 = _171;
        }
        float _189;
        vec3 _190;
        if (ViewParams.MaxRoomLight > 0.0)
        {
            float _182;
            if (_141)
            {
                _182 = ViewParams.MaxRoomLight - 1.0;
            }
            else
            {
                _182 = ViewParams.MaxRoomLight;
            }
            float _184 = _172.x - _182;
            vec3 _187 = vec3(isnan(1.0) ? _182 : (isnan(_182) ? 1.0 : min(_182, 1.0)));
            bvec3 _434 = isnan(_172);
            bvec3 _435 = isnan(_187);
            vec3 _436 = min(_172, _187);
            vec3 _437 = vec3(_434.x ? _187.x : _436.x, _434.y ? _187.y : _436.y, _434.z ? _187.z : _436.z);
            _189 = isnan(0.0) ? _184 : (isnan(_184) ? 0.0 : max(_184, 0.0));
            _190 = vec3(_435.x ? _172.x : _437.x, _435.y ? _172.y : _437.y, _435.z ? _172.z : _437.z);
        }
        else
        {
            _189 = 0.0;
            _190 = _172;
        }
        _192 = _189;
        _193 = vec4(_190.x, _190.y, _190.z, in_var_COLOR.w);
    }
    else
    {
        _192 = 0.0;
        _193 = in_var_COLOR;
    }
    uint _200 = (((in_var_TEXCOORD2 & 63u) | (_139 ? 256u : 0u)) | (_147 ? 512u : 0u)) | (_141 ? 1024u : 0u);
    bool _205;
    if (_141)
    {
        _205 = (in_var_TEXCOORD2 & 4294967040u) == 4294967040u;
    }
    else
    {
        _205 = false;
    }
    bool _209;
    if (_205)
    {
        _209 = _137 > 15u;
    }
    else
    {
        _209 = false;
    }
    uint _213;
    if (_209)
    {
        _213 = _200 | 2048u;
    }
    else
    {
        _213 = _200;
    }
    vec4 _219;
    if (_139)
    {
        vec4 _218 = _193;
        _218.w = float(_137 & 1u);
        _219 = _218;
    }
    else
    {
        _219 = _193;
    }
    vec4 _419;
    vec2 _420;
    uint _421;
    uvec3 _422;
    if (uint((gl_InstanceID + SPIRV_Cross_BaseInstance)) != 0u)
    {
        ivec2 _228 = ivec2(int((in_var_TEXCOORD2 >> 8u) & 4095u), int(in_var_TEXCOORD2 >> 20u));
        bool _236;
        if (_142)
        {
            _236 = all(greaterThanEqual(_228, ViewParams.HighlightArea.xy));
        }
        else
        {
            _236 = false;
        }
        bool _244;
        if (_236)
        {
            _244 = all(lessThanEqual(_228, ViewParams.HighlightArea.zw));
        }
        else
        {
            _244 = false;
        }
        uint _248;
        if (_244)
        {
            _248 = _213 | 64u;
        }
        else
        {
            _248 = _213;
        }
        uint _290;
        do
        {
            bool _262;
            if (!any(lessThan(_228, ViewParams.SelectionArea.xy)))
            {
                _262 = any(greaterThan(_228, ViewParams.SelectionArea.zw));
            }
            else
            {
                _262 = true;
            }
            if (_262)
            {
                _290 = 0u;
                break;
            }
            if (ViewParams.SelectionMasked == 0u)
            {
                _290 = 1u;
                break;
            }
            ivec2 _270 = _228 - ViewParams.SelectionArea.xy;
            uint _281 = uint((_270.y * ((ViewParams.SelectionArea.z - ViewParams.SelectionArea.x) + 1)) + _270.x);
            _290 = (SelectionMask._m0[_281 >> 2u] >> (((_281 & 3u) * 8u) & 31u)) & 255u;
            break;
        } while(false);
        bool _354;
        if (_290 != 0u)
        {
            bool _353;
            do
            {
                if ((_290 & 2u) == 0u)
                {
                    _353 = true;
                    break;
                }
                uint _339;
                if (_139)
                {
                    uint _303 = _137 >> 2u;
                    uint _304 = _303 - 28u;
                    uint _306 = (_304 >> 2u) & 3u;
                    uint _314;
                    if ((_303 & 2u) != 0u)
                    {
                        _314 = _306;
                    }
                    else
                    {
                        _314 = (_306 + 2u) & 3u;
                    }
                    uint _325;
                    if (_303 >= 28u)
                    {
                        _325 = (8u | (_304 >> 4u)) | (_314 << 1u);
                    }
                    else
                    {
                        _325 = (_303 >= 13u) ? 16u : 0u;
                    }
                    _339 = _325;
                }
                else
                {
                    uint _326 = _137 >> 4u;
                    uint _338;
                    if (_326 == 9u)
                    {
                        _338 = 16u;
                    }
                    else
                    {
                        uint _337;
                        if (_326 != 0u)
                        {
                            _337 = 8u | (_326 - 1u);
                        }
                        else
                        {
                            _337 = 0u;
                        }
                        _338 = _337;
                    }
                    _339 = _338;
                }
                bool _352;
                if (_339 != (8u | ((_290 >> 2u) & 7u)))
                {
                    bool _351;
                    if (_339 == 16u)
                    {
                        _351 = (_290 & 32u) != 0u;
                    }
                    else
                    {
                        _351 = false;
                    }
                    _352 = _351;
                }
                else
                {
                    _352 = true;
                }
                _353 = _352;
                break;
            } while(false);
            _354 = _353;
        }
        else
        {
            _354 = false;
        }
        vec4 _415;
        vec2 _416;
        uint _417;
        uvec3 _418;
        if (_354)
        {
            bool _360;
            if (_139)
            {
                _360 = !_147;
            }
            else
            {
                _360 = false;
            }
            vec4 _411;
            vec2 _412;
            uint _413;
            uvec3 _414;
            if (_360)
            {
                uint _370;
                if ((_290 & 64u) != 0u)
                {
                    _370 = 0u;
                }
                else
                {
                    _370 = _137 >> 2u;
                }
                vec3 _402 = floor((clamp(ViewParams.LightingAndOutline.yzw * (((_137 & 2u) != 0u) ? 0.699999988079071044921875 : 1.0), vec3(0.0), vec3(1.0)) * 255.0) + vec3(0.5)) * vec3(0.0039215688593685626983642578125);
                vec4 _403 = vec4(_402.x, _402.y, _402.z, _219.w);
                _403.w = float(ViewParams.Arrows[_370].w & 1u);
                _411 = _403;
                _412 = mix(vec2(float(ViewParams.Arrows[_370].x & 65535u), float(ViewParams.Arrows[_370].x >> 16u)), vec2(float(ViewParams.Arrows[_370].y & 65535u), float(ViewParams.Arrows[_370].y >> 16u)), abs(in_var_TEXCOORD1)) * vec2(1.525902189314365386962890625e-05);
                _413 = (_248 & 4294967232u) | ViewParams.Arrows[_370].z;
                _414 = uvec3(ViewParams.Arrows[_370].xy, ViewParams.Arrows[_370].w >> 1u);
            }
            else
            {
                _411 = _219;
                _412 = in_var_TEXCOORD0;
                _413 = _248 | 128u;
                _414 = uvec3(0u);
            }
            _415 = _411;
            _416 = _412;
            _417 = _413;
            _418 = _414;
        }
        else
        {
            _415 = _219;
            _416 = in_var_TEXCOORD0;
            _417 = _248;
            _418 = uvec3(0u);
        }
        _419 = _415;
        _420 = _416;
        _421 = _417;
        _422 = _418;
    }
    else
    {
        _419 = _219;
        _420 = in_var_TEXCOORD0;
        _421 = _213;
        _422 = uvec3(0u);
    }
    gl_Position = vec4(in_var_POSITION, 1.0) * spvWorkaroundRowMajor(ViewParams.ViewProjection);
    out_var_COLOR = _419;
    out_var_TEXCOORD0 = _420;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_POSITION;
    out_var_TEXCOORD3 = _421;
    out_var_TEXCOORD4 = _422;
    out_var_TEXCOORD5 = _192;
}
