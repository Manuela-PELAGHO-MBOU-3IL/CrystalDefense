#version 330 core

layout(location = 0) in vec3 localPosition;
layout(location = 1) in vec3 localNormal;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

uniform float uMode;

out vec3 worldPosition;
out vec3 worldNormal;
out vec3 crystalPosition;

void main()
{
    vec4 world =
        vec4(localPosition, 1.0) * uModel;

    worldNormal = normalize(
        localNormal * transpose(inverse(mat3(uModel)))
    );

    // Slightly offset the frost overlay.
    if (uMode > 0.5 && uMode < 1.5)
        world.xyz += worldNormal * 0.004;

    worldPosition = world.xyz;
    crystalPosition = localPosition;

    gl_Position = world * uView * uProjection;
}
