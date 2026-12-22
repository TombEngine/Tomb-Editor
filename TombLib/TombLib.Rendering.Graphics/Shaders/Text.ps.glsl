#version 430

layout(binding = 0, std140) uniform type_TextParams
{
    vec4 InvViewport;
    vec4 _pad0;
    vec4 _pad1;
    vec4 _pad2;
} TextParams;

layout(binding = 1) uniform sampler2D SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec2 in_var_TEXCOORD0;
layout(location = 1) in vec4 in_var_COLOR;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    vec4 _47 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, in_var_TEXCOORD0);
    vec3 _56;
    if (TextParams.InvViewport.z == 1.0)
    {
        _56 = _47.xyz;
    }
    else
    {
        _56 = _47.www;
    }
    vec3 _60 = clamp(((_56 - vec3(0.5)) * 1.33333337306976318359375) + vec3(0.5), vec3(0.0), vec3(1.0));
    float _62 = _60.x;
    float _63 = _60.y;
    float _64 = _60.z;
    float _65 = isnan(_64) ? _63 : (isnan(_63) ? _64 : max(_63, _64));
    float _66 = isnan(_65) ? _62 : (isnan(_62) ? _65 : max(_62, _65));
    out_var_SV_Target = in_var_COLOR * vec4(mix(vec3(1.0), _60 / vec3(isnan(0.001000000047497451305389404296875) ? _66 : (isnan(_66) ? 0.001000000047497451305389404296875 : max(_66, 0.001000000047497451305389404296875))), vec3(0.5)), mix(dot(_60, vec3(0.3333333432674407958984375)), _66, 0.3499999940395355224609375));
}
