using System;
using System.Diagnostics;
using Engine;
using Engine.Geometry;
using Engine.OpenGL;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using CrystalDefense.PlayerAndProjectiles;
using CrystalDefenseGame.Materials.Ice;

namespace CrystalDefenseGame.Enemies;

public sealed class ShadowRunnerFreezeEffect : IDisposable
{
    private readonly Mesh _iceMesh;
    private readonly Mesh _groundMesh;

    private readonly IceMaterial _frost;
    private readonly IceMaterial _particle;
    private readonly IceMaterial _circle;

    private readonly Stopwatch _releaseClock = new();

    private bool _wasFrozen;
    private Vector3 _lastCenter;
    private float _lastRadius;

    public ShadowRunnerFreezeEffect()
    {
        _iceMesh = CreateIceMesh();
        _groundMesh = CreateGroundMesh();

        _frost = new IceMaterial(
            new Vector3(0.30f, 0.65f, 0.95f)
        ) { Mode = 1.0f };

        _particle = new IceMaterial(
            new Vector3(0.15f, 0.75f, 1.0f)
        );

        _circle = new IceMaterial(
            new Vector3(0.10f, 0.80f, 1.0f)
        ) { Mode = 2.0f };
    }

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera,
        Player player)
    {
        if (player.IsKnockedOut)
        {
            _wasFrozen = false;
            _releaseClock.Reset();
            return;
        }

        if (!player.IsFrozen && _wasFrozen)
            _releaseClock.Restart();

        _wasFrozen = player.IsFrozen;

        if (!player.IsFrozen &&
            (!_releaseClock.IsRunning ||
             _releaseClock.Elapsed.TotalSeconds >= 0.85))
        {
            _releaseClock.Reset();
            return;
        }

        // Preserve the renderer's OpenGL state.
        bool blending = GL.IsEnabled(EnableCap.Blend);

        GL.GetBoolean(
            GetPName.DepthWritemask,
            out bool depthWrite
        );

        GL.GetInteger(GetPName.BlendSrcRgb, out int srcRgb);
        GL.GetInteger(GetPName.BlendDstRgb, out int dstRgb);
        GL.GetInteger(GetPName.BlendSrcAlpha, out int srcAlpha);
        GL.GetInteger(GetPName.BlendDstAlpha, out int dstAlpha);

        GL.Enable(EnableCap.Blend);

        GL.BlendFunc(
            BlendingFactor.SrcAlpha,
            BlendingFactor.OneMinusSrcAlpha
        );

        GL.DepthMask(false);

        try
        {
            if (player.IsFrozen)
            {
                _releaseClock.Reset();

                _lastCenter = player.Position;
                _lastRadius = player.Radius;

                float t =
                    player.FreezeProgress *
                    Player.FreezeDuration;

                float growth = Math.Clamp(
                    t / 0.22f, 0.0f, 1.0f
                );

                _frost.Time = t;
                _frost.Center = player.Position;
                _frost.Growth = growth;
                _frost.Opacity = 1.0f;

                player.DrawFrost(
                    renderer, camera, _frost
                );

                DrawCircle(
                    renderer, camera,
                    player.Position,
                    player.Radius + 0.85f,
                    t, growth * 0.85f
                );

                DrawParticles(
                    renderer, camera,
                    player.Position,
                    player.Radius, t, growth
                );

                DrawIceSpikes(
                    renderer, camera,
                    player.Position,
                    player.Radius, t
                );

                if (t < 0.45f)
                {
                    float wave = t / 0.45f;

                    DrawCircle(
                        renderer, camera,
                        player.Position,
                        player.Radius + 0.3f +
                        wave * 3.2f,
                        t, (1.0f - wave) * 0.8f
                    );
                }
            }
            else
            {
                DrawShatter(
                    renderer, camera,
                    (float)_releaseClock.Elapsed.TotalSeconds
                );
            }
        }
        finally
        {
            GL.DepthMask(depthWrite);

            GL.BlendFuncSeparate(
                (BlendingFactorSrc)srcRgb,
                (BlendingFactorDest)dstRgb,
                (BlendingFactorSrc)srcAlpha,
                (BlendingFactorDest)dstAlpha
            );

            if (!blending)
                GL.Disable(EnableCap.Blend);
        }
    }

    // Violent ice eruption around the frozen knight.
    private void DrawIceSpikes(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 center,
        float radius,
        float time)
    {
        float growth = Math.Clamp(
            time / 0.18f, 0.0f, 1.0f
        );

        growth = 1.0f -
            MathF.Pow(1.0f - growth, 3.0f);

        if (growth < 0.001f)
            return;

        _particle.Time = time;
        _particle.Center = center;
        _particle.Opacity = 1.0f;

        for (int i = 0; i < 11; i++)
        {
            float angle =
                i * 2.0f * MathF.PI / 11.0f
                + 0.18f * MathF.Sin(i * 3.7f);

            float variation =
                0.5f + 0.5f *
                MathF.Abs(MathF.Sin(i * 2.7f));

            float height =
                (0.25f + variation * 0.48f)
                * growth;

            float width =
                (0.08f + variation * 0.08f)
                * growth;

            float r =
                radius + 0.22f +
                0.18f * MathF.Sin(i * 4.1f);

            Vector3 position = center +
                new Vector3(
                    MathF.Cos(angle) * r,
                    height * 0.75f,
                    MathF.Sin(angle) * r
                );

            Matrix4 model =
                Matrix4.CreateScale(
                    width, height, width * 0.8f
                ) *
                Matrix4.CreateRotationZ(
                    0.18f + variation * 0.35f
                ) *
                Matrix4.CreateRotationY(-angle) *
                Matrix4.CreateTranslation(position);

            renderer.Draw(
                _iceMesh, _particle, model, camera
            );
        }
    }

    private void DrawCircle(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 center,
        float radius,
        float time,
        float opacity)
    {
        _circle.Time = time;
        _circle.Center = center;
        _circle.Opacity = opacity;

        Matrix4 model =
            Matrix4.CreateScale(radius, 1.0f, radius) *
            Matrix4.CreateTranslation(
                center.X, 0.035f, center.Z
            );

        renderer.Draw(
            _groundMesh, _circle, model, camera
        );
    }

    private void DrawParticles(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 center,
        float radius,
        float time,
        float growth)
    {
        _particle.Time = time;
        _particle.Center = center;
        _particle.Opacity = growth * 0.85f;

        for (int i = 0; i < 40; i++)
        {
            float angle =
                i * 2.399963f + time * 0.55f;

            float r = radius + 0.15f +
                0.25f * MathF.Sin(i * 3.1f);

            float height = 0.12f +
                ((i * 0.137f + time * 0.38f) % 1.0f)
                * 1.65f;

            float size = (
                0.045f + 0.035f *
                MathF.Abs(MathF.Sin(i * 2.7f))
            ) * growth;

            if (size < 0.001f)
                continue;

            Vector3 position = center +
                new Vector3(
                    MathF.Cos(angle) * r,
                    height,
                    MathF.Sin(angle) * r
                );

            DrawShard(
                renderer, camera,
                position, size, angle, time
            );
        }
    }

    private void DrawShatter(
        OpenGlRenderer renderer,
        Camera camera,
        float time)
    {
        float fade = Math.Clamp(
            1.0f - time / 0.85f,
            0.0f, 1.0f
        );

        _particle.Time = time;
        _particle.Center = _lastCenter;
        _particle.Opacity = fade;

        for (int i = 0; i < 72; i++)
        {
            float angle = i * 2.399963f;

            float speed = 1.6f +
                MathF.Abs(MathF.Sin(i * 4.7f)) * 3.5f;

            float r = _lastRadius + time * speed;

            float height = MathF.Max(
                0.05f,
                0.2f + (i % 9) * 0.14f +
                time * 2.1f - 4.9f * time * time
            );

            Vector3 position = _lastCenter +
                new Vector3(
                    MathF.Cos(angle) * r,
                    height,
                    MathF.Sin(angle) * r
                );

            float size = (
                0.065f + (i % 5) * 0.018f
            ) * fade;

            if (size > 0.001f)
            {
                DrawShard(
                    renderer, camera,
                    position, size, angle, time * 4.0f
                );
            }
        }

        DrawCircle(
            renderer, camera,
            _lastCenter,
            _lastRadius + 0.6f + time * 2.5f,
            time, fade * 0.65f
        );
    }

    private void DrawShard(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 position,
        float size,
        float angle,
        float time)
    {
        Matrix4 model =
            Matrix4.CreateScale(
                size, size * 2.4f, size
            ) *
            Matrix4.CreateRotationZ(angle + time) *
            Matrix4.CreateRotationY(time * 2.0f) *
            Matrix4.CreateTranslation(position);

        renderer.Draw(
            _iceMesh, _particle, model, camera
        );
    }

    private static Mesh CreateGroundMesh()
    {
        Vertex[] vertices =
        {
            new Vertex(
                new Vector3(-1, 0, -1),
                Vector3.UnitY, Vector2.Zero
            ),
            new Vertex(
                new Vector3(-1, 0, 1),
                Vector3.UnitY, Vector2.Zero
            ),
            new Vertex(
                new Vector3(1, 0, 1),
                Vector3.UnitY, Vector2.Zero
            ),
            new Vertex(
                new Vector3(1, 0, -1),
                Vector3.UnitY, Vector2.Zero
            )
        };

        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        return new Mesh(
            new MeshData(vertices, indices)
        );
    }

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

        Vertex[] vertices = new Vertex[faces.Length];
        uint[] indices = new uint[faces.Length];

        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = points[faces[i]];
            Vector3 b = points[faces[i + 1]];
            Vector3 c = points[faces[i + 2]];

            Vector3 normal =
                Vector3.Cross(b - a, c - a);

            normal.Normalize();

            vertices[i] =
                new Vertex(a, normal, Vector2.Zero);

            vertices[i + 1] =
                new Vertex(b, normal, Vector2.Zero);

            vertices[i + 2] =
                new Vertex(c, normal, Vector2.Zero);

            indices[i] = (uint)i;
            indices[i + 1] = (uint)(i + 1);
            indices[i + 2] = (uint)(i + 2);
        }

        return new Mesh(
            new MeshData(vertices, indices)
        );
    }

    public void Dispose()
    {
        _iceMesh.Dispose();
        _groundMesh.Dispose();
    }
}
