using System;
using System.Collections.Generic;
using Engine;
using Engine.Geometry;
using Engine.OpenGL;
using Engine.Materials;
using OpenTK.Mathematics;

namespace CrystalDefenseGame.Enemies;

public sealed class EnemySpawner : IDisposable
{
    private readonly Mesh _enemyMesh;
    private readonly Material _enemyMaterial;

    private CrystalGolemRenderer? _golemRenderer;
    private CrystalGolemRenderer? _shadowRunnerRenderer;

    private readonly EnemyAttackEffect _attackEffect;
    private readonly Mesh _deathCrystalMesh;

    private IReadOnlyDictionary<int, Material> _golemMaterials =
        new Dictionary<int, Material>();

    private IReadOnlyDictionary<int, Material> _shadowRunnerMaterials =
        new Dictionary<int, Material>();

    private Material? _shadowRunnerFragmentMaterial;

    private readonly List<Enemy> _enemies = new();

    private readonly Queue<SpawnRequest> _spawnQueue = new();

    private readonly Random _random = new();

    private readonly Dictionary<Enemy, float> _animationTimes =
        new();

    private readonly Dictionary<Enemy, bool> _walkingStates =
        new();

    // Clock of the idle animation: a golem that stands still breathes and sways a little.
    private float _idleClock;

    // =====================================================
    // DEATH FRAGMENTS
    // =====================================================

    private readonly Dictionary<Enemy, Vector3[]> _deathFragments =
        new();

    private readonly List<Enemy> _aliveGolems = new();

    private readonly ShadowRunnerPathfinder.FlowField
        _runnerNavigation = new();

    // DEATH FRAGMENTS

    private const int FragmentCount = 25;
    private const float FragmentScale = 0.10f;
    private const float FragmentGravity = 1.2f;

    // ORIGINAL CRYSTAL GOLEM SETTINGS

    private const int MaxAttackers = 6;

    private const float GolemScale = 0.80f;

    private const float MinimumSpawnDistance = 1.6f;
    private const float SpawnVariation = 0.4f;

    // SHADOW RUNNER SETTINGS

    private const float ShadowRunnerScale = 1.80f;

    // ORIGINAL SPAWN GATES

    private readonly Vector3[] _spawnGates =
    {
        // 3 units inside the four gates of the arena (gates at radius 15.5, see Blender/make_arena.py).
        new Vector3(0.0f, 0.5f, -12.5f),
        new Vector3(12.5f, 0.5f, 0.0f),
        new Vector3(0.0f, 0.5f, 12.5f),
        new Vector3(-12.5f, 0.5f, 0.0f)
    };

    private int _nextGateIndex;
    private float _spawnTimer;

    private Vector3 _crystalPosition = Vector3.Zero;
    private Vector3 _playerPosition = Vector3.Zero;

    private readonly record struct SpawnRequest(
        float Speed,
        int Health,
        float Interval,
        EnemyType Type
    );

    public IReadOnlyList<Enemy> Enemies => _enemies;

    public bool AllEnemiesDefeated =>
        _spawnQueue.Count == 0 &&
        _enemies.TrueForAll(enemy =>
            !enemy.IsAlive &&
            (!enemy.IsDying || enemy.DeathAnimationFinished)
        );

    // CONSTRUCTOR

    public EnemySpawner(
        Mesh enemyMesh,
        Material enemyMaterial)
    {
        _enemyMesh = enemyMesh;
        _enemyMaterial = enemyMaterial;

        _attackEffect = new EnemyAttackEffect(
            enemyMesh,
            enemyMaterial
        );

        _deathCrystalMesh = CreateCrystalMesh();
    }

    // CRYSTAL GOLEM RENDERER

    public void SetGolemRenderer(
        CrystalGolemRenderer renderer,
        IReadOnlyDictionary<int, Material> materials)
    {
        _golemRenderer =
            renderer ?? throw new ArgumentNullException(
                nameof(renderer)
            );

        _golemMaterials =
            materials ?? throw new ArgumentNullException(
                nameof(materials)
            );
    }

    public void SetGolemRenderer(
        CrystalGolemRenderer renderer)
    {
        SetGolemRenderer(
            renderer,
            new Dictionary<int, Material>()
        );
    }

    // SHADOW RUNNER RENDERER

    public void SetShadowRunnerRenderer(
        CrystalGolemRenderer renderer,
        IReadOnlyDictionary<int, Material> materials,
        Material? fragmentMaterial = null)
    {
        _shadowRunnerRenderer =
            renderer ?? throw new ArgumentNullException(
                nameof(renderer)
            );

        _shadowRunnerMaterials =
            materials ?? throw new ArgumentNullException(
                nameof(materials)
            );

        _shadowRunnerFragmentMaterial = fragmentMaterial;
    }

    // WAVE SPAWNING

    public void SpawnWave(
        int enemyCount,
        float speed,
        int health,
        float spawnInterval,
        EnemyType type = EnemyType.CrystalGolem)
    {
        if (enemyCount <= 0)
            return;

        bool wasEmpty = _spawnQueue.Count == 0;

        float interval = MathF.Max(
            0.1f,
            spawnInterval
        );

        for (int i = 0; i < enemyCount; i++)
        {
            _spawnQueue.Enqueue(
                new SpawnRequest(
                    speed,
                    health,
                    interval,
                    type
                )
            );
        }

        if (wasEmpty)
            _spawnTimer = 0.0f;

        Console.WriteLine(
            $"Scheduled {enemyCount} {type} enemies."
        );
    }

    // CHECK SPAWN POSITION

    private bool IsSpawnPositionFree(
        Vector3 position,
        EnemyType spawningType)
    {
        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsAlive)
                continue;

            Vector3 difference =
                enemy.Position - position;

            difference.Y = 0.0f;

            float minimumDistance = MinimumSpawnDistance;

            // Preserve original spawn distance between golems.
            // Use visual obstacle radii for Shadow Runners.

            if (spawningType == EnemyType.ShadowRunner ||
                enemy.Type == EnemyType.ShadowRunner)
            {
                float spawningRadius =
                    spawningType == EnemyType.ShadowRunner
                    ? ShadowRunnerPathfinder.RunnerObstacleRadius
                    : ShadowRunnerPathfinder.GolemObstacleRadius;

                minimumDistance = MathF.Max(
                    MinimumSpawnDistance,
                    spawningRadius +
                    ShadowRunnerPathfinder.GetObstacleRadius(enemy) +
                    ShadowRunnerPathfinder.EnemyMargin
                );
            }

            if (difference.LengthSquared <
                minimumDistance * minimumDistance)
            {
                return false;
            }
        }

        return true;
    }

    // FIND AVAILABLE SPAWN GATE

    private bool TryFindSpawnPosition(
        EnemyType spawningType,
        out Vector3 position,
        out int gateIndex)
    {
        for (int attempt = 0;
             attempt < _spawnGates.Length;
             attempt++)
        {
            int index =
                (_nextGateIndex + attempt)
                % _spawnGates.Length;

            Vector3 candidate = _spawnGates[index];

            float offset =
                ((float)_random.NextDouble() * 2.0f - 1.0f)
                * SpawnVariation;

            if (index == 0 || index == 2)
            {
                candidate.X += offset;
            }
            else
            {
                candidate.Z += offset;
            }

            if (!IsSpawnPositionFree(
                candidate,
                spawningType))
            {
                continue;
            }

            position = candidate;
            gateIndex = index;

            return true;
        }

        position = Vector3.Zero;
        gateIndex = -1;

        return false;
    }

    // SPAWN NEXT ENEMY

    private bool SpawnNextEnemy()
    {
        if (_spawnQueue.Count == 0)
            return false;

        SpawnRequest request = _spawnQueue.Peek();

        if (!TryFindSpawnPosition(
            request.Type,
            out Vector3 position,
            out int gateIndex))
        {
            return false;
        }

        _spawnQueue.Dequeue();

        _nextGateIndex =
            (gateIndex + 1) % _spawnGates.Length;

        Enemy enemy = new Enemy(
            _enemyMesh,
            _enemyMaterial,
            position,
            request.Speed,
            request.Health,
            isBoss: false,
            type: request.Type
        );

        if (enemy.Type == EnemyType.ShadowRunner)
        {
            enemy.NavigationField = _runnerNavigation;
        }

        _enemies.Add(enemy);

        _animationTimes[enemy] = 0.0f;
        _walkingStates[enemy] = false;

        Console.WriteLine(
            $"{enemy.Type} spawned at gate {gateIndex + 1}."
        );

        return true;
    }

    // ORIGINAL CRYSTAL GOLEM ATTACK PERMISSIONS

    private void UpdateAttackPermissions()
    {
        _aliveGolems.Clear();

        foreach (Enemy enemy in _enemies)
        {
            if (enemy.IsAlive &&
                enemy.Type == EnemyType.CrystalGolem)
            {
                _aliveGolems.Add(enemy);
            }
            else
            {
                enemy.SetAttackPermission(false);
            }
        }

        // Original logic:
        // The closest golems receive attack permission.
        // No priority for already attacking enemies.

        _aliveGolems.Sort((a, b) =>
        {
            float distanceA =
                (a.Position - _crystalPosition)
                .LengthSquared;

            float distanceB =
                (b.Position - _crystalPosition)
                .LengthSquared;

            return distanceA.CompareTo(distanceB);
        });

        int count = Math.Min(
            MaxAttackers,
            _aliveGolems.Count
        );

        for (int i = 0; i < _aliveGolems.Count; i++)
        {
            _aliveGolems[i].SetAttackPermission(
                i < count
            );
        }
    }

    // CREATE SMALL CRYSTAL GEOMETRY

    private Mesh CreateCrystalMesh()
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
                Vector3.Cross(b - a, c - a);

            normal.Normalize();

            vertices[i] =
                new Vertex(
                    a,
                    normal,
                    Vector2.Zero
                );

            vertices[i + 1] =
                new Vertex(
                    b,
                    normal,
                    Vector2.Zero
                );

            vertices[i + 2] =
                new Vertex(
                    c,
                    normal,
                    Vector2.Zero
                );

            indices[i] = (uint)i;
            indices[i + 1] = (uint)(i + 1);
            indices[i + 2] = (uint)(i + 2);
        }

        return new Mesh(
            new MeshData(vertices, indices)
        );
    }

    // CREATE DEATH FRAGMENTS

    private Vector3[] CreateDeathFragments()
    {
        Vector3[] fragments =
            new Vector3[FragmentCount];

        for (int i = 0; i < fragments.Length; i++)
        {
            float angle =
                (float)_random.NextDouble() *
                MathF.PI * 2.0f;

            float speed =
                0.5f +
                (float)_random.NextDouble() * 1.2f;

            fragments[i] = new Vector3(
                MathF.Cos(angle) * speed,

                0.8f +
                (float)_random.NextDouble() * 1.5f,

                MathF.Sin(angle) * speed
            );
        }

        return fragments;
    }

    // UPDATE

    public void Update(
        float deltaTime,
        Vector3 crystalPosition,
        float crystalRadius,
        Vector3 playerPosition,
        float playerRadius)
    {
        if (deltaTime <= 0.0f)
            return;

        _idleClock += deltaTime;

        _crystalPosition = crystalPosition;
        _playerPosition = playerPosition;

        // SPAWN QUEUED ENEMIES

        if (_spawnQueue.Count > 0)
        {
            SpawnRequest next = _spawnQueue.Peek();

            _spawnTimer += deltaTime;

            if (_spawnTimer >= next.Interval)
            {
                if (SpawnNextEnemy())
                {
                    _spawnTimer = 0.0f;
                }
                else
                {
                    _spawnTimer = next.Interval;
                }
            }
        }

        // UPDATE CRYSTAL GOLEM ATTACK PERMISSIONS

        UpdateAttackPermissions();

        // UPDATE DEATH ANIMATIONS

        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsDying)
                continue;

            if (!_deathFragments.ContainsKey(enemy))
            {
                _deathFragments[enemy] =
                    CreateDeathFragments();
            }

            enemy.UpdateDeathAnimation(deltaTime);
        }

        // UPDATE CRYSTAL GOLEMS FIRST

        bool hasLivingRunner = false;

        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsAlive)
                continue;

            if (enemy.Type == EnemyType.ShadowRunner)
            {
                hasLivingRunner = true;

                continue;
            }

            enemy.Update(
                deltaTime,
                crystalPosition,
                crystalRadius,
                _enemies
            );

            UpdateWalkingAnimation(
                enemy,
                deltaTime
            );
        }

        // UPDATE SHADOW RUNNER NAVIGATION

        if (hasLivingRunner)
        {
            _runnerNavigation.Update(
                deltaTime,
                playerPosition,
                playerRadius,
                crystalPosition,
                crystalRadius,
                _enemies
            );

            foreach (Enemy enemy in _enemies)
            {
                if (!enemy.IsAlive ||
                    enemy.Type != EnemyType.ShadowRunner)
                {
                    continue;
                }

                enemy.UpdateShadowRunner(
                    deltaTime,
                    playerPosition,
                    playerRadius,
                    crystalPosition,
                    crystalRadius,
                    _enemies
                );

                UpdateWalkingAnimation(
                    enemy,
                    deltaTime
                );
            }
        }
    }

    // WALKING ANIMATION

    private void UpdateWalkingAnimation(
        Enemy enemy,
        float deltaTime)
    {
        bool walking =
            enemy.MovementDirection.LengthSquared >
            0.00000001f;

        _walkingStates[enemy] = walking;

        if (walking)
        {
            _animationTimes[enemy] += deltaTime;
        }
    }

    // REMOVE DEAD ENEMIES

    public void RemoveDeadEnemies()
    {
        for (int i = _enemies.Count - 1;
             i >= 0;
             i--)
        {
            Enemy enemy = _enemies[i];

            if (enemy.IsAlive)
                continue;

            if (enemy.IsDying &&
                !enemy.DeathAnimationFinished)
            {
                continue;
            }

            _animationTimes.Remove(enemy);

            _walkingStates.Remove(enemy);

            _deathFragments.Remove(enemy);

            _enemies.RemoveAt(i);
        }
    }

    // DRAW DEATH FRAGMENTS

    private void DrawDeathFragments(
        OpenGlRenderer renderer,
        Camera camera,
        Enemy enemy)
    {
        if (!_deathFragments.TryGetValue(
            enemy,
            out Vector3[]? fragments))
        {
            return;
        }

        float t = enemy.DeathTimer;

        float progress = Math.Clamp(
            t / Enemy.DeathDuration,
            0.0f,
            1.0f
        );

        float fade = 1.0f;

        if (progress > 0.35f)
        {
            fade = 1.0f -
                (progress - 0.35f) / 0.65f;
        }

        fade = Math.Clamp(
            fade,
            0.0f,
            1.0f
        );

        float scale = FragmentScale * fade;

        if (scale <= 0.001f)
            return;

        Material fragmentMaterial = _enemyMaterial;

        if (enemy.Type == EnemyType.ShadowRunner)
        {
            if (_shadowRunnerFragmentMaterial != null)
            {
                fragmentMaterial =
                    _shadowRunnerFragmentMaterial;
            }
        }
        else
        {
            if (_golemMaterials.TryGetValue(
                5,
                out Material? crystalMaterial))
            {
                fragmentMaterial = crystalMaterial;
            }
        }

        for (int i = 0; i < fragments.Length; i++)
        {
            Vector3 velocity = fragments[i];

            Vector3 offset =
                velocity * t +
                new Vector3(
                    0.0f,
                    -FragmentGravity * t * t,
                    0.0f
                );

            Vector3 position =
                enemy.Position + offset;

            position.Y = MathF.Max(
                0.15f,
                position.Y
            );

            float pulse =
                1.0f +
                0.15f * MathF.Sin(t * 12.0f + i);

            float fragmentSize = scale * pulse;

            Matrix4 modelMatrix =
                Matrix4.CreateScale(
                    fragmentSize,
                    fragmentSize * 1.8f,
                    fragmentSize
                ) *
                Matrix4.CreateRotationX(t * 3.0f + i) *
                Matrix4.CreateRotationY(t * 4.0f + i) *
                Matrix4.CreateTranslation(position);

            renderer.Draw(
                _deathCrystalMesh,
                fragmentMaterial,
                modelMatrix,
                camera
            );
        }
    }

    // DRAW ENEMIES

    public void Draw(
        OpenGlRenderer renderer,
        Camera camera)
    {
        foreach (Enemy enemy in _enemies)
        {
            if (enemy.IsDying)
            {
                if (!enemy.DeathAnimationFinished)
                {
                    DrawDeathFragments(
                        renderer,
                        camera,
                        enemy
                    );
                }

                continue;
            }

            if (!enemy.IsAlive)
                continue;

            bool isRunner =
                enemy.Type == EnemyType.ShadowRunner;

            CrystalGolemRenderer? selectedRenderer =
                isRunner
                ? _shadowRunnerRenderer
                : _golemRenderer;

            IReadOnlyDictionary<int, Material>
                selectedMaterials =
                    isRunner
                    ? _shadowRunnerMaterials
                    : _golemMaterials;

            if (selectedRenderer == null)
            {
                enemy.Draw(renderer, camera);

                continue;
            }

            float selectedScale =
                isRunner
                ? ShadowRunnerScale
                : GolemScale;

            Vector3 direction;

            if (isRunner)
            {
                if (enemy.MovementDirection.LengthSquared >
                    0.0001f)
                {
                    direction = enemy.MovementDirection;
                }
                else
                {
                    direction =
                        _playerPosition - enemy.Position;
                }
            }
            else
            {
                // Original golem orientation:
                // Always face the crystal.

                direction =
                    _crystalPosition - enemy.Position;
            }

            direction.Y = 0.0f;

            if (direction.LengthSquared < 0.0001f)
            {
                direction = Vector3.UnitZ;
            }

            direction.Normalize();

            float angle = MathF.Atan2(
                direction.X,
                direction.Z
            );

            float animationTime =
                _animationTimes.TryGetValue(
                    enemy,
                    out float time
                )
                ? time
                : 0.0f;

            bool walking =
                _walkingStates.TryGetValue(
                    enemy,
                    out bool isWalking
                ) && isWalking;

            // Idle: the walk animation only runs while an enemy walks, so a waiting one would be frozen.
            // It breathes (the body stretches a little) and sways from side to side instead.
            // The phase depends on the position, so that the enemies do not all move together.
            float phase = _idleClock * 2.2f + enemy.Position.X * 0.7f + enemy.Position.Z * 1.3f;
            float breathing = walking ? 0.0f : MathF.Sin(phase) * 0.025f;
            float sway = walking ? 0.0f : MathF.Sin(phase * 0.5f) * 0.03f;

            Matrix4 modelMatrix =
                Matrix4.CreateScale(selectedScale * new Vector3(
                    1.0f - breathing * 0.5f,
                    1.0f + breathing,
                    1.0f - breathing * 0.5f)) *
                Matrix4.CreateRotationZ(sway) *
                Matrix4.CreateRotationY(angle) *
                Matrix4.CreateTranslation(enemy.Position);

            float attackTime =
                !isRunner && enemy.CanAttackCrystal
                ? enemy.AttackAnimationTime
                : -1.0f;

            selectedRenderer.Draw(
                renderer,
                camera,
                selectedMaterials,
                _enemyMaterial,
                modelMatrix,
                animationTime,
                walking,
                attackTime
            );

            // MAGIC ATTACK EFFECT
            // Crystal Golems only.

            if (!isRunner &&
                enemy.CanAttackCrystal &&
                attackTime >= 0.0f)
            {
                Vector3 handPosition =
                    selectedRenderer.GetRightHandPosition(
                        modelMatrix,
                        attackTime
                    );

                _attackEffect.DrawFromHand(
                    camera,
                    handPosition,
                    _crystalPosition,
                    attackTime
                );
            }
        }
    }

    // DISPOSE

    public void Dispose()
    {
        _attackEffect.Dispose();

        _deathCrystalMesh.Dispose();
    }
}