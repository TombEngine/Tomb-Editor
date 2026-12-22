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
    vec4 _45 = texture(SPIRV_Cross_CombinedAtlasAtlasSamp, in_var_TEXCOORD0);
    vec3 _54;
    if (TextParams.InvViewport.z == 1.0)
    {
        _54 = _45.xyz;
    }
    else
    {
        _54 = _45.www;
    }
    vec3 _58 = clamp(((_54 - vec3(0.5)) * 1.33333337306976318359375) + vec3(0.5), vec3(0.0), vec3(1.0));
    out_var_SV_Target = vec4(in_var_COLOR.xyz * _58, in_var_COLOR.w * dot(_58, vec3(0.3333333432674407958984375)));
}
