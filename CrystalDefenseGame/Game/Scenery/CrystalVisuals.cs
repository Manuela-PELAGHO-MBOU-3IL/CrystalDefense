using CrystalDefense.Core;
using Engine;
using Engine.Materials;
using Engine.Materials.ReflectionMapping;
using Engine.Materials.WaveDistortion;
using Engine.OpenGL;
using OpenTK.Mathematics;

namespace CrystalDefense.Game.Scenery;

// How the crystal looks.
//  - normal: reflection mapping (lecture 3). The vertex shader looks up an environment texture with the
//    x and y of the normal in view space, so the facets of the crystal reflect the sky and the light.
//  - critical (health below CriticalHealth): wave distortion. The vertex shader pushes the vertices along a sine
//    wave, so the crystal looks unstable. The strength of the wave is fixed in the shader (the engine must not be
//    changed), so it is switched on at a threshold instead of growing smoothly.
public sealed class CrystalVisuals
{
    // Fraction of the maximum health under which the crystal starts to wobble. Set it to 0 to switch the effect off.
    public const float CriticalHealth = 0.35f;

    private readonly ReflectionMappingMaterial _reflective;
    private readonly WaveDistortionMaterial _unstable;
    private float _time;

    // environment: crystal_env.png (reflection map), crystalTexture: crystal_color.png
    public CrystalVisuals(Texture environment, Texture crystalTexture)
    {
        _reflective = new ReflectionMappingMaterial(environment);
        _unstable = new WaveDistortionMaterial(crystalTexture);
    }

    public void Update(float deltaTime)
    {
        _time += deltaTime;

        // Wobble is the phase of the wave: increasing it makes the wave travel across the crystal.
        _unstable.Wobble = _time * 7.0f;

        // a nervous flicker between white and cyan
        _unstable.Tint = new Vector3(
            0.70f + 0.30f * MathF.Sin(_time * 9.0f),
            0.95f,
            1.0f
        );
    }

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera,
        GameObject crystal,
        float healthPercentage)
    {
        Material material =
            healthPercentage < CriticalHealth
                ? _unstable
                : _reflective;

        renderer.Draw(
            crystal.Mesh,
            material,
            crystal.ModelMatrix,
            camera
        );
    }
}
