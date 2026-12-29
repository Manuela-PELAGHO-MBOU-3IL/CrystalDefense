using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace CrystalDefenseGame.Enemies;

public static class ShadowRunnerPathfinder
{
    public const float GolemObstacleRadius = 0.80f;
    public const float RunnerObstacleRadius = 0.80f;
    public const float EnemyMargin = 0.05f;
    public const float PlayerAttackReach = 0.20f;

    // Same playable radius as the arena of the game (Core/ArenaLayout.cs).
    private const float ArenaRadius = CrystalDefense.Core.ArenaLayout.PlayRadius;
    private const float WallSafetyMargin = 0.005f;

    // Keep the complete Shadow Runner inside the arena.
    public static Vector3 ClampRunnerTarget(
        Vector3 target,
        Enemy runner)
    {
        float limit =
            ArenaRadius -
            GetObstacleRadius(runner) -
            WallSafetyMargin;

        Vector3 radial = Horizontal(target);
        float distance = radial.Length;

        if (distance > limit && distance > 0.0001f)
        {
            radial *= limit / distance;

            target.X = radial.X;
            target.Z = radial.Z;
        }

        return target;
    }

    // Remove outward movement at the circular wall.
    // Preserve tangential movement along the wall.
    public static Vector3 SlideAlongWall(
        Vector3 position,
        Vector3 movement,
        Enemy runner)
    {
        float limit =
            ArenaRadius -
            GetObstacleRadius(runner) -
            WallSafetyMargin;

        Vector3 radial = Horizontal(position);
        float distance = radial.Length;

        if (distance <= 0.0001f)
            return position + movement;

        Vector3 normal = radial / distance;

        Vector3 candidate = position + movement;

        if (Horizontal(candidate).Length > limit &&
            distance >= limit - 0.01f)
        {
            float outward =
                Vector3.Dot(movement, normal);

            if (outward > 0.0f)
                movement -= normal * outward;
        }

        return ClampRunnerTarget(
            position + movement,
            runner
        );
    }

    public static Vector3 Horizontal(Vector3 value)
    {
        value.Y = 0;
        return value;
    }

    public static float Distance(Vector3 a, Vector3 b)
    {
        return Horizontal(a - b).Length;
    }

    public static Vector3 Normalize(Vector3 value)
    {
        value.Y = 0;

        return value.LengthSquared > 0.00000001f
            ? value / value.Length
            : Vector3.Zero;
    }

    public static float GetObstacleRadius(Enemy enemy)
    {
        return MathF.Max(
            enemy.Radius,
            enemy.Type == EnemyType.ShadowRunner
                ? RunnerObstacleRadius
                : GolemObstacleRadius
        );
    }

    public static float GetMinimumEnemyDistance(
        Enemy first,
        Enemy second)
    {
        return GetObstacleRadius(first)
            + GetObstacleRadius(second)
            + EnemyMargin;
    }

    public static float GetPlayerAttackDistance(
        Enemy runner,
        float playerRadius)
    {
        return GetObstacleRadius(runner)
            + playerRadius
            + PlayerAttackReach;
    }

    public static Vector3 RotateDirection(
        Vector3 direction,
        float degrees)
    {
        float angle =
            MathHelper.DegreesToRadians(degrees);

        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);

        return new Vector3(
            direction.X * c - direction.Z * s,
            0,
            direction.X * s + direction.Z * c
        );
    }

    public static bool CrossesObstacle(
        Vector3 start,
        Vector3 end,
        Vector3 center,
        float radius)
    {
        Vector3 offset = Horizontal(start - center);
        Vector3 movement = Horizontal(end - start);

        float length = movement.LengthSquared;
        float radiusSquared = radius * radius;

        if (length < 0.00000001f)
            return offset.LengthSquared < radiusSquared;

        // Allow an enemy to escape an existing overlap.

        if (offset.LengthSquared < radiusSquared)
        {
            return Vector3.Dot(offset, movement) < 0;
        }

        float t = Math.Clamp(
            -Vector3.Dot(offset, movement) / length,
            0f,
            1f
        );

        return (offset + movement * t).LengthSquared
            < radiusSquared - 0.000001f;
    }

    public static bool IsStaticSegmentFree(
        Vector3 start,
        Vector3 end,
        Enemy runner,
        Vector3 crystalPosition,
        float crystalRadius)
    {
        float limit =
            ArenaRadius - GetObstacleRadius(runner);

        float startDistance =
            Distance(start, Vector3.Zero);

        float endDistance =
            Distance(end, Vector3.Zero);

        if (endDistance > limit &&
            endDistance > startDistance + 0.00001f)
        {
            return false;
        }

        return !CrossesObstacle(
            start,
            end,
            crystalPosition,
            crystalRadius + GetObstacleRadius(runner)
        );
    }

    public static bool IsSegmentFree(
        Vector3 start,
        Vector3 end,
        Enemy runner,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? enemies)
    {
        if (!IsStaticSegmentFree(
            start,
            end,
            runner,
            crystalPosition,
            crystalRadius))
        {
            return false;
        }

        if (enemies == null)
            return true;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy other = enemies[i];

            if (!other.IsAlive ||
                ReferenceEquals(other, runner))
            {
                continue;
            }

            if (CrossesObstacle(
                start,
                end,
                other.Position,
                GetMinimumEnemyDistance(runner, other)))
            {
                return false;
            }
        }

        return true;
    }

    public static Vector3 GetContactPosition(
        Vector3 position,
        Vector3 target,
        float stopDistance)
    {
        Vector3 direction =
            Horizontal(target - position);

        float distance = direction.Length;

        if (distance <= stopDistance)
            return position;

        return position +
            direction / distance *
            (distance - stopDistance);
    }

    public static bool HasClearAttack(
        Enemy runner,
        Vector3 playerPosition,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? enemies)
    {
        if (CrossesObstacle(
            runner.Position,
            playerPosition,
            crystalPosition,
            crystalRadius))
        {
            return false;
        }

        if (enemies == null)
            return true;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy other = enemies[i];

            if (!other.IsAlive ||
                ReferenceEquals(other, runner))
            {
                continue;
            }

            if (CrossesObstacle(
                runner.Position,
                playerPosition,
                other.Position,
                GetObstacleRadius(other)))
            {
                return false;
            }
        }

        return true;
    }

    // =============================================
    // SHARED FLOW FIELD
    // =============================================

    public sealed class FlowField
    {
        private const float CellSize = 0.25f;
        // The grid covers the whole arena, from -radius to +radius.
        private const int Size = (int)(2.0f * ArenaRadius / CellSize) + 1;
        private const float Origin = -ArenaRadius;

        private const float RefreshInterval = 0.30f;

        private readonly bool[] _blocked =
            new bool[Size * Size];

        private readonly float[] _cost =
            new float[Size * Size];

        private readonly PriorityQueue<int, float>
            _queue = new();

        private float _timer;

        private bool _ready;

        private static readonly (int X, int Z)[]
            Directions =
        {
            (1, 0),
            (-1, 0),
            (0, 1),
            (0, -1),

            (1, 1),
            (-1, 1),
            (1, -1),
            (-1, -1)
        };

        private static bool Inside(int x, int z)
        {
            return x >= 0 &&
                   x < Size &&
                   z >= 0 &&
                   z < Size;
        }

        private static int Index(int x, int z)
        {
            return z * Size + x;
        }

        private static Vector3 CellPosition(
            int x,
            int z,
            float y = 0)
        {
            return new Vector3(
                Origin + x * CellSize,
                y,
                Origin + z * CellSize
            );
        }

        private static int Cell(float coordinate)
        {
            return Math.Clamp(
                (int)MathF.Round(
                    (coordinate - Origin) / CellSize
                ),
                0,
                Size - 1
            );
        }

        public void Update(
            float deltaTime,
            Vector3 playerPosition,
            float playerRadius,
            Vector3 crystalPosition,
            float crystalRadius,
            IReadOnlyList<Enemy> enemies)
        {
            _timer -= deltaTime;

            if (_ready && _timer > 0)
                return;

            _timer = RefreshInterval;
            _ready = true;

            Array.Clear(_blocked);

            Array.Fill(
                _cost,
                float.PositiveInfinity
            );

            _queue.Clear();

            float arenaLimit =
                ArenaRadius - RunnerObstacleRadius;

            float crystalLimit =
                crystalRadius + RunnerObstacleRadius;

            float arenaLimitSquared =
                arenaLimit * arenaLimit;

            float crystalLimitSquared =
                crystalLimit * crystalLimit;

            // Mark arena and crystal obstacles.

            for (int z = 0; z < Size; z++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector3 p = CellPosition(x, z);

                    _blocked[Index(x, z)] =
                        p.LengthSquared >
                        arenaLimitSquared ||

                        Horizontal(
                            p - crystalPosition
                        ).LengthSquared <
                        crystalLimitSquared;
                }
            }

            // Mark purple golems as obstacles.

            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];

                if (!enemy.IsAlive ||
                    enemy.Type != EnemyType.CrystalGolem)
                {
                    continue;
                }

                float radius =
                    GetObstacleRadius(enemy) +
                    RunnerObstacleRadius +
                    EnemyMargin;

                float radiusSquared = radius * radius;

                int minX =
                    Cell(enemy.Position.X - radius);

                int maxX =
                    Cell(enemy.Position.X + radius);

                int minZ =
                    Cell(enemy.Position.Z - radius);

                int maxZ =
                    Cell(enemy.Position.Z + radius);

                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        Vector3 difference =
                            Horizontal(
                                CellPosition(x, z) -
                                enemy.Position
                            );

                        if (difference.LengthSquared <
                            radiusSquared)
                        {
                            _blocked[Index(x, z)] = true;
                        }
                    }
                }
            }

            float attackRange =
                RunnerObstacleRadius +
                playerRadius +
                PlayerAttackReach;

            float minimumRange =
                RunnerObstacleRadius +
                playerRadius - 0.10f;

            // Find valid attack positions
            // around the player.

            for (int z = 0; z < Size; z++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int index = Index(x, z);

                    if (_blocked[index])
                        continue;

                    Vector3 p = CellPosition(x, z);

                    float distance =
                        Distance(p, playerPosition);

                    if (distance > attackRange - 0.03f ||
                        distance < minimumRange)
                    {
                        continue;
                    }

                    if (CrossesObstacle(
                        p,
                        playerPosition,
                        crystalPosition,
                        crystalRadius))
                    {
                        continue;
                    }

                    bool clear = true;

                    for (int i = 0; i < enemies.Count; i++)
                    {
                        Enemy enemy = enemies[i];

                        if (!enemy.IsAlive ||
                            enemy.Type != EnemyType.CrystalGolem)
                        {
                            continue;
                        }

                        if (CrossesObstacle(
                            p,
                            playerPosition,
                            enemy.Position,
                            GetObstacleRadius(enemy)))
                        {
                            clear = false;
                            break;
                        }
                    }

                    if (!clear)
                        continue;

                    _cost[index] = 0;

                    _queue.Enqueue(index, 0);
                }
            }

            // If all attack positions are blocked,
            // navigate towards the nearest free area.

            if (_queue.Count == 0)
            {
                int bestIndex = -1;

                float bestDistance =
                    float.PositiveInfinity;

                for (int z = 0; z < Size; z++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        int index = Index(x, z);

                        if (_blocked[index])
                            continue;

                        float distance =
                            Distance(
                                CellPosition(x, z),
                                playerPosition
                            );

                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            bestIndex = index;
                        }
                    }
                }

                if (bestIndex >= 0)
                {
                    _cost[bestIndex] = 0;

                    _queue.Enqueue(bestIndex, 0);
                }
            }

            // Reverse Dijkstra.
            // One navigation search for all runners.

            while (_queue.TryDequeue(
                out int current,
                out float priority))
            {
                if (priority > _cost[current])
                    continue;

                int x = current % Size;
                int z = current / Size;

                foreach (var direction in Directions)
                {
                    int nx = x + direction.X;
                    int nz = z + direction.Z;

                    if (!Inside(nx, nz))
                        continue;

                    int next = Index(nx, nz);

                    if (_blocked[next])
                        continue;

                    bool diagonal =
                        direction.X != 0 &&
                        direction.Z != 0;

                    if (diagonal &&
                        (_blocked[Index(nx, z)] ||
                         _blocked[Index(x, nz)]))
                    {
                        continue;
                    }

                    float newCost =
                        priority +
                        (diagonal ? 1.41421356f : 1f);

                    if (newCost >= _cost[next])
                        continue;

                    _cost[next] = newCost;

                    _queue.Enqueue(next, newCost);
                }
            }
        }

        public bool TryGetWaypoint(
            Enemy runner,
            Vector3 crystalPosition,
            float crystalRadius,
            IReadOnlyList<Enemy>? enemies,
            out Vector3 waypoint)
        {
            waypoint = runner.Position;

            if (!_ready)
                return false;

            int cx = Cell(runner.Position.X);
            int cz = Cell(runner.Position.Z);

            int currentIndex = Index(cx, cz);

            float currentCost = _cost[currentIndex];

            float bestScore =
                float.PositiveInfinity;

            bool found = false;

            // Search nearby reachable cells.
            // The chosen cell must lead to a lower cost.

            for (int dz = -5; dz <= 5; dz++)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    int x = cx + dx;
                    int z = cz + dz;

                    if (!Inside(x, z))
                        continue;

                    int index = Index(x, z);

                    if (_blocked[index] ||
                        float.IsPositiveInfinity(
                            _cost[index]))
                    {
                        continue;
                    }

                    if (!float.IsPositiveInfinity(
                            currentCost) &&
                        _cost[index] >= currentCost)
                    {
                        continue;
                    }

                    Vector3 target =
                        CellPosition(
                            x,
                            z,
                            runner.Position.Y
                        );

                    float distance =
                        Distance(
                            runner.Position,
                            target
                        );

                    if (distance < 0.10f)
                        continue;

                    float score =
                        _cost[index] +
                        distance / CellSize * 0.65f;

                    if (score >= bestScore)
                        continue;

                    if (!IsSegmentFree(
                        runner.Position,
                        target,
                        runner,
                        crystalPosition,
                        crystalRadius,
                        enemies))
                    {
                        continue;
                    }

                    bestScore = score;

                    waypoint = target;

                    found = true;
                }
            }

            return found;
        }
    }
}