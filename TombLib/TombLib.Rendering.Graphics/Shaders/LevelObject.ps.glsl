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
    vec4 _83 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1 & 1073741823u)));
    bool _91;
    if ((in_var_TEXCOORD1 & 2147483648u) != 0u)
    {
        _91 = ViewParams.AlphaCutoff >= 0.0;
    }
    else
    {
        _91 = false;
    }
    float _97;
    if (_91)
    {
        _97 = 0.0500000007450580596923828125;
    }
    else
    {
        _97 = ViewParams.AlphaCutoff;
    }
    vec4 _105;
    if ((in_var_TEXCOORD1 & 1073741824u) != 0u)
    {
        vec4 _104 = _83;
        _104.w = step(0.5, _83.w);
        _105 = _104;
    }
    else
    {
        _105 = _83;
    }
    if (_105.w <= _97)
    {
        discard;
    }
    vec3 _110 = in_var_COLOR - vec3(1.0);
    bvec3 _280 = isnan(_110);
    bvec3 _281 = isnan(vec3(0.0));
    vec3 _282 = max(_110, vec3(0.0));
    vec3 _283 = vec3(_280.x ? vec3(0.0).x : _282.x, _280.y ? vec3(0.0).y : _282.y, _280.z ? vec3(0.0).z : _282.z);
    bvec3 _285 = isnan(in_var_COLOR);
    bvec3 _286 = isnan(vec3(1.0));
    vec3 _287 = min(in_var_COLOR, vec3(1.0));
    vec3 _288 = vec3(_285.x ? vec3(1.0).x : _287.x, _285.y ? vec3(1.0).y : _287.y, _285.z ? vec3(1.0).z : _287.z);
    vec3 _116 = (_105.xyz * vec3(_286.x ? in_var_COLOR.x : _288.x, _286.y ? in_var_COLOR.y : _288.y, _286.z ? in_var_COLOR.z : _288.z)) + (vec3(_281.x ? _110.x : _283.x, _281.y ? _110.y : _283.y, _281.z ? _110.z : _283.z) * 0.37000000476837158203125);
    vec3 _212;
    do
    {
        if (ViewParams.BrushShape == 0)
        {
            _212 = _116;
            break;
        }
        vec2 _130 = in_var_TEXCOORD2.xz - ViewParams.BrushCenter.xz;
        bool _131 = ViewParams.BrushShape == 1;
        float _141;
        if (_131)
        {
            _141 = length(_130);
        }
        else
        {
            float _136 = abs(_130.x);
            float _138 = abs(_130.y);
            _141 = isnan(_138) ? _136 : (isnan(_136) ? _138 : max(_136, _138));
        }
        float _146 = ViewParams.GridLineWidth * gl_FragCoord.w;
        float _147 = 2048.0 * _146;
        float _148 = fwidth(_141);
        vec3 _173 = mix(mix(_116, clamp(((_116 + ViewParams.BrushColor.xyz) - ((_116 * 2.0) * ViewParams.BrushColor.xyz)) + abs(_116 - ViewParams.BrushColor.xyz), vec3(0.0), vec3(1.0)), vec3(step(_141, ViewParams.BrushCenter.w) * ViewParams.BrushColor.w)), vec3(1.0), vec3(clamp(1.0 - ((abs(_141 - ViewParams.BrushCenter.w) / (isnan(0.001000000047497451305389404296875) ? _148 : (isnan(_148) ? 0.001000000047497451305389404296875 : max(_148, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _147 : (isnan(_147) ? 0.001000000047497451305389404296875 : max(_147, 0.001000000047497451305389404296875)))), 0.0, 1.0)));
        vec3 _211;
        if (ViewParams.BrushRotation >= 0.0)
        {
            float _179 = ViewParams.BrushRotation * 0.0174532942473888397216796875;
            float _180 = sin(_179);
            float _181 = cos(_179);
            float _183 = dot(_130, vec2(_180, _181));
            float _187 = abs(dot(_130, vec2(-_181, _180)));
            float _188 = fwidth(_187);
            float _198;
            if (_131)
            {
                _198 = ViewParams.BrushCenter.w;
            }
            else
            {
                float _194 = abs(_180);
                float _195 = abs(_181);
                _198 = ViewParams.BrushCenter.w / (isnan(_195) ? _194 : (isnan(_194) ? _195 : max(_194, _195)));
            }
            float _203 = _146 * 1433.5999755859375;
            _211 = mix(_173, vec3(1.0), vec3(clamp(1.0 - ((_187 / (isnan(0.001000000047497451305389404296875) ? _188 : (isnan(_188) ? 0.001000000047497451305389404296875 : max(_188, 0.001000000047497451305389404296875)))) / (isnan(0.001000000047497451305389404296875) ? _203 : (isnan(_203) ? 0.001000000047497451305389404296875 : max(_203, 0.001000000047497451305389404296875)))), 0.0, 1.0) * (step(0.0, _183) * step(_183, isnan(1024.0) ? _198 : (isnan(_198) ? 1024.0 : max(_198, 1024.0))))));
        }
        else
        {
            _211 = _173;
        }
        _212 = _211;
        break;
    } while(false);
    vec3 _272;
    do
    {
        int _218 = int(roundEven(ViewParams.DofColorStrength.w));
        if (_218 == 0)
        {
            _272 = _212;
            break;
        }
        float _225 = length(ViewParams.DofDirectionDistance.xyz);
        if (_225 <= 9.9999997473787516355514526367188e-05)
        {
            _272 = _212;
            break;
        }
        vec3 _230 = ViewParams.DofDirectionDistance.xyz / vec3(_225);
        float _239 = dot(in_var_TEXCOORD2 - (ViewParams.DofCenterRange.xyz + (_230 * ViewParams.DofDirectionDistance.w)), _230);
        float _257;
        if (_218 == 2)
        {
            if (_239 >= 0.0)
            {
                _272 = _212;
                break;
            }
            _257 = -_239;
        }
        else
        {
            float _252;
            if (_218 == 3)
            {
                if (_239 <= 0.0)
                {
                    _272 = _212;
                    break;
                }
                _252 = _239;
            }
            else
            {
                _252 = abs(_239);
            }
            _257 = _252;
        }
        float _262 = clamp(_257 / (isnan(1.0) ? ViewParams.DofCenterRange.w : (isnan(ViewParams.DofCenterRange.w) ? 1.0 : max(ViewParams.DofCenterRange.w, 1.0))), 0.0, 1.0);
        if (_262 <= 0.0)
        {
            _272 = _212;
            break;
        }
        _272 = _212 * mix(vec3(1.0), ViewParams.DofColorStrength.xyz, vec3(_262));
        break;
    } while(false);
    out_var_SV_Target = vec4(_272, _105.w);
}
