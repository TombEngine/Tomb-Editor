#version 430

layout(binding = 0, std140) uniform type_SpriteParams
{
    vec4 InvViewport;
    vec4 _pad0;
    vec4 _pad1;
    vec4 _pad2;
} SpriteParams;

layout(location = 0) in vec3 in_var_POSITION;
layout(location = 1) in vec2 in_var_TEXCOORD0;
layout(location = 2) in vec4 in_var_COLOR;
layout(location = 3) in uint in_var_TEXCOORD1;
layout(location = 4) in vec4 in_var_TEXCOORD2;
layout(location = 0) out vec2 out_var_TEXCOORD0;
layout(location = 1) out vec4 out_var_COLOR;
layout(location = 2) flat out uint out_var_TEXCOORD1;
layout(location = 3) out vec4 out_var_TEXCOORD2;

void main()
{
    gl_Position = vec4((in_var_POSITION.x * SpriteParams.InvViewport.x) - 1.0, 1.0 - (in_var_POSITION.y * SpriteParams.InvViewport.y), in_var_POSITION.z, 1.0);
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_COLOR = in_var_COLOR;
    out_var_TEXCOORD1 = in_var_TEXCOORD1;
    out_var_TEXCOORD2 = in_var_TEXCOORD2;
}
