#version 330 core

in vec3 worldPosition;
in vec3 worldNormal;
in vec3 crystalPosition;

uniform vec3 uCameraPosition;
uniform vec3 uIceColor;
uniform vec3 uCenter;

uniform float uTime;
uniform float uGrowth;
uniform float uOpacity;
uniform float uMode;

out vec4 outColor;

float hash(vec3 p)
{
    return fract(
        sin(dot(p, vec3(127.1,311.7,74.7)))
        * 43758.5453
    );
}

// Sharp irregular ice fractures.
float fracture(vec3 p)
{
    vec3 cell = floor(p);
    vec3 local = fract(p);

    float a = 10.0;
    float b = 10.0;

    for (int x = -1; x <= 1; x++)
    for (int y = -1; y <= 1; y++)
    for (int z = -1; z <= 1; z++)
    {
        vec3 offset = vec3(x,y,z);
        vec3 id = cell + offset;

        vec3 point = vec3(
            hash(id),
            hash(id + 17.0),
            hash(id + 31.0)
        );

        float d = length(
            offset + point - local
        );

        if (d < a)
        {
            b = a;
            a = d;
        }
        else if (d < b)
        {
            b = d;
        }
    }

    return 1.0 -
        smoothstep(0.018, 0.075, b-a);
}

void main()
{
    vec3 cyan = vec3(0.05,0.75,1.0);
    vec3 whiteIce = vec3(0.85,0.97,1.0);
    vec3 deepBlue = vec3(0.015,0.07,0.24);

    // Frozen ground with radial fractures.
    if (uMode > 1.5)
    {
        vec2 p = crystalPosition.xz;
        float r = length(p);

        if (r > 1.0)
            discard;

        float angle = atan(p.y,p.x);

        float brokenEdge =
            0.83 +
            0.07 * sin(angle * 11.0) +
            0.04 * sin(angle * 23.0);

        float coverage = 1.0 -
            smoothstep(
                brokenEdge - 0.15,
                brokenEdge,
                r
            );

        float cracks = fracture(
            vec3(p.x * 5.0, 0.2, p.y * 5.0)
        );

        float radial =
            abs(sin(
                angle * 7.0 +
                sin(r * 18.0) * 0.55
            ));

        float rays = 1.0 -
            smoothstep(0.02,0.13,radial);

        rays *= smoothstep(0.1,0.3,r);

        float energy =
            0.9 + 0.1 * sin(uTime * 6.0);

        vec3 color = mix(
            deepBlue,
            cyan,
            clamp(cracks + rays,0.0,1.0)
        );

        color += whiteIce *
            cracks * 0.65;

        float alpha = coverage *
            (0.30 + cracks * 0.6 + rays * 0.4);

        outColor = vec4(
            clamp(color,0.0,1.0),
            clamp(alpha * uOpacity * energy,0.0,1.0)
        );

        return;
    }

    vec3 N = normalize(worldNormal);

    vec3 V = normalize(
        uCameraPosition - worldPosition
    );

    vec3 L = normalize(
        vec3(0.5,1.0,0.4)
    );

    vec3 H = normalize(L+V);

    float diffuse = max(dot(N,L),0.0);

    float fresnel = pow(
        1.0-clamp(dot(N,V),0.0,1.0),
        2.0
    );

    float specular = pow(
        max(dot(N,H),0.0),
        48.0
    );

    float cracks = fracture(
        (worldPosition-uCenter) * 3.8
    );

    float pulse =
        0.92 + 0.08 * sin(uTime * 5.0);

    vec3 color = mix(
        deepBlue,
        uIceColor,
        diffuse * 0.65 + 0.15
    );

    color += cyan * fresnel * 0.9;
    color += whiteIce * specular;
    color += whiteIce * cracks * 0.7 * pulse;

    float alpha = uOpacity;

    // Thick frost coating.
    if (uMode > 0.5)
    {
        float height =
            worldPosition.y-uCenter.y;

        float limit =
            mix(-0.15,3.0,uGrowth);

        float frost = 1.0 -
            smoothstep(
                limit-0.18,
                limit+0.18,
                height
            );

        alpha *= frost * clamp(
            0.76 + fresnel * 0.18 +
            cracks * 0.08,
            0.0,1.0
        );
    }

    if (alpha < 0.01)
        discard;

    outColor = vec4(
        clamp(color,0.0,1.0),
        alpha
    );
}
