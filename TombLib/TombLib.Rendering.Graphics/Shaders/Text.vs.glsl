#version 430

layout(binding = 0, std140) uniform type_TextParams
{
    vec4 InvViewport;
    vec4 _pad0;
    vec4 _pad1;
    vec4 _pad2;
} TextParams;

layout(location = 0) in vec2 in_var_POSITION;
layout(location = 1) in vec2 in_var_TEXCOORD0;
layout(location = 2) in vec4 in_var_COLOR;
layout(location = 0) out vec2 out_var_TEXCOORD0;
layout(location = 1) out vec4 out_var_COLOR;

void main()
{
    gl_Position = vec4((in_var_POSITION.x * TextParams.InvViewport.x) - 1.0, 1.0 - (in_var_POSITION.y * TextParams.InvViewport.y), 0.0, 1.0);
    out_var_TEXCOORD0 = in_var_TEXCOORD0;
    out_var_COLOR = in_var_COLOR;
}

