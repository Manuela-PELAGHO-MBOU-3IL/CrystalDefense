using System;
using System.Collections.Generic;
using System.IO;

using CrystalDefenseGame.Enemies;
using CrystalDefenseGame.Materials;
using CrystalDefense.Core;
using CrystalDefense.Game.Flow;
using CrystalDefense.PlayerAndProjectiles;
using CrystalDefense.Game.UI;
using CrystalDefense.Game.Scenery;

using CrystalEntity = CrystalDefense.Crystal.Crystal;

using Engine;
using Engine.Geometry;
using Engine.Geometry.Loaders;
using Engine.Lighting;
using Engine.Materials;
using Engine.Materials.AmbientDiffuseSpecular;
using Engine.Materials.NormalMapping;
using Engine.Materials.UnlitTexture;
using Engine.OpenGL;

using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace CrystalDefense.Game;

// The main window. It loads the models once (Initialize), creates a fresh game when needed (StartNewGame)
// and switches between the screens of the game: menu, playing, pause, upgrade choice, victory, defeat.
internal sealed class CrystalDefenseWindow : Application
{
    // =============================================
    // ENGINE
    // =============================================

    private OpenGlRenderer _renderer = null!;
    private Camera _camera = null!;

    private readonly List<IDisposable> _resources = new();

    // =============================================
    // ARENA AND CRYSTAL
    // =============================================

    private ArenaBounds _arenaBounds = null!;

    private readonly List<(
        Mesh Mesh,
        Material Material,
        Matrix4 Model
    )> _arenaObjects = new();

    private Mesh _crystalMesh = null!;
    private Material _crystalMaterial = null!;
    private CrystalEntity _crystal = null!;
    private GameState _gameState = null!;
    private CrystalHealthBar _crystalHealthBar = null!;

    // SCENERY AND EFFECTS - MANUELA
    private const int ForestSectorCount = 8;
    private readonly CulledScenery _forest = new();
    private ArenaBanners _banners = null!;
    private CrystalVisuals _crystalVisuals = null!;
    private TransparentEffects _effects = null!;
    private float _sceneTime;

    // F3 shows the frame rate and the number of forest sectors that are drawn, F4 switches frustum culling on and off.
    private bool _showDebugOverlay;
    private float _fps;
    private float _fpsTimer;
    private int _frameCount;

    // =============================================
    // PLAYER - SARAH
    // =============================================

    private Mesh[] _knightParts = null!;
    private Material _knightMaterial = null!;

    private Mesh _projectileMesh = null!;
    private Material _projectileMaterial = null!;

    private Player _player = null!;
    private OrbitCamera _orbitCamera = null!;
    private ProjectileManager _projectiles = null!;

    private readonly PlayerInput _input = new();

    // =============================================
    // ONS - ENEMIES
    // =============================================

    private Mesh _enemyMesh = null!;
    private Material _enemyMaterial = null!;

    private EnemySpawner _enemySpawner = null!;
    private EnemyWaveManager _enemyWaveManager = null!;
    private CollisionSystem _collisionSystem = null!;

    // Crystal Golem

    private CrystalGolemRenderer? _golemRenderer;

    private Dictionary<int, Material>? _golemMaterials;

    // Shadow Runner

    private CrystalGolemRenderer? _shadowRunnerRenderer;

    private Dictionary<int, Material>? _shadowRunnerMaterials;

    private Material? _shadowRunnerFragmentMaterial;

    // =============================================
    // SHADOW RUNNER FREEZE EFFECT
    // =============================================

    private ShadowRunnerFreezeEffect _freezeEffect = null!;

    // Prevent counting the same enemy multiple times.

    private readonly HashSet<Enemy> _countedDeadEnemies =
        new();

    // =============================================
    // GAME FLOW AND UI - SARAH
    // =============================================

    private UiRenderer _uiRenderer = null!;
    private GameUi _gameUi = null!;

    private readonly Random _random = new();

    private GameScreen _screen = GameScreen.MainMenu;

    private float _screenTime;
    private float _waveTime;

    private int _score;
    private int _kills;

    private Upgrade[] _upgradeChoices =
        Array.Empty<Upgrade>();

    private int _selectedUpgrade;

    // =============================================
    // CONSTRUCTOR
    // =============================================

    public CrystalDefenseWindow(
        GameWindowSettings gameSettings,
        NativeWindowSettings windowSettings
    ) : base(gameSettings, windowSettings)
    {
    }

    // =============================================
    // INITIALIZE
    // =============================================

    protected override void Initialize()
    {
        VSync = VSyncMode.On;

        Title = "Crystal Defense";

        _renderer = new OpenGlRenderer();

        // Initialize the Shadow Runner freeze effect.
        // Keep automatically manages resource disposal.

        _freezeEffect = Keep(
            new ShadowRunnerFreezeEffect()
        );

        _crystalHealthBar = new CrystalHealthBar();

        _uiRenderer = new UiRenderer();

        _gameUi = new GameUi(_uiRenderer);

        // SARAH - CAMERA

        _camera = new Camera(
            new Vector3(0.0f, 28.0f, 22.0f),
            Vector3.Zero
        )
        {
            // The sky dome has a radius of 85: it must stay inside the far plane even when the camera is far
            // from the middle of the arena. The Camera class is not changed, only this property is set.
            FarPlane = 140.0f
        };

        // LIGHTING
        _renderer.DirectionalLight = new DirectionalLight
        {
            Direction = new Vector3(-1.0f, 1.7f, 1.0f),
            AmbientColor = new Vector3(0.28f, 0.31f, 0.38f),
            DiffuseColor = Vector3.One,
            SpecularColor = Vector3.One
        };

        // ARENA
        // Playable radius = inner face of the curb in Blender/make_arena.py (WALL_IN = 15.0).
        _arenaBounds = new ArenaBounds(
            new Vector2(0.0f, 0.0f),
            ArenaLayout.PlayRadius
        );

        // Flagstone floor and stone blocks: normal mapping gives the stones a relief (lecture 5).
        // A high shininess keeps the highlights small, so the floor does not dazzle.
        LoadArenaObject(
            "Arena_Stone.obj",
            "stone_color.png",
            "stone_normal.png",
            90.0f
        );

        LoadArenaObject(
            "Arena_Floor.obj",
            "floor_color.png",
            "floor_normal.png",
            160.0f
        );

        LoadArenaObject(
            "Arena_Gates.obj",
            "gates_color.png",
            360.0f
        );

        // Glowing rune rings and crystal clusters: unlit, so that they always shine.
        LoadUnlitArenaObject(
            "Arena_Magic.obj",
            "magic_color.png"
        );

        // Meadow with a tiled normal map (lecture 5), then the hills in the distance.
        LoadArenaObject(
            "Arena_Ground.obj",
            "ground_color.png",
            "ground_normal.png",
            80.0f
        );

        LoadArenaObject(
            "Arena_Hills.obj",
            "hills_color.png",
            60.0f
        );

        // Sky dome: a big sphere seen from the inside, drawn without lighting.
        LoadUnlitArenaObject(
            "Arena_Sky.obj",
            "sky_color.png"
        );

        // Forest: 8 sectors of 45 degrees. Each one gets a bounding sphere so that it can be
        // frustum-culled (lecture 6) when the camera does not look at it.
        var forestMaterial = new AmbientDiffuseSpecularMaterial(
            LoadArenaTexture("trees_color.png")
        )
        {
            Shininess = 4.0f
        };

        for (int sector = 0; sector < ForestSectorCount; sector++)
        {
            LoadForestSector($"Arena_Trees_{sector}.obj", forestMaterial);
        }

        // Banners on the gate pillars: a scene graph (lecture 8), animated in Update.
        var bannerMaterial = new AmbientDiffuseSpecularMaterial(
            LoadArenaTexture("gates_color.png")
        )
        {
            Shininess = 40.0f
        };

        _banners = new ArenaBanners(
            LoadArenaMesh("Arena_Banner.obj"),
            bannerMaterial
        );

        // MANUELA - CRYSTAL

        string arenaDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Arena"
        );

        string crystalPath = Path.Combine(
            arenaDirectory,
            "Arena_Crystal.obj"
        );

        if (!File.Exists(crystalPath))
        {
            throw new FileNotFoundException(
                "Crystal model not found.",
                crystalPath
            );
        }

        _crystalMesh = Keep(
            new Mesh(
                ObjLoader.Load(crystalPath)
            )
        );

        string crystalTexturePath = Path.Combine(
            arenaDirectory,
            "crystal_color.png"
        );

        if (!File.Exists(crystalTexturePath))
        {
            throw new FileNotFoundException(
                "Crystal texture not found.",
                crystalTexturePath
            );
        }

        _crystalMaterial =
            new AmbientDiffuseSpecularMaterial(
                Keep(
                    Texture.FromFile(crystalTexturePath)
                )
            )
            {
                Shininess = 562.5f
            };

        // Reflective crystal (lecture 3), unstable when its health is low, glow and shield (lecture 8).
        _crystalVisuals = new CrystalVisuals(
            LoadArenaTexture("crystal_env.png"),
            LoadArenaTexture("crystal_color.png")
        );

        _effects = new TransparentEffects(
            LoadArenaMesh("Arena_Shield.obj"),
            LoadArenaTexture("shield_color.png"),
            _crystalMesh,
            LoadArenaTexture("magic_color.png")
        );

        // KNIGHT - SARAH
        // Knight modelled in Blender (source: Blender/knight.blend), made of six parts that are
        // animated as a scene graph (see KnightModel). All parts share one UV atlas with two textures
        // baked in Blender: the colours (worn metal, striped cloth, leather...) and a normal map for
        // the small reliefs (scratches, hammered metal, woven cloth), drawn with normal mapping.

        _knightMaterial =
            new NormalMappingMaterial(
                Keep(
                    LoadTexture("knight_color.png")
                ),

                Keep(
                    LoadTexture("knight_normal.png")
                )
            )
            {
                Shininess = 40.0f
            };

        _knightParts = new[]
        {
            LoadKnightPart("knight_body.obj"),

            LoadKnightPart("knight_leg_right.obj"),

            LoadKnightPart("knight_leg_left.obj"),

            LoadKnightPart("knight_arm_right.obj"),

            LoadKnightPart("knight_arm_left.obj"),

            LoadKnightPart("knight_cape.obj")
        };

        // SARAH - PROJECTILES
        // Small low-poly energy orb modelled in Blender (source: Blender/projectile.blend).
        // Unlit, so that it always looks bright.

        string projectilePath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "projectile.obj"
        );

        _projectileMesh = Keep(
            new Mesh(
                ObjLoader.Load(projectilePath)
            )
        );

        _projectileMaterial =
            new UnlitTextureMaterial(
                Keep(
                    LoadTexture("projectile.png")
                )
            );

        // =============================================
        // CRYSTAL GOLEM
        // =============================================

    string glbPath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Models",
            "CrystalGolem.glb"
        );

        // Lightweight fallback mesh.
        _enemyMesh = Keep(
            new Mesh(
                Primitives.CreateCube(1.0f)
            )
        );

        _enemyMaterial =
            new AmbientDiffuseSpecularMaterial(
                Keep(
                    TextureFactory.FromColor(120, 115, 135)
                )
            )
            {
                Shininess = 32.0f
            };

        // Load original Crystal Golem.

        if (File.Exists(glbPath))
        {
            var golemModel =
                CrystalGolemLoader.Load(
                    "CrystalGolem.glb"
                );

            var golemParts =
                CrystalGolemMeshLoader.LoadParts(
                    glbPath
                );

            _golemRenderer = Keep(
                new CrystalGolemRenderer(
                    golemParts,
                    "CrystalGolem.glb"
                )
            );

            _golemMaterials =
                CrystalGolemMaterialLoader.LoadMaterials(
                    golemModel,
                    texture => Keep(texture)
                );

            Console.WriteLine(
                $"Crystal Golem loaded: " +
                $"{golemParts.Count} parts"
            );
        }

        // =============================================
        // SHADOW RUNNER
        // =============================================

        string shadowRunnerPath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Models",
            "ShadowRunner.glb"
        );

        if (!File.Exists(shadowRunnerPath))
        {
            throw new FileNotFoundException(
                "Shadow Runner GLB not found.",
                shadowRunnerPath
            );
        }

        // Load Shadow Runner model.

        var shadowRunnerModel =
            CrystalGolemLoader.Load(
                "ShadowRunner.glb"
            );

        // Load Shadow Runner geometry.

        var shadowRunnerParts =
            CrystalGolemMeshLoader.LoadParts(
                shadowRunnerPath
            );

        // Create a separate animated renderer.

        _shadowRunnerRenderer = Keep(
            new CrystalGolemRenderer(
                shadowRunnerParts,
                "ShadowRunner.glb"
            )
        );

        // Load original blue materials.

        _shadowRunnerMaterials =
            CrystalGolemMaterialLoader.LoadMaterials(
                shadowRunnerModel,
                texture => Keep(texture)
            );

        // Blue crystal death fragments.

        _shadowRunnerFragmentMaterial =
            new AmbientDiffuseSpecularMaterial(
                Keep(
                    TextureFactory.FromColor(0, 210, 255)
                )
            )
            {
                Shininess = 32.0f
            };

        Console.WriteLine(
            $"Shadow Runner loaded: " +
            $"{shadowRunnerParts.Count} parts"
        );

        // START GAME

        StartNewGame();

        ShowScreen(GameScreen.MainMenu);

        Console.WriteLine(
            "Crystal Defense initialized."
        );
    }

    // =============================================
    // SARAH - START A NEW GAME (also used by play again)
    // =============================================

    // Creates everything that changes during a game; the loaded models are reused.
    private void StartNewGame()
    {
        // Manuela - crystal and game state.
        _crystal = new CrystalEntity(
            _crystalMesh,
            _crystalMaterial,
            Vector3.Zero,
            collisionRadius: 3.8f
        );

        _gameState = new GameState();

        // Sarah - knight, projectiles and camera.
        var knightModel = new KnightModel(
            _knightParts[0],
            _knightParts[1],
            _knightParts[2],
            _knightParts[3],
            _knightParts[4],
            _knightParts[5],
            _knightMaterial
        );

        _player = new Player(
            knightModel,
            _knightParts[0],
            _knightMaterial,
            new Vector3(0.0f, 0.0f, 6.5f),
            radius: 0.6f
        )
        {
            Scale = 1.2f
        };

        _projectiles = new ProjectileManager(
            _projectileMesh,
            _projectileMaterial
        )
        {
            ShootingHeight = 0.6f
        };

        _orbitCamera = new OrbitCamera(
            _camera,
            _player.Position
        );

        // Dispose the previous enemy spawner.

        // Ons - enemies, collisions and waves.
        _enemySpawner?.Dispose();

        // Create a new enemy spawner.

        _enemySpawner = new EnemySpawner(
            _enemyMesh,
            _enemyMaterial
        );

        // Register Crystal Golem renderer.

        if (_golemRenderer != null &&
            _golemMaterials != null)
        {
            _enemySpawner.SetGolemRenderer(
                _golemRenderer,
                _golemMaterials
            );
        }

        // Register Shadow Runner renderer.

        if (_shadowRunnerRenderer != null &&
            _shadowRunnerMaterials != null)
        {
            _enemySpawner.SetShadowRunnerRenderer(
                _shadowRunnerRenderer,
                _shadowRunnerMaterials,
                _shadowRunnerFragmentMaterial
            );
        }

        _collisionSystem = new CollisionSystem();

        // Sarah controls the next wave
        // after the upgrade selection.

        // The next wave starts only after the upgrade choice (see UpdatePlaying / ChooseUpgrade).
        _enemyWaveManager = new EnemyWaveManager(
            _enemySpawner
        )
        {
            AutoStartWaves = false
        };

        _enemyWaveManager.Start();

        _countedDeadEnemies.Clear();

        _score = 0;
        _kills = 0;
        _waveTime = 0.0f;
    }

    // =============================================
    // SHOW SCREEN
    // =============================================

    private void ShowScreen(GameScreen screen)
    {
        _screen = screen;

        _screenTime = 0.0f;
    }

    // =============================================
    // LOAD ARENA OBJECT
    // Lit arena object with a plain color texture (Blinn-Phong: ambient, diffuse, specular).
    private void LoadArenaObject(
        string fileName,
        string textureName,
        float shininess
    )
    {
        var material = new AmbientDiffuseSpecularMaterial(
            LoadArenaTexture(textureName)
        )
        {
            Shininess = shininess
        };

        _arenaObjects.Add((
            LoadArenaMesh(fileName),
            material,
            Matrix4.Identity
        ));
    }

    // Lit arena object with a normal map (tangent space), see NormalMappingMaterial.
    private void LoadArenaObject(
        string fileName,
        string textureName,
        string normalMapName,
        float shininess
    )
    {
        var material = new NormalMappingMaterial(
            LoadArenaTexture(textureName),
            LoadArenaTexture(normalMapName)
        )
        {
            Shininess = shininess
        };

        _arenaObjects.Add((
            LoadArenaMesh(fileName),
            material,
            Matrix4.Identity
        ));
    }

    // Arena object without lighting (glowing parts).
    private void LoadUnlitArenaObject(
        string fileName,
        string textureName
    )
    {
        var material = new UnlitTextureMaterial(
            LoadArenaTexture(textureName)
        );

        _arenaObjects.Add((
            LoadArenaMesh(fileName),
            material,
            Matrix4.Identity
        ));
    }

    private Mesh LoadArenaMesh(string fileName)
    {
        string arenaPath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Arena",
            fileName
        );

        if (!File.Exists(arenaPath))
        {
            throw new FileNotFoundException(
                $"Arena object not found: {fileName}",
                arenaPath
            );
        }

        return Keep(
            new Mesh(ObjLoader.Load(arenaPath))
        );
    }

    private Texture LoadArenaTexture(string textureName)
    {
        string texturePath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Arena",
            textureName
        );

        if (!File.Exists(texturePath))
        {
            throw new FileNotFoundException(
                $"Arena texture not found: {textureName}",
                texturePath
            );
        }

        return Keep(
            Texture.FromFile(texturePath)
        );
    }

    // =============================================
    // FRAMEBUFFER
    // =============================================

    protected override void FramebufferResized(
        int width,
        int height
    )
    {
        _renderer.Resize(width, height);
    }

    // =============================================
    // UPDATE GAME
    // =============================================

    protected override void Update(float deltaTime)
    {
        _screenTime += deltaTime;

        UpdateScenery(deltaTime);

        switch (_screen)
        {
            case GameScreen.MainMenu:

                UpdateMainMenu(deltaTime);

                break;

            case GameScreen.Playing:

                UpdatePlaying(deltaTime);

                break;

            case GameScreen.Paused:

                UpdatePaused(deltaTime);

                break;

            case GameScreen.ChoosingUpgrade:

                UpdateUpgradeChoice(deltaTime);

                break;

            case GameScreen.Victory:

            case GameScreen.Defeat:

                UpdateEndScreen(deltaTime);

                break;
        }
    }

    // =============================================
    // MAIN MENU
    // =============================================

    private void UpdateMainMenu(float deltaTime)
    {
        if (KeyboardState.IsKeyPressed(Keys.Escape))
        {
            Close();

            return;
        }

        if (
            KeyboardState.IsKeyPressed(Keys.Enter) ||
            KeyboardState.IsKeyPressed(Keys.KeyPadEnter) ||
            KeyboardState.IsKeyPressed(Keys.Space) ||
            MouseState.IsButtonPressed(MouseButton.Left)
        )
        {
            ShowScreen(GameScreen.Playing);

            return;
        }

        // The camera turns slowly around the knight behind the menu.
        _orbitCamera.Rotate(deltaTime * 0.15f);

        UpdateCamera(deltaTime);
    }

    // =============================================
    // PAUSE
    // =============================================

    private void UpdatePaused(float deltaTime)
    {
        if (
            KeyboardState.IsKeyPressed(Keys.Escape) ||
            KeyboardState.IsKeyPressed(Keys.P)
        )
        {
            ShowScreen(GameScreen.Playing);

            return;
        }

        if (KeyboardState.IsKeyPressed(Keys.M))
        {
            StartNewGame();

            ShowScreen(GameScreen.MainMenu);
        }
    }

    // =============================================
    // END SCREEN
    // =============================================

    private void UpdateEndScreen(float deltaTime)
    {
        // A short delay, so that a key held during the last fight does not skip this screen.
        if (_screenTime > 0.8f)
        {
            if (
                KeyboardState.IsKeyPressed(Keys.Enter) ||
                KeyboardState.IsKeyPressed(Keys.KeyPadEnter)
            )
            {
                StartNewGame();

                ShowScreen(GameScreen.Playing);

                return;
            }

            if (KeyboardState.IsKeyPressed(Keys.Escape))
            {
                StartNewGame();

                ShowScreen(GameScreen.MainMenu);

                return;
            }
        }

        _orbitCamera.Rotate(deltaTime * 0.1f);

        UpdateCamera(deltaTime);
    }

    // =============================================
    // MAIN GAMEPLAY
    // =============================================

    private void UpdatePlaying(float deltaTime)
    {
        if (
            KeyboardState.IsKeyPressed(Keys.Escape) ||
            KeyboardState.IsKeyPressed(Keys.P)
        )
        {
            ShowScreen(GameScreen.Paused);

            return;
        }

        _waveTime += deltaTime;

        // SARAH - PLAYER INPUT

        // Keyboard only or keyboard + mouse: PlayerInput turns the keys and the mouse into actions.
        _input.Read(
            KeyboardState,
            MouseState,
            ClientSize,
            _orbitCamera,
            _player.Position,
            _projectiles.ShootingHeight,
            _enemySpawner.Enemies,
            deltaTime
        );

        // SARAH - PLAYER MOVEMENT

        _player.Update(
            _input,
            deltaTime,
            _arenaBounds,
            _crystal.Position,
            _crystal.Radius
        );

        // =============================================
        // SARAH - PROJECTILES
        // =============================================

        // Prevent shooting while the player is frozen
        // or knocked out.
        // Existing projectiles continue moving.

        _projectiles.Update(
            _input.IsShooting && _player.CanAct,
            deltaTime,
            _player,
            _arenaBounds
        );

        // ONS - ENEMY WAVES

        // Manage the current wave.
        _enemyWaveManager.Update(deltaTime);

        // =============================================
        // ONS - ENEMY MOVEMENT
        // =============================================

        // Crystal Golems target the crystal.
        // Shadow Runners target the player.

        _enemySpawner.Update(
            deltaTime,
            _crystal.Position,
            _crystal.Radius,
            _player.Position,
            _player.Radius
        );

        // ONS - PROJECTILE COLLISIONS

        _collisionSystem.CheckProjectileEnemyCollisions(
            _enemySpawner.Enemies,
            _projectiles.Projectiles
        );

        // ONS - CRYSTAL COLLISIONS

        _collisionSystem.CheckEnemyCrystalCollisions(
            _enemySpawner.Enemies,
            _crystal,
            deltaTime
        );

        // SARAH - SWORD COLLISIONS

        _collisionSystem.CheckSwordEnemyCollisions(
            _player,
            _enemySpawner.Enemies
        );

        // =============================================
        // ENEMY - PLAYER COLLISIONS
        // =============================================

        // Crystal Golems damage the player normally.
        // Shadow Runners damage and freeze the player.

        _collisionSystem.CheckEnemyPlayerCollisions(
            _enemySpawner.Enemies,
            _player
        );

        // SARAH - SCORE (before the defeated enemies are removed)

        CountDefeatedEnemies();

        // Remove defeated enemies.
        _enemySpawner.RemoveDeadEnemies();

        // SARAH - CAMERA

        if (_player.WasHitThisFrame)
        {
            _orbitCamera.Shake(0.35f);
        }

        UpdateCamera(deltaTime);

        // MANUELA - GAME STATE

        _gameState.Update(
            _crystal,
            allWavesCompleted:
                _enemyWaveManager.AllWavesCompleted
        );

        // SARAH - END OF THE GAME OR END OF A WAVE
        if (_gameState.Status == GameStatus.Defeat)
        {
            ShowScreen(GameScreen.Defeat);
        }
        else if (_gameState.Status == GameStatus.Victory)
        {
            _score += (int)_crystal.Health * 10;

            ShowScreen(GameScreen.Victory);
        }
        else if (_enemyWaveManager.IsCurrentWaveCleared)
        {
            _score +=
                100 * _enemyWaveManager.CurrentWave;

            OfferUpgrades();
        }
    }

    // =============================================
    // SCORE
    // =============================================

    // Every newly defeated enemy gives points; later waves give more.
    private void CountDefeatedEnemies()
    {
        foreach (Enemy enemy in _enemySpawner.Enemies)
        {
            if (enemy.IsAlive)
                continue;

            // Add returns false if the enemy
            // has already been counted.

            if (!_countedDeadEnemies.Add(enemy))
                continue;

            _kills++;

            _score +=
                10 *
                Math.Max(
                    1,
                    _enemyWaveManager.CurrentWave
                ) *
                (enemy.IsBoss ? 5 : 1);
        }
    }

    // =============================================
    // SARAH - UPGRADES
    // =============================================

    private UpgradeTargets CurrentUpgradeTargets =>
        new(
            _player,
            _projectiles,
            _crystal
        );

    private void OfferUpgrades()
    {
        _upgradeChoices = UpgradeCatalog.PickThree(
            CurrentUpgradeTargets,
            _random
        );

        _selectedUpgrade = 0;

        if (_upgradeChoices.Length == 0)
        {
            _enemyWaveManager.StartNextWaveNow();

            return;
        }

        ShowScreen(GameScreen.ChoosingUpgrade);
    }

    private void UpdateUpgradeChoice(float deltaTime)
    {
        // keyboard: 1, 2, 3 choose directly; left / right + Enter
        int count = _upgradeChoices.Length;

        for (int i = 0; i < count; i++)
        {
            if (
                KeyboardState.IsKeyPressed(Keys.D1 + i) ||
                KeyboardState.IsKeyPressed(Keys.KeyPad1 + i)
            )
            {
                ChooseUpgrade(i);

                return;
            }
        }

        if (
            KeyboardState.IsKeyPressed(Keys.Left) ||
            KeyboardState.IsKeyPressed(Keys.A)
        )
        {
            _selectedUpgrade =
                (_selectedUpgrade + count - 1) % count;
        }

        if (
            KeyboardState.IsKeyPressed(Keys.Right) ||
            KeyboardState.IsKeyPressed(Keys.D)
        )
        {
            _selectedUpgrade =
                (_selectedUpgrade + 1) % count;
        }

        // A short delay, so that Enter (sword) or a click held during the fight does not choose by accident.
        bool canConfirm = _screenTime > 0.4f;

        if (
            canConfirm &&
            (
                KeyboardState.IsKeyPressed(Keys.Enter) ||
                KeyboardState.IsKeyPressed(Keys.KeyPadEnter)
            )
        )
        {
            ChooseUpgrade(_selectedUpgrade);

            return;
        }

        // mouse: hovering selects a card, clicking chooses it
        UiRect[] cards =
            _gameUi.GetUpgradeCardRects(count);

        for (int i = 0; i < count; i++)
        {
            if (!cards[i].Contains(MouseState.Position))
            {
                continue;
            }

            if (MouseState.Delta.LengthSquared > 0.0f)
            {
                _selectedUpgrade = i;
            }

            if (
                canConfirm &&
                MouseState.IsButtonPressed(MouseButton.Left)
            )
            {
                ChooseUpgrade(i);

                return;
            }
        }

        UpdateCamera(deltaTime);
    }

    private void ChooseUpgrade(int index)
    {
        Upgrade upgrade = _upgradeChoices[index];

        upgrade.Apply(CurrentUpgradeTargets);

        Console.WriteLine(
            $"Upgrade chosen: {upgrade.Title}"
        );

        _enemyWaveManager.StartNextWaveNow();

        _waveTime = 0.0f;

        ShowScreen(GameScreen.Playing);
    }

    // =============================================
    // SARAH - CAMERA
    // =============================================

    private void UpdateCamera(float deltaTime)
    {
        _orbitCamera.Update(
            deltaTime,
            KeyboardState,
            MouseState,
            _player.Position
        );
    }

    // =============================================
    // RENDER
    // =============================================

    protected override void Render()
    {
        _renderer.Clear();

        // MANUELA - ARENA

        foreach (var arenaObject in _arenaObjects)
        {
            _renderer.Draw(
                arenaObject.Mesh,
                arenaObject.Material,
                arenaObject.Model,
                _camera
            );
        }

        // FOREST: only the sectors that touch the camera frustum are drawn (lecture 6)
        _forest.Draw(
            _renderer,
            _camera,
            ClientSize.X / (float)Math.Max(1, ClientSize.Y)
        );

        // BANNERS (scene graph, lecture 8)
        _banners.Draw(_renderer, _camera);

        // CRYSTAL (reflection mapping, or wave distortion when it is nearly destroyed)
        _crystalVisuals.Draw(
            _renderer,
            _camera,
            _crystal,
            _crystal.HealthPercentage
        );

        // SARAH - PLAYER

        _player.Draw(
            _renderer,
            _camera
        );

        // =============================================
        // SHADOW RUNNER FREEZE EFFECT
        // =============================================

        // Display ice crystals around the frozen player.

        _freezeEffect.Draw(
            _renderer,
            _camera,
            _player
        );

        // SARAH - PROJECTILES

        _projectiles.Draw(
            _renderer,
            _camera
        );

        // ONS - ENEMIES

        _enemySpawner.Draw(
            _renderer,
            _camera
        );

        // TRANSPARENT EFFECTS: always after all the opaque objects (lecture 8)
        _effects.Draw(
            _renderer,
            _camera,
            _crystal.Position,
            _crystal.HealthPercentage
        );

        bool inGame =
            _screen is
                GameScreen.Playing or
                GameScreen.Paused or
                GameScreen.ChoosingUpgrade;

        // MANUELA - CRYSTAL HEALTH BAR (during the game only)

        if (inGame)
        {
            _crystalHealthBar.Draw(
                _crystal.HealthPercentage
            );
        }

        // SARAH - INTERFACE

        _uiRenderer.Begin(ClientSize);

        if (inGame)
        {
            _gameUi.DrawHud(
                CurrentHudInfo()
            );
        }

        if (_showDebugOverlay)
        {
            DrawDebugOverlay();
        }

        _frameCount++;

        if (_screen == GameScreen.Playing)
        {
            _gameUi.DrawWaveStart(
                _enemyWaveManager.CurrentWave,
                _waveTime,
                _input.Mode == PlayerInput.AimMode.Mouse
            );
        }

        switch (_screen)
        {
            case GameScreen.MainMenu:

                _gameUi.DrawMainMenu(_screenTime);

                break;

            case GameScreen.Paused:

                _gameUi.DrawPause();

                break;

            case GameScreen.ChoosingUpgrade:

                _gameUi.DrawUpgradeChoice(
                    _enemyWaveManager.CurrentWave,
                    _upgradeChoices,
                    _selectedUpgrade
                );

                break;

            case GameScreen.Victory:

            case GameScreen.Defeat:

                _gameUi.DrawEndScreen(
                    _screen == GameScreen.Victory,
                    _score,
                    _enemyWaveManager.CurrentWave,
                    _enemyWaveManager.TotalWaveCount,
                    _kills
                );

                break;
        }

        _uiRenderer.End();
    }

    // SCENERY AND EFFECTS
    private void UpdateScenery(float deltaTime)
    {
        _sceneTime += deltaTime;

        _banners.Update(_sceneTime);
        _crystalVisuals.Update(deltaTime);
        _effects.Update(deltaTime);

        if (KeyboardState.IsKeyPressed(Keys.F3))
        {
            _showDebugOverlay = !_showDebugOverlay;
        }

        if (KeyboardState.IsKeyPressed(Keys.F4))
        {
            _forest.CullingEnabled = !_forest.CullingEnabled;
        }

        // frame rate, measured over half a second
        _fpsTimer += deltaTime;

        if (_fpsTimer >= 0.5f)
        {
            _fps = _frameCount / _fpsTimer;
            _frameCount = 0;
            _fpsTimer = 0.0f;
        }
    }

    private void DrawDebugOverlay()
    {
        const float size = 3.0f;
        var color = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);

        _uiRenderer.TextWithShadow($"FPS {_fps:0}", 16.0f, 250.0f, size, color);

        _uiRenderer.TextWithShadow(
            $"FOREST {_forest.VisibleCount}/{_forest.PartCount} SECTORS DRAWN",
            16.0f,
            280.0f,
            size,
            color
        );

        _uiRenderer.TextWithShadow(
            $"CULLING {(_forest.CullingEnabled ? "ON" : "OFF")} (F4)",
            16.0f,
            310.0f,
            size,
            color
        );
    }

    // Loads one forest sector and remembers its bounding sphere for frustum culling.
    private void LoadForestSector(string fileName, Material material)
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Arena",
            fileName
        );

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Arena object not found: {fileName}",
                path
            );
        }

        var data = ObjLoader.Load(path);
        var (center, radius) = CulledScenery.BoundingSphere(data);

        _forest.Add(
            Keep(new Mesh(data)),
            material,
            center,
            radius
        );
    }

    // =============================================
    // HUD
    // =============================================

    private HudInfo CurrentHudInfo()
    {
        int alive = 0;

        foreach (Enemy enemy in _enemySpawner.Enemies)
        {
            if (enemy.IsAlive)
            {
                alive++;
            }
        }

        return new HudInfo(
            _player.Health,
            _player.MaxHealth,
            _player.IsKnockedOut,
            _player.DashCharge,
            _enemyWaveManager.CurrentWave,
            _enemyWaveManager.TotalWaveCount,
            _score,
            alive,
            _input.Mode == PlayerInput.AimMode.Mouse
        );
    }

    // =============================================
    // SHUTDOWN
    // =============================================

    protected override void Shutdown()
    {
        _enemySpawner?.Dispose();

        // The freeze effect is already registered
        // in _resources through Keep().
        // It will be disposed automatically.

        foreach (IDisposable resource in _resources)
        {
            resource.Dispose();
        }

        _crystalHealthBar.Dispose();

        _uiRenderer.Dispose();

        _renderer.Dispose();
    }

    // =============================================
    // SARAH - HELPERS
    // =============================================

    private Mesh LoadKnightPart(string fileName)
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Knight",
            fileName
        );

        return Keep(
            new Mesh(
                ObjLoader.Load(path)
            )
        );
    }

    // TEXTURES
    private static Texture LoadTexture(string fileName)
    {
        string texturePath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            fileName
        );

        if (!File.Exists(texturePath))
        {
            throw new FileNotFoundException(
                $"Texture not found: {fileName}",
                texturePath
            );
        }

        return Texture.FromFile(texturePath);
    }

    // RESOURCE MANAGEMENT
    private T Keep<T>(T resource)
        where T : IDisposable
    {
        _resources.Add(resource);

        return resource;
    }
}
