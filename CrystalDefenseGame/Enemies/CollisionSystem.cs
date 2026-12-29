using System;
using System.Collections.Generic;

using CrystalDefense.PlayerAndProjectiles;

using OpenTK.Mathematics;

using CrystalEntity = CrystalDefense.Crystal.Crystal;

namespace CrystalDefenseGame.Enemies;

public sealed class CollisionSystem
{
    // =============================================
    // CRYSTAL GOLEM ATTACK SETTINGS
    // =============================================

    private const float AttackCooldown = 3.0f;

    private const float ImpactTime = 2.45f;

    private readonly Dictionary<Enemy, float> _attackTimers =
        new();

    private readonly List<Enemy> _deadAttackers =
        new();

    // =============================================
    // PROJECTILE - ENEMY COLLISIONS
    // =============================================

    public void CheckProjectileEnemyCollisions(
        IReadOnlyList<Enemy> enemies,
        IReadOnlyList<Projectile> projectiles)
    {
        foreach (Projectile projectile in projectiles)
        {
            if (!projectile.IsAlive)
                continue;

            foreach (Enemy enemy in enemies)
            {
                if (!enemy.IsAlive)
                    continue;

                float distance = Vector3.Distance(
                    projectile.Position,
                    enemy.Position
                );

                float collisionDistance =
                    projectile.Radius + enemy.Radius;

                if (distance <= collisionDistance)
                {
                    enemy.TakeDamage(1);

                    projectile.Destroy();

                    Console.WriteLine(
                        $"{enemy.Type} hit by projectile!"
                    );

                    break;
                }
            }
        }
    }

    // =============================================
    // ENEMY - CRYSTAL COLLISIONS
    // =============================================

    public void CheckEnemyCrystalCollisions(
        IReadOnlyList<Enemy> enemies,
        CrystalEntity crystal,
        float deltaTime)
    {
        // Remove timers belonging to defeated enemies.

        _deadAttackers.Clear();

        foreach (var entry in _attackTimers)
        {
            if (!entry.Key.IsAlive)
            {
                _deadAttackers.Add(entry.Key);
            }
        }

        foreach (Enemy enemy in _deadAttackers)
        {
            _attackTimers.Remove(enemy);
        }

        foreach (Enemy enemy in enemies)
        {
            // Only Crystal Golems attack the crystal.

            if (
                !enemy.IsAlive ||
                enemy.Type != EnemyType.CrystalGolem
            )
            {
                _attackTimers.Remove(enemy);

                enemy.AttackAnimationTime = -1.0f;

                continue;
            }

            // Check attack permission.

            if (!enemy.CanAttackCrystal)
            {
                _attackTimers.Remove(enemy);

                enemy.AttackAnimationTime = -1.0f;

                continue;
            }

            // Check horizontal distance to the crystal.

            Vector3 difference =
                enemy.Position - crystal.Position;

            difference.Y = 0.0f;

            float attackDistance =
                enemy.Radius +
                crystal.Radius +
                0.25f;

            if (
                difference.LengthSquared >
                attackDistance * attackDistance
            )
            {
                _attackTimers.Remove(enemy);

                enemy.AttackAnimationTime = -1.0f;

                continue;
            }

            // =====================================
            // MAGIC ATTACK TIMER
            // =====================================

            float previousTime =
                _attackTimers.TryGetValue(
                    enemy,
                    out float timer
                )
                    ? timer
                    : 0.0f;

            float elapsedTime =
                previousTime +
                MathF.Max(0.0f, deltaTime);

            // Apply damage at the correct moment
            // during the magic attack animation.

            int previousHits = (int)MathF.Floor(
                (
                    previousTime +
                    AttackCooldown -
                    ImpactTime
                ) / AttackCooldown
            );

            int currentHits = (int)MathF.Floor(
                (
                    elapsedTime +
                    AttackCooldown -
                    ImpactTime
                ) / AttackCooldown
            );

            int hits =
                currentHits - previousHits;

            for (int i = 0; i < hits; i++)
            {
                crystal.TakeDamage(1);

                Console.WriteLine(
                    "Crystal Golem attacked the crystal!"
                );
            }

            // Restart the animation after each attack.

            float animationTime =
                elapsedTime % AttackCooldown;

            _attackTimers[enemy] =
                animationTime;

            enemy.AttackAnimationTime =
                animationTime;
        }
    }

    // =============================================
    // SWORD - ENEMY COLLISIONS
    // =============================================

    public void CheckSwordEnemyCollisions(
        Player player,
        IReadOnlyList<Enemy> enemies)
    {
        // A frozen or knocked-out player
        // cannot use the sword.

        if (!player.CanAct)
            return;

        if (!player.ConsumeSwordStrike())
            return;

        float minimumDot = MathF.Cos(
            MathHelper.DegreesToRadians(
                Player.SwordHalfAngleDegrees
            )
        );

        foreach (Enemy enemy in enemies)
        {
            if (!enemy.IsAlive)
                continue;

            Vector3 direction =
                enemy.Position - player.Position;

            direction.Y = 0.0f;

            float distance =
                direction.Length;

            float maximumDistance =
                Player.SwordReach + enemy.Radius;

            // Check sword attack range.

            if (distance > maximumDistance)
                continue;

            // Check sword attack direction.

            if (distance > 0.0001f)
            {
                direction.Normalize();

                float dot = Vector3.Dot(
                    player.FacingDirection,
                    direction
                );

                if (dot < minimumDot)
                    continue;
            }

            // Apply sword damage.

            enemy.TakeDamage(
                player.SwordDamage
            );

            Console.WriteLine(
                $"{enemy.Type} hit by sword!"
            );
        }
    }

    // =============================================
    // ENEMY - PLAYER COLLISIONS
    // =============================================

    public void CheckEnemyPlayerCollisions(
        IReadOnlyList<Enemy> enemies,
        Player player)
    {
        // =========================================
        // PLAYER PROTECTION
        // =========================================

        // Prevent enemy attacks while the player is:
        //
        // - Frozen
        // - Knocked out
        // - Dashing
        // - Invincible after receiving damage
        // - Recovering after a freeze
        //
        // This prevents immediate repeated freezing.

        if (!player.CanAct || player.IsInvincible)
        {
            return;
        }

        // =========================================
        // SHADOW RUNNER ATTACK
        // =========================================

        foreach (Enemy enemy in enemies)
        {
            if (!enemy.IsAlive)
                continue;

            if (enemy.Type != EnemyType.ShadowRunner)
                continue;

            // Check whether the Shadow Runner
            // can attack the player.

            bool canAttack =
                enemy.TryAttackPlayer(
                    player.Position,
                    player.Radius
                );

            if (!canAttack)
                continue;

            // Remove one health point.

            bool damageApplied =
                player.TakeDamage(1);

            // Freeze only if damage was applied
            // and the player is still conscious.

            if (
                damageApplied &&
                !player.IsKnockedOut
            )
            {
                player.ApplyFreeze();

                Console.WriteLine(
                    "Shadow Runner froze the player!"
                );
            }

            // Only one enemy attack per collision check.

            return;
        }

        // =========================================
        // CRYSTAL GOLEM - PLAYER COLLISION
        // =========================================

        foreach (Enemy enemy in enemies)
        {
            if (!enemy.IsAlive)
                continue;

            if (enemy.Type != EnemyType.CrystalGolem)
                continue;

            // Crystal Golems cause normal damage.
            // They do not freeze the player.

            if (enemy.CollidesWith(player))
            {
                player.TakeDamage(1);

                return;
            }
        }
    }
}