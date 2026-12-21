#version 430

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
} ViewParams;

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec3 in_var_COLOR;
layout(location = 1) centroid in vec2 in_var_TEXCOORD0;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 3) in vec3 in_var_TEXCOORD2;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _81 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 2147483647u)));
    bool _89;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _89 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _89 = false;
    }
    float _95;
    if (_89)
    {
        _95 = 0.0500000007450580596923828125;
    }
    else
    {
        _95 = ViewParams.AlphaCutoff;
    }
    float _96 = _81.w;
    if (_96 <= _95)
    {
        discard;
    }
    vec3 _100 = in_var_COLOR - vec3(1.0);
    bvec3 _270 = isnan(_100);
    bvec3 _271 = isnan(vec3(0.0));
    vec3 _272 = max(_100, vec3(0.0));
    vec3 _273 = vec3(_270.x ? vec3(0.0).x : _272.x, _270.y ? vec3(0.0).y : _272.y, _270.z ? vec3(0.0).z : _272.z);
    bvec3 _275 = isnan(in_var_COLOR);
    bvec3 _276 = isnan(vec3(1.0));
    vec3 _277 = min(in_var_COLOR, vec3(1.0));
    vec3 _278 = vec3(_275.x ? vec3(1.0).x : _277.x, _275.y ? vec3(1.0).y : _277.y, _275.z ? vec3(1.0).z : _277.z);
    vec3 _106 = (_81.xyz * vec3(_276.x ? in_var_COLOR.x : _278.x, _276.y ? in_var_COLOR.y : _278.y, _276.z ? in_var_COLOR.z : _278.z)) + (vec3(_271.x ? _100.x : _273.x, _271.y ? _100.y : _273.y, _271.z ? _100.z : _273.z) * 0.37000000476837158203125);
    vec3 _202;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _202 = _106;
            break;
        }
        vec2 _120 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _121 = ViewParams.BrushShape == 1;
        float _131;
        if (_121)
        {
            _131 = length(_120);
        }
        else
        {
            float _126 = abs(_120.x);
            float _128 = abs(_120.y);
            _131 = isnan(_128) ? _126 : (isnan(_126) ? _128 : max(_126, _128));
        }
        float _136 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _137 = 2048.0 * _136;
        float _138 = fwidth(_131);
        vec3 _163 = mix(mix(_106, clamp(((_106 + ViewParams.BrushColor.xyz) - ((_106 * 2.0) * ViewParams.BrushColor.xyz)) + abs(_106 - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(step(_131, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w)), vec3(1.0), vec3(clamp(1.0 - ((abs(_131 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _138 : (isnan(_138) ? 0.001000000047497451305389404296875 : max(_138, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _137 : (isnan(_137) ? 0.001000000047497451305389404296875 : max(_137, 0.001000000047497451305389404296875)))), 0.0, 1.0)));
        vec3 _201;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _169 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _170 = sin(_169);
            float _171 = cos(_169);
            float _173 = dot(_120, vec2(_170, _171));
            float _177 = abs(dot(_120, vec2(-_171, _170)));
            float _178 = fwidth(_177);
            float _188;
            if (_121)
            {
                _188 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _184 = abs(_170);
                float _185 = abs(_171);
                _188 = ViewParams.BrushCenter.w / (isnan(_185) ? _184 : (isnan(_184) ? _185 : max(_184, _185)));
            }
            float _193 = _136 * 1433.5999755859375;
            _201 = mix(_163, vec3(1.0), vec3(clamp(1.0 - ((_177 / (isnan(0.001000000047497451305389404296875) ? _178 : (isnan(_178) ? 0.001000000047497451305389404296875 : max(_178, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _193 : (isnan(_193) ? 0.001000000047497451305389404296875 : max(_193, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _173) * step(_173, isnan(1024.0) ? _188 : (isnan(_188) ? 1024.0 : max(_188, 1024.0))))));
        }
        else
        {
            _201 = _163;
        }
        _202 = _201;
        break;
    } while(false);
    vec3 _262;
    do
    {
        int _208 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_208 == 0)
        {
            _262 = _202;
            break;
        }
        float _215 = length(ViewParams.DofDirectionDistance.xyz);
        if (_215 <= 9.9999997473787516355514526367188e-05)
        {
            _262 = _202;
            break;
        }
        vec3 _220 = ViewParams.DofDirectionDistance.xyz / vec3(_215);
        float _229 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_220 * ViewParams.DofDirectionDistance.w)), _220);
        float _247;
        if (_208 == 2)
        {
            if (_229 >= 0.0)
            {
                _262 = _202;
                break;
            }
            _247 = -_229;
        }
        else
        {
            float _242;
            if (_208 == 3)
            {
                if (_229 <= 0.0)
                {
                    _262 = _202;
                    break;
                }
                _242 = _229;
            }
            else
            {
                _242 = abs(_229);
            }
            _247 = _242;
        }
        float _252 = clamp(_247 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_252 <= 0.0)
        {
            _262 = _202;
            break;
        }
        _262 = _202 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_252));
        break;
    } while(false);
    out_var_SV_Target = vec4(_262, _96);
}

