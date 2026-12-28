#version 330 core

in vec3 FragPos;
in vec3 Normal;
in vec2 TexCoord;

out vec4 FragColor;

uniform vec3 uLightPos;
uniform vec3 uLightColor;
uniform vec3 uViewPos;

uniform vec3 uObjectColor;
uniform bool uUseTexture;
uniform sampler2D uTexture;

uniform float uAmbientStrength;
uniform float uSpecularStrength;
uniform float uShininess;
uniform float uAlpha;

uniform bool uUseSeabedPattern;
uniform vec3 uFogColor;
uniform float uFogDensity;

void main()
{
    vec3 baseColor = uObjectColor;

    if (uUseTexture)
    {
        vec4 texSample = texture(uTexture, TexCoord);
        baseColor *= texSample.rgb;
    }
    else if (uUseSeabedPattern)
    {
        // Subtle sandy ripples and deep-sea seabed variation
        float ripple = 0.5 + 0.5 * sin(FragPos.x * 0.45 + sin(FragPos.z * 0.35) * 1.4);
        float patchVar = 0.5 + 0.5 * sin(FragPos.x * 0.12) * cos(FragPos.z * 0.12);
        vec3 darkSand = baseColor * 0.78;
        vec3 lightSand = baseColor * 1.15;
        baseColor = mix(darkSand, lightSand, ripple * 0.45 + patchVar * 0.55);
    }

    // Ambient
    vec3 ambient = uAmbientStrength * uLightColor;

    // Diffuse (angled light source illuminates top and sides)
    vec3 norm = normalize(Normal);
    vec3 lightDir = normalize(uLightPos - FragPos);
    float diff = max(dot(norm, lightDir), 0.0);
    vec3 diffuse = diff * uLightColor;

    // Specular (Phong)
    vec3 viewDir = normalize(uViewPos - FragPos);
    vec3 reflectDir = reflect(-lightDir, norm);
    float spec = pow(max(dot(viewDir, reflectDir), 0.0), uShininess);
    vec3 specular = uSpecularStrength * spec * uLightColor;

    vec3 litColor = (ambient + diffuse + specular) * baseColor;

    // Underwater exponential depth fog
    float dist = length(uViewPos - FragPos);
    float fogFactor = clamp(exp(-pow(dist * uFogDensity, 1.5)), 0.0, 1.0);
    vec3 finalColor = mix(uFogColor, litColor, fogFactor);

    FragColor = vec4(finalColor, uAlpha);
}
