using System;

using Engine;
using Engine.OpenGL;
using Engine.Materials;

using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace CrystalDefenseGame.Enemies;

public sealed class EnemyAttackEffect : IDisposable
{
    public const float AttackDuration = 3.0f;
    public const float ImpactTime = 2.45f;

    private const float BeamStart = 2.0f;
    private const float BeamEnd = 2.9f;

    private const int Segments = 80;

    private const float WaveAmplitude = 0.18f;
    private const float WaveFrequency = 4.0f;
    private const float WaveSpeed = 30.0f;

    private const float BeamWidth = 0.09f;

    private const float CrystalTargetHeight = 1.15f;

    private int _vao;
    private int _vbo;
    private int _program;

    private bool _initialized;

    private readonly float[] _vertices =
        new float[(Segments + 1) * 2 * 4];

    // =============================================
    // CONSTRUCTOR
    // =============================================

    public EnemyAttackEffect(
        Mesh mesh,
        Material material)
    {
        // Kept for compatibility with EnemySpawner.
    }

    // =============================================
    // VERTEX SHADER
    // =============================================

    private const string VertexShader = @"
        #version 330 core

        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in float aSide;

        uniform mat4 uView;
        uniform mat4 uProjection;

        out float vSide;

        void main()
        {
            vSide = aSide;

            gl_Position =
                uProjection *
                uView *
                vec4(aPosition, 1.0);
        }
    ";

    // =============================================
    // FRAGMENT SHADER - PURPLE GLOW
    // =============================================

    private const string FragmentShader = @"
        #version 330 core

        in float vSide;

        uniform float uIntensity;

        out vec4 outColor;

        void main()
        {
            float distanceFromCenter = abs(vSide);

            float halo = exp(
                -distanceFromCenter *
                 distanceFromCenter * 5.0
            );

            float core = exp(
                -distanceFromCenter *
                 distanceFromCenter * 65.0
            );

            float edge = 1.0 - smoothstep(
                0.75,
                1.0,
                distanceFromCenter
            );

            vec3 purple = vec3(
                0.65,
                0.02,
                1.0
            );

            vec3 brightPurple = vec3(
                0.95,
                0.65,
                1.0
            );

            vec3 color =
                purple * halo * 0.8 +
                brightPurple * core;

            float alpha =
                max(halo * 0.65, core) *
                edge *
                uIntensity;

            outColor = vec4(color, alpha);
        }
    ";

    // =============================================
    // COMPILE SHADER
    // =============================================

    private static int CompileShader(
        ShaderType type,
        string source)
    {
        int shader = GL.CreateShader(type);

        GL.ShaderSource(shader, source);

        GL.CompileShader(shader);

        GL.GetShader(
            shader,
            ShaderParameter.CompileStatus,
            out int success
        );

        if (success == 0)
        {
            string error =
                GL.GetShaderInfoLog(shader);

            GL.DeleteShader(shader);

            throw new Exception(error);
        }

        return shader;
    }

    // =============================================
    // INITIALIZE OPENGL
    // =============================================

    private void Initialize()
    {
        if (_initialized)
            return;

        int vertex = CompileShader(
            ShaderType.VertexShader,
            VertexShader
        );

        int fragment = CompileShader(
            ShaderType.FragmentShader,
            FragmentShader
        );

        _program = GL.CreateProgram();

        GL.AttachShader(_program, vertex);

        GL.AttachShader(_program, fragment);

        GL.LinkProgram(_program);

        GL.GetProgram(
            _program,
            GetProgramParameterName.LinkStatus,
            out int success
        );

        GL.DeleteShader(vertex);

        GL.DeleteShader(fragment);

        if (success == 0)
        {
            string error =
                GL.GetProgramInfoLog(_program);

            GL.DeleteProgram(_program);

            _program = 0;

            throw new Exception(error);
        }

        GL.GetInteger(
            GetPName.VertexArrayBinding,
            out int oldVao
        );

        GL.GetInteger(
            GetPName.ArrayBufferBinding,
            out int oldVbo
        );

        _vao = GL.GenVertexArray();

        _vbo = GL.GenBuffer();

        GL.BindVertexArray(_vao);

        GL.BindBuffer(
            BufferTarget.ArrayBuffer,
            _vbo
        );

        GL.BufferData(
            BufferTarget.ArrayBuffer,
            _vertices.Length * sizeof(float),
            IntPtr.Zero,
            BufferUsageHint.DynamicDraw
        );

        // Position: X, Y, Z.

        GL.VertexAttribPointer(
            0,
            3,
            VertexAttribPointerType.Float,
            false,
            4 * sizeof(float),
            0
        );

        GL.EnableVertexAttribArray(0);

        // Distance from the center of the beam.

        GL.VertexAttribPointer(
            1,
            1,
            VertexAttribPointerType.Float,
            false,
            4 * sizeof(float),
            3 * sizeof(float)
        );

        GL.EnableVertexAttribArray(1);

        GL.BindVertexArray(oldVao);

        GL.BindBuffer(
            BufferTarget.ArrayBuffer,
            oldVbo
        );

        _initialized = true;

        Console.WriteLine(
            "Glowing electric current initialized!"
        );
    }

    // =============================================
    // GENERATE ELECTRIC WAVE
    // =============================================

    private Vector3 GetWavePoint(
        Vector3 start,
        Vector3 target,
        Vector3 side,
        Vector3 up,
        float t,
        float time)
    {
        t = Math.Clamp(t, 0.0f, 1.0f);

        if (t <= 0.0f)
            return start;

        if (t >= 1.0f)
            return target;

        // Keep both ends attached to the hand
        // and the crystal.

        float envelope =
            MathF.Sin(t * MathF.PI);

        float wave =
            MathF.Sin(
                t * MathF.PI * 2.0f *
                WaveFrequency -
                time * WaveSpeed
            );

        float secondaryWave =
            MathF.Sin(
                t * MathF.PI * 2.0f * 7.0f +
                time * 22.0f
            );

        float horizontal =
            wave *
            WaveAmplitude *
            envelope;

        float vertical =
            secondaryWave *
            WaveAmplitude *
            0.45f *
            envelope;

        return
            start +

            (target - start) * t +

            side * horizontal +

            up * vertical;
    }

    // =============================================
    // ADD VERTEX
    // =============================================

    private void AddVertex(
        ref int index,
        Vector3 position,
        float side)
    {
        _vertices[index++] = position.X;

        _vertices[index++] = position.Y;

        _vertices[index++] = position.Z;

        _vertices[index++] = side;
    }

    // =============================================
    // BUILD CONTINUOUS ELECTRIC CURRENT
    // =============================================

    private void BuildCurrent(
        Camera camera,
        Vector3 start,
        Vector3 target,
        float time)
    {
        Vector3 direction =
            target - start;

        direction.Normalize();

        Vector3 side = Vector3.Cross(
            direction,
            Vector3.UnitY
        );

        if (side.LengthSquared < 0.0001f)
        {
            side = Vector3.UnitX;
        }

        side.Normalize();

        Vector3 up = Vector3.Cross(
            side,
            direction
        );

        up.Normalize();

        int index = 0;

        for (int i = 0; i <= Segments; i++)
        {
            float t =
                (float)i / Segments;

            Vector3 point = GetWavePoint(
                start,
                target,
                side,
                up,
                t,
                time
            );

            Vector3 previous = GetWavePoint(
                start,
                target,
                side,
                up,
                t - 1.0f / Segments,
                time
            );

            Vector3 next = GetWavePoint(
                start,
                target,
                side,
                up,
                t + 1.0f / Segments,
                time
            );

            Vector3 tangent =
                next - previous;

            if (tangent.LengthSquared < 0.0001f)
            {
                tangent = direction;
            }

            tangent.Normalize();

            Vector3 viewDirection =
                camera.Position - point;

            Vector3 ribbonSide = Vector3.Cross(
                tangent,
                viewDirection
            );

            if (ribbonSide.LengthSquared < 0.0001f)
            {
                ribbonSide = side;
            }

            ribbonSide.Normalize();

            float pulse =
                1.0f +
                0.08f *
                MathF.Sin(time * 40.0f);

            float width =
                BeamWidth * pulse;

            Vector3 left =
                point - ribbonSide * width;

            Vector3 right =
                point + ribbonSide * width;

            AddVertex(
                ref index,
                left,
                -1.0f
            );

            AddVertex(
                ref index,
                right,
                1.0f
            );
        }
    }

    // =============================================
    // RENDER GLOWING CURRENT
    // =============================================

    private void RenderCurrent(
        Camera camera,
        float intensity)
    {
        // Save the previous OpenGL state.

        bool oldBlend =
            GL.IsEnabled(EnableCap.Blend);

        bool oldCull =
            GL.IsEnabled(EnableCap.CullFace);

        GL.GetBoolean(
            GetPName.DepthWritemask,
            out bool oldDepthMask
        );

        GL.GetInteger(
            GetPName.CurrentProgram,
            out int oldProgram
        );

        GL.GetInteger(
            GetPName.VertexArrayBinding,
            out int oldVao
        );

        GL.GetInteger(
            GetPName.ArrayBufferBinding,
            out int oldVbo
        );

        GL.GetInteger(
            GetPName.BlendSrcRgb,
            out int oldSrcRgb
        );

        GL.GetInteger(
            GetPName.BlendDstRgb,
            out int oldDstRgb
        );

        GL.GetInteger(
            GetPName.BlendSrcAlpha,
            out int oldSrcAlpha
        );

        GL.GetInteger(
            GetPName.BlendDstAlpha,
            out int oldDstAlpha
        );

        int[] viewport = new int[4];

        GL.GetInteger(
            GetPName.Viewport,
            viewport
        );

        float aspectRatio =
            viewport[3] > 0

                ? (float)viewport[2] / viewport[3]

                : 1.0f;

        Matrix4 view =
            camera.ViewMatrix;

        Matrix4 projection =
            camera.GetProjectionMatrix(aspectRatio);

        try
        {
            // Additive blending creates the glow.

            GL.Enable(EnableCap.Blend);

            GL.BlendFunc(
                BlendingFactor.SrcAlpha,
                BlendingFactor.One
            );

            GL.Disable(EnableCap.CullFace);

            GL.DepthMask(false);

            GL.UseProgram(_program);

            GL.UniformMatrix4(
                GL.GetUniformLocation(
                    _program,
                    "uView"
                ),
                false,
                ref view
            );

            GL.UniformMatrix4(
                GL.GetUniformLocation(
                    _program,
                    "uProjection"
                ),
                false,
                ref projection
            );

            GL.Uniform1(
                GL.GetUniformLocation(
                    _program,
                    "uIntensity"
                ),
                intensity
            );

            GL.BindVertexArray(_vao);

            GL.BindBuffer(
                BufferTarget.ArrayBuffer,
                _vbo
            );

            GL.BufferSubData(
                BufferTarget.ArrayBuffer,
                IntPtr.Zero,
                _vertices.Length * sizeof(float),
                _vertices
            );

            GL.DrawArrays(
                PrimitiveType.TriangleStrip,
                0,
                (Segments + 1) * 2
            );
        }
        finally
        {
            // Restore the previous renderer state.

            GL.BindVertexArray(oldVao);

            GL.BindBuffer(
                BufferTarget.ArrayBuffer,
                oldVbo
            );

            GL.UseProgram(oldProgram);

            GL.DepthMask(oldDepthMask);

            GL.BlendFuncSeparate(
                (BlendingFactorSrc)oldSrcRgb,
                (BlendingFactorDest)oldDstRgb,
                (BlendingFactorSrc)oldSrcAlpha,
                (BlendingFactorDest)oldDstAlpha
            );

            if (oldBlend)
            {
                GL.Enable(EnableCap.Blend);
            }
            else
            {
                GL.Disable(EnableCap.Blend);
            }

            if (oldCull)
            {
                GL.Enable(EnableCap.CullFace);
            }
            else
            {
                GL.Disable(EnableCap.CullFace);
            }
        }
    }

    // =============================================
    // DRAW FROM ANIMATED HAND
    // =============================================

    public void DrawFromHand(
        Camera camera,
        Vector3 handPosition,
        Vector3 crystalPosition,
        float attackTime)
    {
        if (attackTime < 0.0f)
            return;

        float phase =
            attackTime % AttackDuration;

        // The current starts only when
        // the golem's arm is extended.

        if (
            phase < BeamStart ||
            phase >= BeamEnd
        )
        {
            return;
        }

        // Target the floating crystal.

        Vector3 target =
            crystalPosition +

            new Vector3(
                0.0f,
                CrystalTargetHeight,
                0.0f
            );

        // Smooth appearance of the current.

        float fadeIn = Math.Clamp(
            (phase - BeamStart) / 0.10f,
            0.0f,
            1.0f
        );

        // Smooth disappearance of the current.

        float fadeOut = Math.Clamp(
            (BeamEnd - phase) / 0.20f,
            0.0f,
            1.0f
        );

        float intensity =
            fadeIn * fadeOut;

        if (intensity <= 0.001f)
            return;

        if (
            (target - handPosition)
            .LengthSquared < 0.0001f
        )
        {
            return;
        }

        Initialize();

        // The current starts at the animated hand.

        BuildCurrent(
            camera,
            handPosition,
            target,
            phase
        );

        RenderCurrent(
            camera,
            intensity
        );
    }

    // =============================================
    // FALLBACK DRAW METHOD
    // =============================================

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera,
        Vector3 enemyPosition,
        Vector3 crystalPosition,
        float attackTime)
    {
        if (attackTime < 0.0f)
            return;

        Vector3 direction =
            crystalPosition - enemyPosition;

        direction.Y = 0.0f;

        if (direction.LengthSquared < 0.0001f)
            return;

        direction.Normalize();

        Vector3 right = Vector3.Cross(
            Vector3.UnitY,
            direction
        );

        right.Normalize();

        // Fallback hand position when the animated
        // golem renderer is not available.

        Vector3 handPosition =
            enemyPosition +

            new Vector3(
                0.0f,
                0.95f,
                0.0f
            ) +

            right * 0.65f +

            direction * 0.35f;

        DrawFromHand(
            camera,
            handPosition,
            crystalPosition,
            attackTime
        );
    }

    // =============================================
    // RELEASE OPENGL RESOURCES
    // =============================================

    public void Dispose()
    {
        if (_vbo != 0)
        {
            GL.DeleteBuffer(_vbo);
        }

        if (_vao != 0)
        {
            GL.DeleteVertexArray(_vao);
        }

        if (_program != 0)
        {
            GL.DeleteProgram(_program);
        }

        _vbo = 0;

        _vao = 0;

        _program = 0;

        _initialized = false;
    }
}