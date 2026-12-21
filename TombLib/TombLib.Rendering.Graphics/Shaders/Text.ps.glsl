#version 430

layout(binding = 1) uniform sampler2D SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec2 in_var_TEXCOORD0;
layout(location = 1) in vec4 in_var_COLOR;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    out_var_SV_Target = vec4(in_var_COLOR.xyz, in_var_COLOR.w * texture(SPIRV_Cross_CombinedAtlasAtlasSamp, in_var_TEXCOORD0).w);
}

