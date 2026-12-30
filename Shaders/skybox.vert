#version 330 core

layout (location = 0) in vec3 aPos;

out vec3 TexCoords;

uniform mat4 uView;
uniform mat4 uProjection;

void main()
{
    TexCoords = aPos;
    // Remove translation from the view matrix so the skybox always stays centered on the camera
    mat4 viewNoTranslation = mat4(mat3(uView));
    vec4 pos = uProjection * viewNoTranslation * vec4(aPos, 1.0);
    // Force depth to 1.0 (far plane) for DepthFunc.Lequal
    gl_Position = pos.xyww;
}
