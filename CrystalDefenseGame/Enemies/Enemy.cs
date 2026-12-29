using System;
using System.Collections.Generic;
using CrystalDefense.Core;
using Engine.Materials;
using Engine.OpenGL;
using OpenTK.Mathematics;

namespace CrystalDefenseGame.Enemies;

public class Enemy : GameObject
{
    public EnemyType Type { get; }

    public float Speed { get; }
    public int MaxHealth { get; }
    public int Health { get; private set; }
    public bool IsBoss { get; }

    public bool CanAttackCrystal { get; private set; }
    public bool CanAttackPlayer { get; private set; }

    public float AttackAnimationTime { get; set; } = -1.0f;

    public Vector3 MovementDirection { get; private set; }
        = Vector3.Zero;

    private bool _allowedToAttack;

    private Vector3 _steeringDirection = Vector3.Zero;

    // ORIGINAL CRYSTAL GOLEM SETTINGS

    private const float SeparationMargin = 0.35f;
    private const float AvoidanceRange = 2.4f;
    private const float SteeringStrength = 1.2f;
    private const float TurnSpeed = 5.0f;
    private const float CrystalExtraDistance = 0.05f;

    // SHADOW RUNNER SETTINGS

    private const float RunnerAttackCooldown = 1.0f;
    private const float RunnerMaxStep = 0.15f;

    private float _runnerAttackTimer;
    private float _waypointTimer;

    private bool _hasWaypoint;
    private Vector3 _waypoint;

    public ShadowRunnerPathfinder.FlowField? NavigationField
    {
        get;
        set;
    }

    // DEATH ANIMATION

    public bool IsDying { get; private set; }

    public float DeathTimer { get; private set; }

    public const float DeathDuration = 1.5f;

    public bool DeathAnimationFinished =>
        IsDying && DeathTimer >= DeathDuration;

    // CONSTRUCTOR

    public Enemy(
        Mesh mesh,
        Material material,
        Vector3 position,
        float speed = 0.5f,
        int health = 1,
        bool isBoss = false,
        Vector3? targetOffset = null,
        EnemyType type = EnemyType.CrystalGolem
    ) : base(
        mesh,
        material,
        position,
        radius: isBoss
            ? 1.0f
            : type == EnemyType.ShadowRunner
                ? 0.35f
                : 0.5f
    )
    {
        Type = type;

        Speed = MathF.Max(0.0f, speed);
        MaxHealth = Math.Max(1, health);
        Health = MaxHealth;
        IsBoss = isBoss;
    }

    // CRYSTAL ATTACK PERMISSION

    public void SetAttackPermission(bool allowed)
    {
        _allowedToAttack =
            allowed &&
            IsAlive &&
            Type == EnemyType.CrystalGolem;

        if (!_allowedToAttack)
        {
            CanAttackCrystal = false;
            AttackAnimationTime = -1.0f;
        }
    }

    // PLAYER ATTACK

    public bool TryAttackPlayer(
        Vector3 playerPosition,
        float playerRadius)
    {
        if (!IsAlive ||
            Type != EnemyType.ShadowRunner ||
            !CanAttackPlayer ||
            _runnerAttackTimer > 0.0f)
        {
            return false;
        }

        float attackDistance =
            ShadowRunnerPathfinder.GetPlayerAttackDistance(
                this,
                playerRadius
            );

        float distance =
            ShadowRunnerPathfinder.Distance(
                Position,
                playerPosition
            );

        if (distance > attackDistance)
            return false;

        _runnerAttackTimer = RunnerAttackCooldown;

        return true;
    }

    // DEATH ANIMATION

    public void UpdateDeathAnimation(float deltaTime)
    {
        if (!IsDying)
            return;

        DeathTimer = MathF.Min(
            DeathTimer + MathF.Max(0.0f, deltaTime),
            DeathDuration
        );
    }

    // CRYSTAL GOLEM UPDATE

    public void Update(
        float deltaTime,
        Vector3 crystalPosition,
        float crystalRadius)
    {
        Update(
            deltaTime,
            crystalPosition,
            crystalRadius,
            null
        );
    }

    // ORIGINAL CRYSTAL GOLEM MOVEMENT

    public void Update(
        float deltaTime,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? otherEnemies)
    {
        if (!IsAlive ||
            deltaTime <= 0.0f ||
            Type != EnemyType.CrystalGolem)
        {
            return;
        }

        MovementDirection = Vector3.Zero;
        CanAttackPlayer = false;

        Vector3 toCrystal = crystalPosition - Position;

        toCrystal.Y = 0.0f;

        float crystalDistance = toCrystal.Length;

        float stopDistance =
            crystalRadius +
            Radius +
            CrystalExtraDistance;

        float desiredStopDistance = _allowedToAttack
            ? stopDistance
            : stopDistance + 1.9f;

        if (crystalDistance <= desiredStopDistance + 0.08f)
        {
            CanAttackCrystal =
                _allowedToAttack &&
                crystalDistance <= stopDistance + 0.20f;

            _steeringDirection = Vector3.Zero;

            if (!CanAttackCrystal)
                AttackAnimationTime = -1.0f;

            return;
        }

        CanAttackCrystal = false;
        AttackAnimationTime = -1.0f;

        Vector3 desiredDirection =
            toCrystal / crystalDistance;

        Vector3 avoidance = Vector3.Zero;

        if (otherEnemies != null)
        {
            foreach (Enemy other in otherEnemies)
            {
                if (ReferenceEquals(other, this) ||
                    !other.IsAlive ||
                    other.Type != EnemyType.CrystalGolem)
                {
                    continue;
                }

                Vector3 difference =
                    Position - other.Position;

                difference.Y = 0.0f;

                float distance = difference.Length;

                if (distance < 0.0001f ||
                    distance >= AvoidanceRange)
                {
                    continue;
                }

                float strength =
                    (AvoidanceRange - distance) /
                    AvoidanceRange;

                avoidance +=
                    difference / distance * strength;
            }
        }

        Vector3 desiredSteering =
            desiredDirection +
            avoidance * SteeringStrength;

        if (desiredSteering.LengthSquared < 0.0001f)
            desiredSteering = desiredDirection;

        desiredSteering.Normalize();

        if (_steeringDirection.LengthSquared < 0.0001f)
        {
            _steeringDirection = desiredSteering;
        }
        else
        {
            float blend = Math.Clamp(
                TurnSpeed * deltaTime,
                0.0f,
                1.0f
            );

            Vector3 blended =
                _steeringDirection * (1.0f - blend) +
                desiredSteering * blend;

            if (blended.LengthSquared > 0.0001f)
            {
                blended.Normalize();

                _steeringDirection = blended;
            }
            else
            {
                _steeringDirection = desiredSteering;
            }
        }

        float step = MathF.Min(
            Speed * deltaTime,
            crystalDistance - desiredStopDistance
        );

        if (step <= 0.0f)
            return;

        Vector3 nextPosition =
            Position + _steeringDirection * step;

        Vector3 nextToCrystal =
            nextPosition - crystalPosition;

        nextToCrystal.Y = 0.0f;

        if (nextToCrystal.Length <
            crystalRadius + Radius)
        {
            return;
        }

        if (otherEnemies != null)
        {
            foreach (Enemy other in otherEnemies)
            {
                if (ReferenceEquals(other, this) ||
                    !other.IsAlive)
                {
                    continue;
                }

                Vector3 difference =
                    nextPosition - other.Position;

                difference.Y = 0.0f;

                float minimumDistance =
                    other.Type == EnemyType.CrystalGolem
                    ? Radius + other.Radius + SeparationMargin
                    : ShadowRunnerPathfinder
                        .GetMinimumEnemyDistance(this, other);

                if (difference.LengthSquared <
                    minimumDistance * minimumDistance)
                {
                    return;
                }
            }
        }

        Position = nextPosition;

        MovementDirection = _steeringDirection;
    }

    // SHADOW RUNNER UPDATE

    public void UpdateShadowRunner(
        float deltaTime,
        Vector3 playerPosition,
        float playerRadius,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? otherEnemies)
    {
        if (!IsAlive ||
            deltaTime <= 0.0f ||
            Type != EnemyType.ShadowRunner)
        {
            return;
        }

        CanAttackCrystal = false;
        AttackAnimationTime = -1.0f;
        CanAttackPlayer = false;

        MovementDirection = Vector3.Zero;

        _runnerAttackTimer = MathF.Max(
            0.0f,
            _runnerAttackTimer - deltaTime
        );

        _waypointTimer -= deltaTime;

        float attackDistance =
            ShadowRunnerPathfinder.GetPlayerAttackDistance(
                this,
                playerRadius
            );

        UpdatePlayerAttackState(
            playerPosition,
            attackDistance,
            crystalPosition,
            crystalRadius,
            otherEnemies
        );

        if (CanAttackPlayer)
        {
            _hasWaypoint = false;
            _waypointTimer = 0.0f;

            return;
        }

        float step = MathF.Min(
            Speed * deltaTime,
            RunnerMaxStep
        );

        if (step <= 0.0001f)
            return;

        // DIRECT MOVEMENT TOWARDS PLAYER

        Vector3 directTarget =
            ShadowRunnerPathfinder.GetContactPosition(
                Position,
                playerPosition,
                attackDistance - 0.05f
            );

        // The attack target must be reachable.
        // Keep the real player position for attack checks.
        directTarget =
            ShadowRunnerPathfinder.ClampRunnerTarget(
                directTarget,
                this
            );

        if (ShadowRunnerPathfinder.Distance(
                Position,
                directTarget) <= 0.015f &&
            ShadowRunnerPathfinder.HasClearAttack(
                this,
                playerPosition,
                crystalPosition,
                crystalRadius,
                otherEnemies))
        {
            _hasWaypoint = false;
            MovementDirection = Vector3.Zero;
            return;
        }

        if (ShadowRunnerPathfinder.Distance(
                Position,
                directTarget) > 0.015f &&
            ShadowRunnerPathfinder.IsSegmentFree(
                Position,
                directTarget,
                this,
                crystalPosition,
                crystalRadius,
                otherEnemies))
        {
            _hasWaypoint = false;
            _waypointTimer = 0.0f;

            MoveRunnerTo(
                directTarget,
                step,
                crystalPosition,
                crystalRadius,
                otherEnemies
            );

            UpdatePlayerAttackState(
                playerPosition,
                attackDistance,
                crystalPosition,
                crystalRadius,
                otherEnemies
            );

            return;
        }

        // CHECK CURRENT WAYPOINT

        if (_hasWaypoint)
        {
            float distance =
                ShadowRunnerPathfinder.Distance(
                    Position,
                    _waypoint
                );

            bool pathFree =
                ShadowRunnerPathfinder.IsSegmentFree(
                    Position,
                    _waypoint,
                    this,
                    crystalPosition,
                    crystalRadius,
                    otherEnemies
                );

            if (distance < 0.06f || !pathFree)
            {
                _hasWaypoint = false;
                _waypointTimer = 0.0f;
            }
        }

        // FIND NEW WAYPOINT

        if (!_hasWaypoint &&
            _waypointTimer <= 0.0f)
        {
            _waypointTimer = 0.12f;

            if (NavigationField != null &&
                NavigationField.TryGetWaypoint(
                    this,
                    crystalPosition,
                    crystalRadius,
                    otherEnemies,
                    out Vector3 waypoint))
            {
                _waypoint = waypoint;

                _hasWaypoint = true;
            }
        }

        // FOLLOW WAYPOINT

        if (_hasWaypoint)
        {
            bool moved = MoveRunnerTo(
                _waypoint,
                step,
                crystalPosition,
                crystalRadius,
                otherEnemies
            );

            if (!moved)
            {
                _hasWaypoint = false;
                _waypointTimer = 0.20f;
            }
        }

        UpdatePlayerAttackState(
            playerPosition,
            attackDistance,
            crystalPosition,
            crystalRadius,
            otherEnemies
        );
    }

    // SHADOW RUNNER MOVEMENT

    private bool MoveRunnerTo(
        Vector3 target,
        float step,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? otherEnemies)
    {
        Vector3 difference =
            ShadowRunnerPathfinder.Horizontal(
                target - Position
            );

        float distance = difference.Length;

        if (distance <= 0.0001f)
            return false;

        Vector3 direction =
            difference / distance;

        // Limit movement to avoid overshooting.
        Vector3 movement =
            direction * MathF.Min(step, distance);

        // Slide along the wall instead of rejecting
        // the complete movement.
        Vector3 nextPosition =
            ShadowRunnerPathfinder.SlideAlongWall(
                Position,
                movement,
                this
            );

        Vector3 actualMovement =
            ShadowRunnerPathfinder.Horizontal(
                nextPosition - Position
            );

        if (actualMovement.LengthSquared < 0.00000001f)
            return false;

        if (!ShadowRunnerPathfinder.IsSegmentFree(
            Position,
            nextPosition,
            this,
            crystalPosition,
            crystalRadius,
            otherEnemies))
        {
            return false;
        }

        Position = nextPosition;

        // Face the actual movement direction,
        // including movement along the wall.
        MovementDirection =
            ShadowRunnerPathfinder.Normalize(
                actualMovement
            );

        return true;
    }

    // CHECK PLAYER ATTACK RANGE

    private void UpdatePlayerAttackState(
        Vector3 playerPosition,
        float attackDistance,
        Vector3 crystalPosition,
        float crystalRadius,
        IReadOnlyList<Enemy>? otherEnemies)
    {
        float distance =
            ShadowRunnerPathfinder.Distance(
                Position,
                playerPosition
            );

        CanAttackPlayer =
            distance <= attackDistance &&
            ShadowRunnerPathfinder.HasClearAttack(
                this,
                playerPosition,
                crystalPosition,
                crystalRadius,
                otherEnemies
            );
    }

    // DAMAGE AND DEATH

    public void TakeDamage(int amount = 1)
    {
        if (!IsAlive || amount <= 0)
            return;

        Health = Math.Max(0, Health - amount);

        if (Health == 0)
        {
            IsDying = true;

            DeathTimer = 0.0f;

            CanAttackCrystal = false;
            CanAttackPlayer = false;

            _allowedToAttack = false;

            _hasWaypoint = false;
            _waypointTimer = 0.0f;

            AttackAnimationTime = -1.0f;

            MovementDirection = Vector3.Zero;

            _steeringDirection = Vector3.Zero;

            Destroy();

            Console.WriteLine(
                $"{Type} defeated! Shattering..."
            );
        }
    }
}