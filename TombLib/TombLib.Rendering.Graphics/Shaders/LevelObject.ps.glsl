#version 430
#if defined(GL_EXT_control_flow_attributes)
#extension GL_EXT_control_flow_attributes : require
#define SPIRV_CROSS_FLATTEN [[flatten]]
#define SPIRV_CROSS_BRANCH [[dont_flatten]]
#define SPIRV_CROSS_UNROLL [[unroll]]
#define SPIRV_CROSS_LOOP [[dont_unroll]]
#else
#define SPIRV_CROSS_FLATTEN
#define SPIRV_CROSS_BRANCH
#define SPIRV_CROSS_UNROLL
#define SPIRV_CROSS_LOOP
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
    vec4 RoomConstants[64];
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

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec3 in_var_COLOR;
layout(location = 1) centroid in vec2 in_var_TEXCOORD0;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 3) in vec3 in_var_TEXCOORD2;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _103 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 1073741823u)));
    bool _111;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _111 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _111 = false;
    }
    float _117;
    if (_111)
    {
        _117 = 0.0500000007450580596923828125;
    }
    else
    {
        _117 = ViewParams.AlphaCutoff;
    }
    vec4 _125;
    if ((in_var_TEXCOORD1 & 1073741824u) != 0u)
    {
        vec4 _124 = _103;
        _124.w = step(0.5, _103.w);
        _125 = _124;
    }
    else
    {
        _125 = _103;
    }
    if (_125.w <= _117)
    {
        discard;
    }
    vec3 _130 = in_var_COLOR - vec3(1.0);
    bvec3 _537 = isnan(_130);
    bvec3 _538 = isnan(vec3(0.0));
    vec3 _539 = max(_130, vec3(0.0));
    vec3 _540 = vec3(_537.x ? vec3(0.0).x : _539.x, _537.y ? vec3(0.0).y : _539.y, _537.z ? vec3(0.0).z : _539.z);
    vec3 _132 = vec3(_538.x ? _130.x : _540.x, _538.y ? _130.y : _540.y, _538.z ? _130.z : _540.z) * 0.37000000476837158203125;
    bvec3 _542 = isnan(in_var_COLOR);
    bvec3 _543 = isnan(vec3(1.0));
    vec3 _544 = min(in_var_COLOR, vec3(1.0));
    vec3 _545 = vec3(_542.x ? vec3(1.0).x : _544.x, _542.y ? vec3(1.0).y : _544.y, _542.z ? vec3(1.0).z : _544.z);
    vec3 _134 = vec3(_543.x ? in_var_COLOR.x : _545.x, _543.y ? in_var_COLOR.y : _545.y, _543.z ? in_var_COLOR.z : _545.z);
    bool _145;
    if (ViewParams.FogBulbCount <= 0)
    {
        _145 = ViewParams.FogDistanceFormula != 0;
    }
    else
    {
        _145 = true;
    }
    vec3 _373;
    SPIRV_CROSS_BRANCH
    if (_145)
    {
        vec4 _151;
        _151 = vec4(0.0);
        vec4 _152;
        for (int _154 = 0; _154 < ViewParams.FogBulbCount; _151 = _152, _154++)
        {
            int _159 = _154 * 2;
            int _162 = _159 + 1;
            float _239;
            if (ViewParams.FogBulbFormula == 1)
            {
                float _238;
                do
                {
                    vec3 _207 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    vec3 _209 = ViewParams.FogBulbs[_159].xyz - ViewParams.FogEye;
                    float _210 = length(_207);
                    float _211 = length(_209);
                    float _212 = isnan(0.001000000047497451305389404296875) ? _211 : (isnan(_211) ? 0.001000000047497451305389404296875 : max(_211, 0.001000000047497451305389404296875));
                    vec3 _218;
                    if (_210 > _212)
                    {
                        _218 = _207 * (_212 / _210);
                    }
                    else
                    {
                        _218 = _207;
                    }
                    vec3 _219 = _218 - _209;
                    vec3 _222 = _209 / vec3(-_212);
                    float _223 = dot(_219, _222);
                    if (_223 < (-ViewParams.FogBulbs[_159].w))
                    {
                        _238 = 0.0;
                        break;
                    }
                    vec3 _231 = _219 - (_222 * (isnan(0.0) ? _223 : (isnan(_223) ? 0.0 : max(_223, 0.0))));
                    _238 = ViewParams.FogBulbs[_162].w * clamp(1.0 - (dot(_231, _231) / (ViewParams.FogBulbs[_159].w * ViewParams.FogBulbs[_159].w)), 0.0, 1.0);
                    break;
                } while(false);
                _239 = _238;
            }
            else
            {
                float _199;
                do
                {
                    vec3 _175 = in_var_TEXCOORD2 - ViewParams.FogEye;
                    float _176 = length(_175);
                    float _177 = isnan(0.001000000047497451305389404296875) ? _176 : (isnan(_176) ? 0.001000000047497451305389404296875 : max(_176, 0.001000000047497451305389404296875));
                    vec3 _179 = ViewParams.FogBulbs[_159].xyz - ViewParams.FogEye;
                    float _182 = dot(_179, _175 / vec3(_177));
                    float _188 = (ViewParams.FogBulbs[_159].w * ViewParams.FogBulbs[_159].w) - (dot(_179, _179) - (_182 * _182));
                    if (_188 <= 0.0)
                    {
                        _199 = 0.0;
                        break;
                    }
                    float _192 = sqrt(_188);
                    float _193 = _182 + _192;
                    float _195 = _182 - _192;
                    float _197 = (isnan(_177) ? _193 : (isnan(_193) ? _177 : min(_193, _177))) - (isnan(0.0) ? _195 : (isnan(_195) ? 0.0 : max(_195, 0.0)));
                    _199 = isnan(0.0) ? _197 : (isnan(_197) ? 0.0 : max(_197, 0.0));
                    break;
                } while(false);
                _239 = _199 * ViewParams.FogBulbs[_162].w;
            }
            _152 = _151 + (vec4(ViewParams.FogBulbs[_162].xyz, 1.0) * _239);
        }
        bool _247 = ViewParams.FogBulbFormula == 1;
        bool _252;
        if (_247)
        {
            _252 = _151.w > 1.0;
        }
        else
        {
            _252 = false;
        }
        vec4 _260;
        if (_252)
        {
            vec3 _258 = _151.xyz / vec3(_151.w);
            _260 = vec4(_258.x, _258.y, _258.z, _151.w);
        }
        else
        {
            _260 = _151;
        }
        vec4 _261 = clamp(_260, vec4(0.0), vec4(1.0));
        float _266;
        if (_247)
        {
            _266 = 0.0;
        }
        else
        {
            _266 = _261.w;
        }
        float _303;
        float _304;
        if (ViewParams.FogDistanceFormula != 0)
        {
            float _286;
            if (ViewParams.FogDistanceFormula <= 2)
            {
                _286 = dot(ViewParams.ViewProjection[3u], vec4(in_var_TEXCOORD2, 1.0));
            }
            else
            {
                _286 = distance(in_var_TEXCOORD2, ViewParams.FogEye);
            }
            float _292 = ViewParams.FogEnd - ViewParams.FogStart;
            float _295 = clamp((_286 - ViewParams.FogStart) / (isnan(1.0) ? _292 : (isnan(_292) ? 1.0 : max(_292, 1.0))), 0.0, 1.0);
            bool _296 = ViewParams.FogDistanceFormula == 1;
            float _301;
            if (_296)
            {
                _301 = _266 + (_295 * 2.0);
            }
            else
            {
                _301 = _266;
            }
            _303 = _296 ? 0.0 : _295;
            _304 = _301;
        }
        else
        {
            _303 = 0.0;
            _304 = _266;
        }
        float _310;
        if (ViewParams.FogFaceKind >= 2)
        {
            float _308 = _304 - 1.0;
            _310 = isnan(0.0) ? _308 : (isnan(_308) ? 0.0 : max(_308, 0.0));
        }
        else
        {
            _310 = _304;
        }
        vec3 _312 = _134 - vec3(_310);
        bvec3 _587 = isnan(_312);
        bvec3 _588 = isnan(vec3(0.0));
        vec3 _589 = max(_312, vec3(0.0));
        vec3 _590 = vec3(_587.x ? vec3(0.0).x : _589.x, _587.y ? vec3(0.0).y : _589.y, _587.z ? vec3(0.0).z : _589.z);
        vec3 _315 = (_125.xyz * vec3(_588.x ? _312.x : _590.x, _588.y ? _312.y : _590.y, _588.z ? _312.z : _590.z)) + _132;
        bool _320;
        if (ViewParams.FogFaceKind != 1)
        {
            _320 = ViewParams.FogFaceKind == 3;
        }
        else
        {
            _320 = true;
        }
        vec3 _341;
        if (!_247)
        {
            bool _328;
            if (ViewParams.FogFaceKind != 0)
            {
                _328 = ViewParams.FogFaceKind == 1;
            }
            else
            {
                _328 = true;
            }
            bool _333;
            if (_320)
            {
                _333 = ViewParams.FogBulbFormula == 3;
            }
            else
            {
                _333 = false;
            }
            float _337;
            if (_333)
            {
                _337 = dot(_315, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            else
            {
                _337 = float(_328);
            }
            _341 = _315 + (_261.xyz * _337);
        }
        else
        {
            _341 = _315;
        }
        bool _342 = ViewParams.FogFaceKind == 0;
        bool _347;
        if (_320)
        {
            _347 = ViewParams.FogDistanceFormula == 4;
        }
        else
        {
            _347 = false;
        }
        float _351;
        if (_347)
        {
            _351 = dot(_341, vec3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
        }
        else
        {
            _351 = float(_342);
        }
        vec3 _356 = mix(_341, ViewParams.FogColor * _351, vec3(_303));
        bool _360;
        if (_247)
        {
            _360 = !_320;
        }
        else
        {
            _360 = false;
        }
        vec3 _372;
        if (_360)
        {
            vec3 _370;
            if (_342)
            {
                _370 = _261.xyz;
            }
            else
            {
                _370 = vec3(0.0);
            }
            _372 = (_356 * (1.0 - _261.w)) + _370;
        }
        else
        {
            _372 = _356;
        }
        _373 = _372;
    }
    else
    {
        _373 = (_125.xyz * _134) + _132;
    }
    vec3 _469;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _469 = _373;
            break;
        }
        vec2 _387 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _388 = ViewParams.BrushShape == 1;
        float _398;
        if (_388)
        {
            _398 = length(_387);
        }
        else
        {
            float _393 = abs(_387.x);
            float _395 = abs(_387.y);
            _398 = isnan(_395) ? _393 : (isnan(_393) ? _395 : max(_393, _395));
        }
        float _403 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _404 = 2048.0 * _403;
        float _405 = fwidth(_398);
        vec3 _430 = mix(mix(_373, clamp(((_373 + ViewParams.BrushColor.xyz) - ((_373 * 2.0) * ViewParams.BrushColor.xyz)) + abs(_373 - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(step(_398, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w)), vec3(1.0), vec3(clamp(1.0 - ((abs(_398 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _405 : (isnan(_405) ? 0.001000000047497451305389404296875 : max(_405, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _404 : (isnan(_404) ? 0.001000000047497451305389404296875 : max(_404, 0.001000000047497451305389404296875)))), 0.0, 1.0)));
        vec3 _468;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _436 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _437 = sin(_436);
            float _438 = cos(_436);
            float _440 = dot(_387, vec2(_437, _438));
            float _444 = abs(dot(_387, vec2(-_438, _437)));
            float _445 = fwidth(_444);
            float _455;
            if (_388)
            {
                _455 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _451 = abs(_437);
                float _452 = abs(_438);
                _455 = ViewParams.BrushCenter.w / (isnan(_452) ? _451 : (isnan(_451) ? _452 : max(_451, _452)));
            }
            float _460 = _403 * 1433.5999755859375;
            _468 = mix(_430, vec3(1.0), vec3(clamp(1.0 - ((_444 / (isnan(0.001000000047497451305389404296875) ? _445 : (isnan(_445) ? 0.001000000047497451305389404296875 : max(_445, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _460 : (isnan(_460) ? 0.001000000047497451305389404296875 : max(_460, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _440) * step(_440, isnan(1024.0) ? _455 : (isnan(_455) ? 1024.0 : max(_455, 1024.0))))));
        }
        else
        {
            _468 = _430;
        }
        _469 = _468;
        break;
    } while(false);
    vec3 _529;
    do
    {
        int _475 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_475 == 0)
        {
            _529 = _469;
            break;
        }
        float _482 = length(ViewParams.DofDirectionDistance.xyz);
        if (_482 <= 9.9999997473787516355514526367188e-05)
        {
            _529 = _469;
            break;
        }
        vec3 _487 = ViewParams.DofDirectionDistance.xyz / vec3(_482);
        float _496 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_487 * ViewParams.DofDirectionDistance.w)), _487);
        float _514;
        if (_475 == 2)
        {
            if (_496 >= 0.0)
            {
                _529 = _469;
                break;
            }
            _514 = -_496;
        }
        else
        {
            float _509;
            if (_475 == 3)
            {
                if (_496 <= 0.0)
                {
                    _529 = _469;
                    break;
                }
                _509 = _496;
            }
            else
            {
                _509 = abs(_496);
            }
            _514 = _509;
        }
        float _519 = clamp(_514 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_519 <= 0.0)
        {
            _529 = _469;
            break;
        }
        _529 = _469 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_519));
        break;
    } while(false);
    out_var_SV_Target = vec4(_529, _125.w);
}
