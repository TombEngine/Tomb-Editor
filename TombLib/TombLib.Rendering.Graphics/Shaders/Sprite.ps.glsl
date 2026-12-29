#version 430

layout(binding = 1) uniform sampler2DArray SPIRV_Cross_CombinedAtlasAtlasSamp;

layout(location = 0) in vec2 in_var_TEXCOORD0;
layout(location = 1) in vec4 in_var_COLOR;
layout(location = 2) flat in uint in_var_TEXCOORD1;
layout(location = 3) in vec4 in_var_TEXCOORD2;
layout(location = 0) out vec4 out_var_SV_Target;

void main()
{
    out_var_SV_Target = (texture(SPIRV_Cross_CombinedAtlasAtlasSamp, vec3(in_var_TEXCOORD0, float(in_var_TEXCOORD1))) * in_var_COLOR) + vec4(in_var_TEXCOORD2.xyz, 0.0);
}
