using System;
using System.Collections.Generic;
using System.IO;

using Engine.OpenGL;
using OpenTK.Mathematics;

using SharpGLTF.Schema2;
using SharpGLTF.Animations;

using GameMesh = Engine.OpenGL.Mesh;
using GameMaterial = Engine.Materials.Material;
using GameCamera = Engine.Camera;

using NumericsMatrix = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using NumericsQuaternion = System.Numerics.Quaternion;

namespace CrystalDefenseGame.Enemies;

public sealed class CrystalGolemRenderer : IDisposable
{
    private sealed record RenderPart(
        GameMesh Mesh,
        int NodeIndex,
        int MaterialIndex
    );

    private sealed class AnimatedNode
    {
        public string Name = "";

        public NumericsMatrix BaseMatrix;

        public int ParentIndex = -1;

        public ICurveSampler<NumericsVector3>? Translation;

        public ICurveSampler<NumericsQuaternion>? Rotation;

        public ICurveSampler<NumericsVector3>? Scale;

        // Cached base transformations.

        public NumericsVector3 BaseTranslation;

        public NumericsQuaternion BaseRotation;

        public NumericsVector3 BaseScale;

        public bool CanDecompose;

        public bool HasWalkingAnimation =>
            Translation != null ||
            Rotation != null ||
            Scale != null;
    }

    private readonly List<RenderPart> _parts = new();

    private readonly AnimatedNode[] _nodes;

    private readonly float _animationDuration;

    private readonly bool _supportsMagicAttack;

    // =============================================
    // REUSABLE MATRIX CACHE
    // =============================================

    private readonly NumericsMatrix[] _matrixCache;

    private readonly bool[] _calculatedNodes;

    // =============================================
    // ATTACK NODES
    // =============================================

    private int _rightArmIndex = -1;

    private int _rightHandIndex = -1;

    private int _rightForearmIndex = -1;

    private readonly List<int> _rightFingerIndices = new();

    // =============================================
    // ATTACK SETTINGS
    // =============================================

    private const float ShoulderRotation = -0.65f;

    private const float ElbowRotation = -0.30f;

    private const float PreparationStart = 1.15f;

    private const float AttackStart = 2.0f;

    private const float ReturnStart = 2.65f;

    private static readonly NumericsVector3 HandLocalOffset =
        new NumericsVector3(
            0.0f,
            -1.05f,
            0.10f
        );

    // =============================================
    // CONSTRUCTOR
    // =============================================

    public CrystalGolemRenderer(
        IReadOnlyList<CrystalGolemMeshLoader.GolemPart> parts,
        string modelFileName = "CrystalGolem.glb")
    {
        _supportsMagicAttack =
            string.Equals(
                modelFileName,
                "CrystalGolem.glb",
                StringComparison.OrdinalIgnoreCase
            );

        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Models",
            modelFileName
        );

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Enemy model not found: {modelFileName}",
                path
            );
        }

        ModelRoot model = ModelRoot.Load(path);

        _nodes = new AnimatedNode[
            model.LogicalNodes.Count
        ];

        // Allocate matrix arrays only once.

        _matrixCache =
            new NumericsMatrix[_nodes.Length];

        _calculatedNodes =
            new bool[_nodes.Length];

        // =========================================
        // LOAD MODEL NODES
        // =========================================

        for (int i = 0; i < _nodes.Length; i++)
        {
            var node = model.LogicalNodes[i];

            AnimatedNode animatedNode =
                new AnimatedNode
                {
                    Name = node.Name ?? "",

                    BaseMatrix = node.LocalMatrix
                };

            // Decompose the base matrix only once.
            // Avoid repeating this calculation
            // for every enemy on every frame.

            animatedNode.CanDecompose =
                NumericsMatrix.Decompose(
                    animatedNode.BaseMatrix,
                    out animatedNode.BaseScale,
                    out animatedNode.BaseRotation,
                    out animatedNode.BaseTranslation
                );

            _nodes[i] = animatedNode;

            if (_supportsMagicAttack &&
                _nodes[i].Name == "CG_FINAL_ARM_R")
            {
                _rightArmIndex = i;
            }
        }

        // =========================================
        // BUILD NODE HIERARCHY
        // =========================================

        foreach (var node in model.LogicalNodes)
        {
            foreach (var child in node.VisualChildren)
            {
                _nodes[child.LogicalIndex].ParentIndex =
                    node.LogicalIndex;
            }
        }

        if (_supportsMagicAttack)
        {
            FindRightHandNodes();
        }

        // =========================================
        // LOAD WALKING ANIMATIONS
        // =========================================

        float duration = 0.0f;

        foreach (var animation in model.LogicalAnimations)
        {
            duration = MathF.Max(
                duration,
                animation.Duration
            );

            foreach (var channel in animation.Channels)
            {
                if (channel.TargetNode == null)
                    continue;

                AnimatedNode target =
                    _nodes[channel.TargetNode.LogicalIndex];

                switch (channel.TargetNodePath)
                {
                    case PropertyPath.translation:

                        target.Translation =
                            channel.GetTranslationSampler()?
                                .CreateCurveSampler(true);

                        break;

                    case PropertyPath.rotation:

                        target.Rotation =
                            channel.GetRotationSampler()?
                                .CreateCurveSampler(true);

                        break;

                    case PropertyPath.scale:

                        target.Scale =
                            channel.GetScaleSampler()?
                                .CreateCurveSampler(true);

                        break;
                }
            }
        }

        _animationDuration = duration;

        // =========================================
        // CREATE RENDER PARTS
        // =========================================

        foreach (var part in parts)
        {
            _parts.Add(
                new RenderPart(
                    new GameMesh(part.Geometry),
                    part.NodeIndex,
                    part.MaterialIndex
                )
            );
        }

        Console.WriteLine(
            $"{modelFileName}: {_parts.Count} mesh parts."
        );

        Console.WriteLine(
            $"Animation duration: {_animationDuration} seconds."
        );

        if (_supportsMagicAttack)
        {
            Console.WriteLine(
                $"Right arm index: {_rightArmIndex}"
            );

            Console.WriteLine(
                $"Right forearm index: {_rightForearmIndex}"
            );

            Console.WriteLine(
                $"Right hand index: {_rightHandIndex}"
            );

            Console.WriteLine(
                $"Right finger nodes: {_rightFingerIndices.Count}"
            );
        }
    }

    // =============================================
    // CHECK NODE HIERARCHY
    // =============================================

    private bool IsDescendantOf(
        int nodeIndex,
        int parentIndex)
    {
        if (parentIndex < 0)
            return false;

        int current = nodeIndex;

        while (current >= 0)
        {
            if (current == parentIndex)
                return true;

            current = _nodes[current].ParentIndex;
        }

        return false;
    }

    // =============================================
    // FIND HAND AND FINGER NODES
    // =============================================

    private void FindRightHandNodes()
    {
        if (_rightArmIndex < 0)
            return;

        for (int i = 0; i < _nodes.Length; i++)
        {
            if (!IsDescendantOf(i, _rightArmIndex))
                continue;

            string name =
                _nodes[i].Name.ToLowerInvariant();

            // Find forearm pivot.

            if (
                name.Contains("forearm") &&
                (
                    name.Contains("pivot") ||
                    name.Contains("joint") ||
                    name.Contains("group")
                )
            )
            {
                if (_rightForearmIndex < 0)
                {
                    _rightForearmIndex = i;
                }
            }

            // Find hand or palm.

            if (
                name.Contains("hand") ||
                name.Contains("palm")
            )
            {
                if (
                    _rightHandIndex < 0 &&
                    !name.Contains("armor") &&
                    !name.Contains("crystal") &&
                    !name.Contains("finger")
                )
                {
                    _rightHandIndex = i;
                }
            }

            // Find fingers and claws.

            if (
                name.Contains("finger") ||
                name.Contains("claw") ||
                name.Contains("thumb")
            )
            {
                _rightFingerIndices.Add(i);

                Console.WriteLine(
                    $"Finger candidate: {_nodes[i].Name}"
                );
            }
        }
    }

    // =============================================
    // SMOOTH ANIMATION
    // =============================================

    private static float Smooth(float value)
    {
        value = Math.Clamp(
            value,
            0.0f,
            1.0f
        );

        return value * value *
            (3.0f - 2.0f * value);
    }

    // =============================================
    // NATURAL ATTACK MOVEMENT
    // =============================================

    private static float GetAttackProgress(
        float attackTime)
    {
        if (attackTime < 0.0f)
            return 0.0f;

        float phase =
            attackTime %
            EnemyAttackEffect.AttackDuration;

        if (phase < PreparationStart)
        {
            return 0.0f;
        }

        if (phase < AttackStart)
        {
            return Smooth(
                (phase - PreparationStart) /
                (AttackStart - PreparationStart)
            );
        }

        if (phase < ReturnStart)
        {
            return 1.0f;
        }

        float progress = Smooth(
            (phase - ReturnStart) /
            (
                EnemyAttackEffect.AttackDuration -
                ReturnStart
            )
        );

        return 1.0f - progress;
    }

    // =============================================
    // MATRIX CONVERSION
    // =============================================

    private static Matrix4 ConvertMatrix(
        NumericsMatrix m)
    {
        return new Matrix4(
            m.M11, m.M12, m.M13, m.M14,
            m.M21, m.M22, m.M23, m.M24,
            m.M31, m.M32, m.M33, m.M34,
            m.M41, m.M42, m.M43, m.M44
        );
    }

    // =============================================
    // OPTIMIZED LOCAL TRANSFORMATION
    // =============================================

    private NumericsMatrix GetLocalMatrix(
        int nodeIndex,
        float time,
        bool walking,
        float attackProgress)
    {
        AnimatedNode node = _nodes[nodeIndex];

        float rotationAngle = 0.0f;

        // Only purple Crystal Golems
        // have magical attack animations.

        if (_supportsMagicAttack)
        {
            if (nodeIndex == _rightArmIndex)
            {
                rotationAngle =
                    ShoulderRotation *
                    attackProgress;
            }

            if (nodeIndex == _rightForearmIndex)
            {
                rotationAngle =
                    ElbowRotation *
                    attackProgress;
            }
        }

        bool animatedAttack =
            MathF.Abs(rotationAngle) > 0.0001f;

        bool animatedWalking =
            walking && node.HasWalkingAnimation;

        // Static nodes do not require
        // animation calculations.

        if (!animatedWalking && !animatedAttack)
        {
            return node.BaseMatrix;
        }

        if (!node.CanDecompose)
        {
            return node.BaseMatrix;
        }

        // Reuse cached base transformations.

        NumericsVector3 scale =
            node.BaseScale;

        NumericsQuaternion rotation =
            node.BaseRotation;

        NumericsVector3 translation =
            node.BaseTranslation;

        // =========================================
        // WALKING ANIMATION
        // =========================================

        if (animatedWalking)
        {
            if (node.Translation != null)
            {
                translation =
                    node.Translation.GetPoint(time);
            }

            if (node.Rotation != null)
            {
                rotation =
                    node.Rotation.GetPoint(time);
            }

            if (node.Scale != null)
            {
                scale =
                    node.Scale.GetPoint(time);
            }
        }

        // =========================================
        // MAGICAL ATTACK ROTATION
        // =========================================

        if (animatedAttack)
        {
            NumericsQuaternion attackRotation =
                NumericsQuaternion.CreateFromAxisAngle(
                    NumericsVector3.UnitX,
                    rotationAngle
                );

            rotation =
                NumericsQuaternion.Normalize(
                    attackRotation * rotation
                );
        }

        return
            NumericsMatrix.CreateScale(scale) *

            NumericsMatrix.CreateFromQuaternion(
                rotation
            ) *

            NumericsMatrix.CreateTranslation(
                translation
            );
    }

    // =============================================
    // RESET MATRIX CACHE
    // =============================================

    private void ResetMatrixCache()
    {
        // Reset only the calculated flags.
        // Reuse the matrix array.

        Array.Clear(
            _calculatedNodes,
            0,
            _calculatedNodes.Length
        );
    }

    // =============================================
    // OPTIMIZED WORLD TRANSFORMATION
    // =============================================

    private NumericsMatrix GetWorldMatrix(
        int nodeIndex,
        float time,
        bool walking,
        float attackProgress)
    {
        // Return the cached matrix when this
        // node has already been calculated.

        if (_calculatedNodes[nodeIndex])
        {
            return _matrixCache[nodeIndex];
        }

        AnimatedNode node = _nodes[nodeIndex];

        NumericsMatrix local =
            GetLocalMatrix(
                nodeIndex,
                time,
                walking,
                attackProgress
            );

        // Apply parent transformations.

        if (node.ParentIndex >= 0)
        {
            local *= GetWorldMatrix(
                node.ParentIndex,
                time,
                walking,
                attackProgress
            );
        }

        _matrixCache[nodeIndex] = local;

        _calculatedNodes[nodeIndex] = true;

        return local;
    }

    // =============================================
    // GET ANIMATED FINGER POSITION
    // =============================================

    public Vector3 GetRightHandPosition(
        Matrix4 modelMatrix,
        float attackTime)
    {
        float attackProgress =
            _supportsMagicAttack
                ? GetAttackProgress(attackTime)
                : 0.0f;

        // Reuse existing arrays instead of
        // allocating new arrays.

        ResetMatrixCache();

        NumericsVector3 position;

        // =========================================
        // USE FINGER POSITIONS
        // =========================================

        if (_rightFingerIndices.Count > 0)
        {
            position = NumericsVector3.Zero;

            foreach (int fingerIndex in _rightFingerIndices)
            {
                NumericsMatrix fingerMatrix =
                    GetWorldMatrix(
                        fingerIndex,
                        0.0f,
                        false,
                        attackProgress
                    );

                NumericsVector3 fingerPosition =
                    NumericsVector3.Transform(
                        NumericsVector3.Zero,
                        fingerMatrix
                    );

                position += fingerPosition;
            }

            position /= _rightFingerIndices.Count;
        }

        // =========================================
        // USE HAND POSITION
        // =========================================

        else if (_rightHandIndex >= 0)
        {
            NumericsMatrix handMatrix =
                GetWorldMatrix(
                    _rightHandIndex,
                    0.0f,
                    false,
                    attackProgress
                );

            position =
                NumericsVector3.Transform(
                    NumericsVector3.Zero,
                    handMatrix
                );
        }

        // =========================================
        // USE ARM POSITION
        // =========================================

        else if (_rightArmIndex >= 0)
        {
            NumericsMatrix armMatrix =
                GetWorldMatrix(
                    _rightArmIndex,
                    0.0f,
                    false,
                    attackProgress
                );

            position =
                NumericsVector3.Transform(
                    HandLocalOffset,
                    armMatrix
                );
        }

        // =========================================
        // FALLBACK POSITION
        // =========================================

        else
        {
            position = new NumericsVector3(
                0.65f,
                0.95f,
                0.65f
            );
        }

        Vector3 handPosition = new Vector3(
            position.X,
            position.Y,
            position.Z
        );

        return Vector3.TransformPosition(
            handPosition,
            modelMatrix
        );
    }

    // =============================================
    // DRAW ENEMY
    // =============================================

    public void Draw(
        OpenGlRenderer renderer,
        GameCamera camera,
        IReadOnlyDictionary<int, GameMaterial> materials,
        GameMaterial fallbackMaterial,
        Matrix4 modelMatrix,
        float animationTime,
        bool walking,
        float attackTime = -1.0f)
    {
        // Shadow Runners do not use
        // the purple magical attack.

        if (!_supportsMagicAttack)
        {
            attackTime = -1.0f;
        }

        // Stop walking animation
        // during magical attacks.

        if (attackTime >= 0.0f)
        {
            walking = false;
        }

        float attackProgress =
            GetAttackProgress(attackTime);

        float time =
            _animationDuration > 0.0f
                ? animationTime % _animationDuration
                : 0.0f;

        // Reset the cache for the current enemy.
        // No new matrix arrays are allocated.

        ResetMatrixCache();

        foreach (RenderPart part in _parts)
        {
            GameMaterial material =
                materials.TryGetValue(
                    part.MaterialIndex,
                    out GameMaterial? found
                )
                && found != null
                    ? found
                    : fallbackMaterial;

            NumericsMatrix worldMatrix =
                GetWorldMatrix(
                    part.NodeIndex,
                    time,
                    walking,
                    attackProgress
                );

            Matrix4 finalMatrix =
                ConvertMatrix(worldMatrix) *
                modelMatrix;

            renderer.Draw(
                part.Mesh,
                material,
                finalMatrix,
                camera
            );
        }
    }

    // =============================================
    // RELEASE RESOURCES
    // =============================================

    public void Dispose()
    {
        foreach (RenderPart part in _parts)
        {
            part.Mesh.Dispose();
        }

        _parts.Clear();
    }
}