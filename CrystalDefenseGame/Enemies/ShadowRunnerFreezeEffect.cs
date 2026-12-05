using System;
using Engine;
using Engine.Geometry;
using Engine.Materials;
using Engine.Materials.UnlitTexture;
using Engine.OpenGL;
using OpenTK.Mathematics;
using CrystalDefense.PlayerAndProjectiles;

namespace CrystalDefenseGame.Enemies;

public sealed class ShadowRunnerFreezeEffect : IDisposable
{
    private readonly Mesh _iceMesh;

    private readonly Texture _iceTexture;
    private readonly Texture _lightIceTexture;

    private readonly Material _iceMaterial;
    private readonly Material _lightIceMaterial;

    // =====================================================
    // SETTINGS
    // =====================================================

    private const int CrystalCount = 12;

    private const int GroundCrystalCount = 10;

    // =====================================================
    // CONSTRUCTOR
    // =====================================================

    public ShadowRunnerFreezeEffect()
    {
        _iceMesh = CreateIceMesh();

        // Blue ice texture.

        _iceTexture = Texture.FromColor(
            40,
            175,
            255
        );

        // Light cyan ice texture.

        _lightIceTexture = Texture.FromColor(
            165,
            235,
            255
        );

        _iceMaterial = new UnlitTextureMaterial(
            _iceTexture
        );

        _lightIceMaterial = new UnlitTextureMaterial(
            _lightIceTexture
        );
    }

    // =====================================================
    // CREATE ICE CRYSTAL GEOMETRY
    // =====================================================

    private static Mesh CreateIceMesh()
    {
        Vector3[] points =
        {
            new Vector3(0, 1, 0),

            new Vector3(0, -1, 0),

            new Vector3(1, 0, 0),

            new Vector3(0, 0, 1),

            new Vector3(-1, 0, 0),

            new Vector3(0, 0, -1)
        };

        int[] faces =
        {
            0, 3, 2,
            0, 4, 3,
            0, 5, 4,
            0, 2, 5,

            1, 2, 3,
            1, 3, 4,
            1, 4, 5,
            1, 5, 2
        };

        Vertex[] vertices =
            new Vertex[faces.Length];

        uint[] indices =
            new uint[faces.Length];

        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = points[faces[i]];

            Vector3 b = points[faces[i + 1]];

            Vector3 c = points[faces[i + 2]];

            Vector3 normal =
                Vector3.Cross(
                    b - a,
                    c - a
                );

            normal.Normalize();

            vertices[i] = new Vertex(
                a,
                normal,
                Vector2.Zero
            );

            vertices[i + 1] = new Vertex(
                b,
                normal,
                Vector2.Zero
            );

            vertices[i + 2] = new Vertex(
                c,
                normal,
                Vector2.Zero
            );

            indices[i] = (uint)i;

            indices[i + 1] = (uint)(i + 1);

            indices[i + 2] = (uint)(i + 2);
        }

        return new Mesh(
            new MeshData(
                vertices,
                indices
            )
        );
    }

    // =====================================================
    // DRAW FREEZE EFFECT
    // =====================================================

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera,
        Player player)
    {
        // Draw only when the player is frozen.

        if (!player.IsFrozen ||
            player.IsKnockedOut)
        {
            return;
        }

        float progress = Math.Clamp(
            player.FreezeProgress,
            0.0f,
            1.0f
        );

        float elapsed =
            progress * Player.FreezeDuration;

        Vector3 center = player.Position;

        // Ice grows during the first 0.15 seconds.

        float growth = Math.Clamp(
            elapsed / 0.15f,
            0.0f,
            1.0f
        );

        growth = MathF.Max(
            0.05f,
            growth
        );

        // Ice breaks near the end of the freeze.

        float shatter = Math.Clamp(
            (progress - 0.80f) / 0.20f,
            0.0f,
            1.0f
        );

        // Large ice crystals around the player.

        DrawBodyCrystals(
            renderer,
            camera,
            player,
            center,
            growth,
            shatter
        );

        // Small ice crystals around the feet.

        DrawGroundCrystals(
            renderer,
            camera,
            player,
            center,
            growth,
            shatter
        );
    }

    // =====================================================
    // ICE CRYSTALS AROUND THE PLAYER
    // =====================================================

    private void DrawBodyCrystals(
        OpenGlRenderer renderer,
        Camera camera,
        Player player,
        Vector3 center,
        float growth,
        float shatter)
    {
        float radius =
            player.Radius + 0.12f;

        for (int i = 0; i < CrystalCount; i++)
        {
            // Distribute crystals around the player.

            float angle =
                i * MathF.PI * 2.0f / CrystalCount;

            // Give crystals slightly different sizes.

            float variation =
                0.85f +
                0.15f * MathF.Sin(i * 2.4f);

            float crystalHeight =
                0.75f * variation;

            float crystalWidth =
                0.19f * variation;

            // Move crystals away during destruction.

            float currentRadius =
                radius + shatter * 0.85f;

            Vector3 position =
                center +
                new Vector3(
                    MathF.Cos(angle) * currentRadius,

                    crystalHeight * growth +
                    shatter * 0.35f,

                    MathF.Sin(angle) * currentRadius
                );

            // Shrink crystals during destruction.

            float fade =
                1.0f - shatter;

            float width =
                crystalWidth * growth * fade;

            float height =
                crystalHeight * growth * fade;

            if (width <= 0.001f)
                continue;

            Matrix4 modelMatrix =
                Matrix4.CreateScale(
                    width,
                    height,
                    width
                ) *

                Matrix4.CreateRotationZ(
                    0.12f + shatter * 1.2f
                ) *

                Matrix4.CreateRotationY(
                    angle + shatter * 2.0f
                ) *

                Matrix4.CreateTranslation(
                    position
                );

            // Alternate between blue and light cyan.

            Material material =
                i % 3 == 0
                    ? _lightIceMaterial
                    : _iceMaterial;

            renderer.Draw(
                _iceMesh,
                material,
                modelMatrix,
                camera
            );
        }
    }

    // =====================================================
    // SMALL ICE CRYSTALS ON THE GROUND
    // =====================================================

    private void DrawGroundCrystals(
        OpenGlRenderer renderer,
        Camera camera,
        Player player,
        Vector3 center,
        float growth,
        float shatter)
    {
        for (int i = 0;
             i < GroundCrystalCount;
             i++)
        {
            float angle =
                i * MathF.PI * 2.0f /
                GroundCrystalCount;

            float radius =
                player.Radius +
                0.35f +
                shatter * 0.65f;

            float size =
                0.13f *
                growth *
                (1.0f - shatter);

            if (size <= 0.001f)
                continue;

            Vector3 position =
                center +
                new Vector3(
                    MathF.Cos(angle) * radius,

                    0.12f + shatter * 0.25f,

                    MathF.Sin(angle) * radius
                );

            Matrix4 modelMatrix =
                Matrix4.CreateScale(
                    size,
                    size * 2.5f,
                    size
                ) *

                Matrix4.CreateRotationZ(
                    0.35f + shatter
                ) *

                Matrix4.CreateRotationY(angle) *

                Matrix4.CreateTranslation(
                    position
                );

            renderer.Draw(
                _iceMesh,
                _lightIceMaterial,
                modelMatrix,
                camera
            );
        }
    }

    // =====================================================
    // DISPOSE
    // =====================================================

    public void Dispose()
    {
        _iceMesh.Dispose();

        _iceTexture.Dispose();

        _lightIceTexture.Dispose();
    }
}