using System;

namespace CrystalDefenseGame.Enemies;

public sealed class EnemyWaveManager
{
    // =============================================
    // WAVE SETTINGS
    // =============================================

    public const int TotalWaves = 10;

    // Required by CrystalDefenseWindow and HUD.

    public int TotalWaveCount => TotalWaves;

    private const float WaveInterval = 25.0f;

    private const float InitialDelay = 5.0f;

    // Only one Shadow Runner per wave.

    private const int ShadowRunnersPerWave = 1;

    private readonly EnemySpawner _spawner;

    // =============================================
    // WAVE STATE
    // =============================================

    private float _waveTimer;

    private float _groupTimer;

    private bool _started;

    private int _currentGroup;

    private int _waveEnemyCount;

    private int _waveRunnerCount;

    private int _spawnedRunnerCount;

    public int CurrentWave { get; private set; }

    public bool AutoStartWaves { get; set; } = true;

    public bool IsCurrentWaveCleared =>
        _started &&
        CurrentWave > 0 &&
        _currentGroup >= 3 &&
        _spawner.AllEnemiesDefeated;

    public bool AllWavesCompleted =>
        CurrentWave >= TotalWaves &&
        IsCurrentWaveCleared;

    // =============================================
    // CONSTRUCTOR
    // =============================================

    public EnemyWaveManager(EnemySpawner spawner)
    {
        _spawner = spawner
            ?? throw new ArgumentNullException(
                nameof(spawner)
            );
    }

    // =============================================
    // START WAVE SYSTEM
    // =============================================

    public void Start()
    {
        _started = true;

        CurrentWave = 0;

        _currentGroup = 0;

        _waveEnemyCount = 0;

        _waveRunnerCount = 0;

        _spawnedRunnerCount = 0;

        _waveTimer = InitialDelay;

        _groupTimer = 0.0f;

        Console.WriteLine(
            $"First wave starts in {InitialDelay} seconds."
        );
    }

    // =============================================
    // UPDATE WAVE SYSTEM
    // =============================================

    public void Update(float deltaTime)
    {
        if (!_started)
            return;

        if (AllWavesCompleted)
            return;

        // =========================================
        // FIRST WAVE
        // =========================================

        if (CurrentWave == 0)
        {
            _waveTimer -= deltaTime;

            if (_waveTimer <= 0.0f)
            {
                StartNextWaveNow();
            }

            return;
        }

        // =========================================
        // SPAWN REMAINING GROUPS
        // =========================================

        if (_currentGroup < 3)
        {
            _groupTimer -= deltaTime;

            if (_groupTimer <= 0.0f)
            {
                SpawnNextGroup();
            }

            return;
        }

        // =========================================
        // WAIT UNTIL ALL ENEMIES ARE DEFEATED
        // =========================================

        if (!IsCurrentWaveCleared)
        {
            return;
        }

        // =========================================
        // WAIT FOR PLAYER UPGRADE
        // =========================================

        // Sarah's upgrade system calls
        // StartNextWaveNow() after an upgrade
        // has been selected.

        if (!AutoStartWaves)
        {
            return;
        }

        // =========================================
        // AUTOMATIC NEXT WAVE
        // =========================================

        _waveTimer -= deltaTime;

        if (_waveTimer <= 0.0f)
        {
            StartNextWaveNow();
        }
    }

    // =============================================
    // START NEXT WAVE
    // =============================================

    public void StartNextWaveNow()
    {
        if (!_started)
            return;

        if (CurrentWave >= TotalWaves)
            return;

        // Do not start a new wave while
        // the previous wave is still active.

        if (
            CurrentWave > 0 &&
            !IsCurrentWaveCleared
        )
        {
            return;
        }

        CurrentWave++;

        _currentGroup = 0;

        _spawnedRunnerCount = 0;

        // Increase the total enemy count
        // with each wave.

        _waveEnemyCount =
            10 + (CurrentWave - 1) * 3;

        // =========================================
        // ONLY ONE SHADOW RUNNER PER WAVE
        // =========================================

        _waveRunnerCount =
            ShadowRunnersPerWave;

        _waveTimer = WaveInterval;

        _groupTimer = 0.0f;

        int golemCount =
            _waveEnemyCount - _waveRunnerCount;

        Console.WriteLine(
            "===================================="
        );

        Console.WriteLine(
            $"WAVE {CurrentWave}/{TotalWaveCount}"
        );

        Console.WriteLine(
            $"Total enemies: {_waveEnemyCount}"
        );

        Console.WriteLine(
            $"Crystal Golems: {golemCount}"
        );

        Console.WriteLine(
            $"Shadow Runners: {_waveRunnerCount}"
        );

        Console.WriteLine(
            "===================================="
        );

        SpawnNextGroup();
    }

    // =============================================
    // SPAWN NEXT GROUP
    // =============================================

    private void SpawnNextGroup()
    {
        if (_currentGroup >= 3)
            return;

        int groupCount;

        // =========================================
        // GROUP 1: 20% OF ENEMIES
        // =========================================

        if (_currentGroup == 0)
        {
            groupCount =
                _waveEnemyCount / 5;
        }

        // =========================================
        // GROUP 2: 30% OF ENEMIES
        // =========================================

        else if (_currentGroup == 1)
        {
            groupCount =
                _waveEnemyCount * 3 / 10;
        }

        // =========================================
        // GROUP 3: REMAINING ENEMIES
        // =========================================

        else
        {
            int firstGroup =
                _waveEnemyCount / 5;

            int secondGroup =
                _waveEnemyCount * 3 / 10;

            groupCount =
                _waveEnemyCount -
                firstGroup -
                secondGroup;
        }

        // =========================================
        // SHADOW RUNNER DISTRIBUTION
        // =========================================

        int remainingRunners =
            _waveRunnerCount -
            _spawnedRunnerCount;

        int runnerCount = 0;

        // Spawn the single Shadow Runner
        // in the first group of each wave.

        if (
            _currentGroup == 0 &&
            remainingRunners > 0
        )
        {
            runnerCount = Math.Min(
                remainingRunners,
                groupCount
            );
        }

        int golemCount =
            groupCount - runnerCount;

        _spawnedRunnerCount += runnerCount;

        // =========================================
        // ENEMY SPEED
        // =========================================

        float golemSpeed =
            0.5f +
            (CurrentWave - 1) * 0.06f;

        // Shadow Runner moves twice as fast.

        float runnerSpeed =
            golemSpeed * 2.0f;

        // =========================================
        // ENEMY HEALTH
        // =========================================

        int health;

        if (CurrentWave <= 3)
        {
            health = 1;
        }
        else if (CurrentWave <= 6)
        {
            health = 2;
        }
        else
        {
            health = 3;
        }

        // =========================================
        // SPAWN CRYSTAL GOLEMS
        // =========================================

        if (golemCount > 0)
        {
            _spawner.SpawnWave(
                golemCount,
                golemSpeed,
                health,
                1.0f,
                EnemyType.CrystalGolem
            );
        }

        // =========================================
        // SPAWN SHADOW RUNNER
        // =========================================

        if (runnerCount > 0)
        {
            _spawner.SpawnWave(
                runnerCount,
                runnerSpeed,
                health,
                1.0f,
                EnemyType.ShadowRunner
            );
        }

        // =========================================
        // GROUP INFORMATION
        // =========================================

        Console.WriteLine(
            $"Wave {CurrentWave} - " +
            $"Group {_currentGroup + 1}/3"
        );

        Console.WriteLine(
            $"Crystal Golems: {golemCount}"
        );

        Console.WriteLine(
            $"Shadow Runners: {runnerCount}"
        );

        _currentGroup++;

        _groupTimer = WaveInterval;
    }
}