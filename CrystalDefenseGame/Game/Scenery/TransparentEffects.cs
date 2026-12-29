using Engine;
using Engine.Materials.UnlitTexture;
using Engine.OpenGL;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace CrystalDefense.Game.Scenery;

// Transparent effects around the crystal (lecture 8: transparency and blending).
//
// Rules that are followed here:
//  1. Transparent things are drawn AFTER all opaque objects, so that the depth buffer already knows what is behind.
//  2. They do not write into the depth buffer (DepthMask false), otherwise they would hide what is behind them.
//  3. Blending mixes the new color with the color already in the frame buffer:
//       additive           result = source + destination                         (glow, order does not matter)
//       constant alpha     result = source * a + destination * (1 - a)           (shield, a is set for the whole draw call)
//  4. A closed translucent object is drawn back to front: first its far side (front faces culled),
//     then its near side (back faces culled).
//
// The engine materials always write alpha 1.0, so the transparency comes from the blend function and not from
// the texture (the engine must not be changed).
public sealed class TransparentEffects
{
    // Center of the shield sphere in the model of Arena_Shield.obj: it is built around the crystal.
    private static readonly Vector3 CrystalCenter = new(0.0f, 2.0f, 0.0f);

    private readonly Mesh _shieldMesh;
    private readonly UnlitTextureMaterial _shieldMaterial;
    private readonly Mesh _haloMesh;
    private readonly UnlitTextureMaterial _haloMaterial;
    private float _time;

    // shieldMesh/shieldTexture: Arena_Shield.obj / shield_color.png, haloMesh: the mesh of the crystal itself.
    public TransparentEffects(
        Mesh shieldMesh,
        Texture shieldTexture,
        Mesh haloMesh,
        Texture haloTexture)
    {
        _shieldMesh = shieldMesh;
        _haloMesh = haloMesh;
        _shieldMaterial = new UnlitTextureMaterial(shieldTexture);
        _haloMaterial = new UnlitTextureMaterial(haloTexture);
    }

    public void Update(float deltaTime) => _time += deltaTime;

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 crystalPosition,
        float healthPercentage)
    {
        bool blendWasEnabled = GL.IsEnabled(EnableCap.Blend);

        GL.Enable(EnableCap.Blend);
        GL.DepthMask(false);

        // 1. Glow: the crystal drawn again, 18 % bigger, added to what is already on the screen.
        GL.BlendFunc(BlendingFactor.One, BlendingFactor.One);

        float pulse = 0.75f + 0.25f * MathF.Sin(_time * 2.4f);
        _haloMaterial.Tint = new Vector3(0.45f, 0.20f, 0.70f) * pulse;

        // scale around the middle of the crystal, then move it to its place
        Matrix4 haloMatrix =
            Matrix4.CreateTranslation(-CrystalCenter) *
            Matrix4.CreateScale(1.18f) *
            Matrix4.CreateTranslation(CrystalCenter) *
            Matrix4.CreateTranslation(crystalPosition);

        renderer.Draw(_haloMesh, _haloMaterial, haloMatrix, camera);

        // 2. Shield: constant alpha, barely visible when the crystal is healthy, clearly visible when it is in danger.
        float danger = 1.0f - Math.Clamp(healthPercentage, 0.0f, 1.0f);
        float alpha = 0.10f + 0.32f * danger + 0.03f * MathF.Sin(_time * 3.0f);

        GL.BlendFunc(BlendingFactor.ConstantAlpha, BlendingFactor.OneMinusConstantAlpha);
        GL.BlendColor(0.0f, 0.0f, 0.0f, alpha);

        Matrix4 shieldMatrix = Matrix4.CreateTranslation(crystalPosition);

        // far side first (front faces are culled) ...
        GL.CullFace(TriangleFace.Front);
        renderer.Draw(_shieldMesh, _shieldMaterial, shieldMatrix, camera);

        // ... then the near side (back faces are culled, as everywhere else in the game)
        GL.CullFace(TriangleFace.Back);
        renderer.Draw(_shieldMesh, _shieldMaterial, shieldMatrix, camera);

        // back to the state the rest of the game expects
        GL.DepthMask(true);

        if (!blendWasEnabled)
            GL.Disable(EnableCap.Blend);
    }
}
