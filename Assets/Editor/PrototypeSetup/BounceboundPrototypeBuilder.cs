using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bouncebound.Gameplay;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bouncebound.EditorSetup
{
    /// <summary>
    /// Automated Editor initializer & builder for "Level_01_Main.unity" and "Prototype_Mechanics_Test.unity" ("Bouncebound"):
    /// 1. Registers Tags ("Pogo", "Hazard", "Enemy") and Layers ("Ground", "PogoObject", "Hazard", "Enemy").
    /// 2. Builds reusable prefabs: Player.prefab, PogoShard.prefab, Checkpoint.prefab,
    ///    GroundChargerEnemy.prefab, GroundShooterEnemy.prefab, and AirSwooperEnemy.prefab.
    /// 3. Builds the 5-Bar Flat-Color Health HUD (Screen Space - Overlay Canvas) in the top-left corner.
    /// 4. Constructs the 4-Area progressive level (5-10 min gameplay):
    ///    - Area 1: Open Field (Entry & Combat Sandbox)
    ///    - Area 2: Shattered Ruins (Platforming & Chasing)
    ///    - Area 3: Crystal Chasm (Pogo & Dash Combo)
    ///    - Area 4: Spire Ascent & Goal (Monolith Portal)
    /// </summary>
    [InitializeOnLoad]
    public static class BounceboundPrototypeBuilder
    {
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string TutorialScenePath = "Assets/Scenes/Tutorial_Level.unity";
        public const string MainLevelScenePath = "Assets/Scenes/Level_01_Main.unity";
        public const string ScenePath = "Assets/Scenes/Prototype_Mechanics_Test.unity";

        public const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        public const string PogoShardPrefabPath = "Assets/Prefabs/PogoShard.prefab";
        public const string CheckpointPrefabPath = "Assets/Prefabs/Checkpoint.prefab";
        public const string ChargerEnemyPrefabPath = "Assets/Prefabs/GroundChargerEnemy.prefab";
        public const string ShooterEnemyPrefabPath = "Assets/Prefabs/GroundShooterEnemy.prefab";
        public const string SwooperEnemyPrefabPath = "Assets/Prefabs/AirSwooperEnemy.prefab";

        public const string FlatSquareSpritePath = "Assets/Sprites/Primitives/FlatSquare_1x1.png";
        public const string MainMenuLogoPath = "Assets/Sprites/UI/BounceBound_Logo.png";
        public const string CustomUIFontPath = "Assets/Fonts/Runavess Demo.otf";
        public const string ZeroFrictionMatPath = "Assets/Physics/PlayerZeroFriction2D.physicsMaterial2D";
        public const string ParticleMatPath = "Assets/Materials/FlatSquareParticle.mat";

        private const string VersionStampPath = "ProjectSettings/BounceboundPrototypeStamp.txt";
        private const string CurrentVersion = "v19-tutorial-level-and-modal";
        private const string ReportPath = "Temp/BounceboundPrototypeReport.json";
        public const string ReleaseExecutablePath = "BUILD/playable_build/Bounce Bound.exe";
        public const string WebGLBuildFolderPath = "BUILD/webgl_build";

        // Flat Color Palette
        private static readonly Color CameraSlateDark = new Color32(0x1E, 0x1E, 0x2E, 0xFF);   // #1E1E2E
        private static readonly Color GroundMutedSlate = new Color32(0x33, 0x41, 0x55, 0xFF);  // #334155
        private static readonly Color PogoElectricCyan = new Color32(0x00, 0xF0, 0xFF, 0xFF);  // #00F0FF
        private static readonly Color HazardCrimson = new Color32(0xEF, 0x44, 0x44, 0xFF);     // #EF4444
        private static readonly Color PlayerTangerine = new Color32(0xFF, 0x6B, 0x4A, 0xFF);   // #FF6B4A
        private static readonly Color ChargerRose = new Color32(0xEC, 0x48, 0x99, 0xFF);       // #EC4899
        private static readonly Color ShooterViolet = new Color32(0xA8, 0x55, 0xF7, 0xFF);     // #A855F7
        private static readonly Color SwooperAmber = new Color32(0xF5, 0x9E, 0x0B, 0xFF);      // #F59E0B

        static BounceboundPrototypeBuilder()
        {
            EditorApplication.delayCall += TryAutoBuildOnce;
        }

        private static void TryAutoBuildOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoBuildOnce;
                return;
            }

            string stamp = File.Exists(VersionStampPath) ? File.ReadAllText(VersionStampPath).Trim() : string.Empty;
            bool menuSceneExists = File.Exists(MainMenuScenePath);
            bool tutorialSceneExists = File.Exists(TutorialScenePath);
            bool mainSceneExists = File.Exists(MainLevelScenePath);
            bool protoSceneExists = File.Exists(ScenePath);
            bool prefabExists = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) != null;

            if (stamp == CurrentVersion && menuSceneExists && tutorialSceneExists && mainSceneExists && protoSceneExists && prefabExists)
            {
                return;
            }

            BuildAndOpenPrototypeScene();
        }

        [MenuItem("Tools/Bouncebound Prototype/Build & Open Level_01_Main & Prototype Scene")]
        public static void BuildAndOpenPrototypeScene()
        {
            try
            {
                if (SceneManager.GetActiveScene().isDirty && !string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                {
                    EditorSceneManager.SaveOpenScenes();
                }

                // 1. Auto-configure App Identity, Tags & Layers
                PlayerSettings.companyName = "Bouncebound Studio";
                PlayerSettings.productName = "Bounce Bound";
                EnsureTagsAndLayers(
                    requiredTags: new[] { "Pogo", "Hazard", "Enemy" },
                    requiredLayers: new[] { "Ground", "PogoObject", "Hazard", "Enemy" });

                int groundLayer = LayerMask.NameToLayer("Ground");
                if (groundLayer < 0) groundLayer = 6;
                int pogoLayer = LayerMask.NameToLayer("PogoObject");
                if (pogoLayer < 0) pogoLayer = 7;
                int hazardLayer = LayerMask.NameToLayer("Hazard");
                if (hazardLayer < 0) hazardLayer = 8;
                int enemyLayer = LayerMask.NameToLayer("Enemy");
                if (enemyLayer < 0) enemyLayer = 9;

                // 2. Create supporting primitive sprite, physics material, and particle material
                Sprite flatSquareSprite = EnsureFlatSquareSprite();
                PhysicsMaterial2D zeroFrictionMaterial = EnsureZeroFrictionPhysicsMaterial();
                Material particleMaterial = EnsureFlatParticleMaterial(flatSquareSprite);

                // 3. Build modular Prefabs (Player, PogoShard, Checkpoint, 3 Enemies)
                EnsureFolderExists("Assets/Prefabs");
                Sprite[] pogoShardIdleSprites = PlayerSpriteSheetSlicer.SlicePogoShardIdle(out Texture2D pogoShardIdleTex);
                Sprite[] chargerSprites = PlayerSpriteSheetSlicer.SliceEnemySheet(EnemySpriteAnimator.EnemyKind.GroundCharger, out Texture2D chargerTex);
                Sprite[] shooterSprites = PlayerSpriteSheetSlicer.SliceEnemySheet(EnemySpriteAnimator.EnemyKind.GroundShooter, out Texture2D shooterTex);
                Sprite[] swooperSprites = PlayerSpriteSheetSlicer.SliceEnemySheet(EnemySpriteAnimator.EnemyKind.AirSwooper, out Texture2D swooperTex);

                GameObject playerPrefab = CreateOrUpdatePlayerPrefab(
                    flatSquareSprite,
                    zeroFrictionMaterial,
                    particleMaterial,
                    groundLayer,
                    pogoLayer,
                    hazardLayer,
                    enemyLayer);

                CreateOrUpdatePogoShardPrefab(flatSquareSprite, pogoLayer, pogoShardIdleSprites, pogoShardIdleTex);
                CreateOrUpdateCheckpointPrefab(flatSquareSprite);
                CreateOrUpdateEnemyPrefabs(
                    flatSquareSprite,
                    zeroFrictionMaterial,
                    groundLayer,
                    enemyLayer,
                    chargerSprites, chargerTex,
                    shooterSprites, shooterTex,
                    swooperSprites, swooperTex);

                // 4. Construct full 4-Area progressive level scene
                EnsureFolderExists("Assets/Scenes");
                Font uiFont = LoadCustomUIFont();
                Sprite[] uiButtons = PlayerSpriteSheetSlicer.SliceUIButtons();
                Sprite uiPausePanel = PlayerSpriteSheetSlicer.SliceUIPausePanel();
                Sprite uiPauseIcon = PlayerSpriteSheetSlicer.SliceUIPauseIcon();

                Scene levelScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                Camera mainCam = CreateMainCamera(out CameraFollow2D cameraFollow);
                CreateGlobalLight2D();
                ParkourTilemapSetup.ParkourTilesetAndLevelBuilder.BuildParallaxBackgroundInActiveScene(new Vector2(-11.0f, 0.75f));
                CreateAmbientBgmObject(isGameplayTrack: true, volume: 0.15f);
                GameJuice juice = CreateGameJuiceManager(particleMaterial);
                HealthUI healthUI = CreateHealthHudCanvas(uiFont, uiButtons, uiPausePanel, uiPauseIcon);
                CreateArea1OnboardingHints(uiFont, flatSquareSprite);

                GameObject playerInstance = PrefabUtility.InstantiatePrefab(playerPrefab) as GameObject;
                if (playerInstance != null)
                {
                    playerInstance.name = "Player";
                    playerInstance.transform.position = new Vector3(-11.0f, -0.5f, 0f);
                    var controller = playerInstance.GetComponent<PlayerController2D>();
                    if (controller != null)
                    {
                        var so = new SerializedObject(controller);
                        so.FindProperty("cameraFollow").objectReferenceValue = cameraFollow;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }

                    if (playerInstance.TryGetComponent(out PlayerHealth playerHealth))
                    {
                        playerHealth.SetHealthUI(healthUI);
                    }

                    cameraFollow.Target = playerInstance.transform;
                }

                BuildFourAreaProgressiveLevel(
                    flatSquareSprite,
                    zeroFrictionMaterial,
                    pogoShardIdleSprites,
                    pogoShardIdleTex,
                    chargerSprites, chargerTex,
                    shooterSprites, shooterTex,
                    swooperSprites, swooperTex,
                    groundLayer,
                    pogoLayer,
                    hazardLayer,
                    enemyLayer,
                    out int groundCount,
                    out int pogoCount,
                    out int hazardCount,
                    out int enemyCount,
                    out int checkpointCount);

                EditorSceneManager.MarkSceneDirty(levelScene);
                // Save to BOTH Level_01_Main.unity and Prototype_Mechanics_Test.unity so both scenes have the full 4-Area level
                EditorSceneManager.SaveScene(levelScene, MainLevelScenePath);
                EditorSceneManager.SaveScene(levelScene, ScenePath);

                // 5. Build Tutorial_Level.unity & MainMenu.unity, then lock Build Settings to [0] MainMenu, [1] Tutorial_Level, [2] Level_01_Main
                BuildAndSaveTutorialScene(
                    playerPrefab,
                    flatSquareSprite,
                    zeroFrictionMaterial,
                    particleMaterial,
                    uiFont,
                    uiButtons,
                    uiPausePanel,
                    uiPauseIcon,
                    pogoShardIdleSprites,
                    pogoShardIdleTex,
                    chargerSprites, chargerTex,
                    swooperSprites, swooperTex,
                    groundLayer,
                    pogoLayer,
                    hazardLayer,
                    enemyLayer);

                BuildAndSaveMainMenuScene(flatSquareSprite, uiFont, uiButtons, uiPausePanel);
                ConfigureReleaseBuildSettings();
                PlayerSpriteSheetSlicer.EnsureAllProjectSpritesNonReadable();

                // Re-open Level_01_Main so the designer stays in Level 1 in the Editor
                EditorSceneManager.OpenScene(MainLevelScenePath, OpenSceneMode.Single);
                playerInstance = GameObject.Find("Player");

                File.WriteAllText(VersionStampPath, CurrentVersion);
                AssetDatabase.SaveAssets();

                if (playerInstance != null)
                {
                    Selection.activeGameObject = playerInstance;
                }

                WriteVerificationReport(
                    groundLayer,
                    pogoLayer,
                    hazardLayer,
                    groundCount,
                    pogoCount,
                    hazardCount,
                    mainCam,
                    playerInstance,
                    juice != null);

                Debug.Log(
                    $"[BounceboundPrototype] Built '{MainLevelScenePath}' & '{ScenePath}'! " +
                    $"Platforms={groundCount}, PogoShards={pogoCount}, Enemies={enemyCount}, Checkpoints={checkpointCount}, Hazards={hazardCount}.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BounceboundPrototype] Failed to build level scene: {ex}");
                throw;
            }
        }

        private static void EnsureTagsAndLayers(string[] requiredTags, string[] requiredLayers)
        {
            UnityEngine.Object tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (tagManagerAsset == null)
            {
                return;
            }

            var so = new SerializedObject(tagManagerAsset);
            bool modified = false;

            SerializedProperty tagsProp = so.FindProperty("tags");
            if (tagsProp != null && tagsProp.isArray)
            {
                var existingTags = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    existingTags.Add(tagsProp.GetArrayElementAtIndex(i).stringValue);
                }

                foreach (string tag in requiredTags)
                {
                    if (!existingTags.Contains(tag))
                    {
                        int idx = tagsProp.arraySize;
                        tagsProp.InsertArrayElementAtIndex(idx);
                        tagsProp.GetArrayElementAtIndex(idx).stringValue = tag;
                        existingTags.Add(tag);
                        modified = true;
                    }
                }
            }

            SerializedProperty layersProp = so.FindProperty("layers");
            if (layersProp != null && layersProp.isArray)
            {
                var existingLayers = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < layersProp.arraySize; i++)
                {
                    string val = layersProp.GetArrayElementAtIndex(i).stringValue;
                    if (!string.IsNullOrEmpty(val))
                    {
                        existingLayers.Add(val);
                    }
                }

                foreach (string layerName in requiredLayers)
                {
                    if (existingLayers.Contains(layerName))
                    {
                        continue;
                    }

                    for (int slot = 6; slot < layersProp.arraySize; slot++)
                    {
                        SerializedProperty slotProp = layersProp.GetArrayElementAtIndex(slot);
                        if (string.IsNullOrEmpty(slotProp.stringValue))
                        {
                            slotProp.stringValue = layerName;
                            existingLayers.Add(layerName);
                            modified = true;
                            break;
                        }
                    }
                }
            }

            if (modified)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static Sprite EnsureFlatSquareSprite()
        {
            EnsureFolderExists("Assets/Sprites/Primitives");

            const int size = 64;
            Texture2D existingTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FlatSquareSpritePath);
            if (!File.Exists(FlatSquareSpritePath) || existingTex == null || existingTex.width != size || existingTex.height != size)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color32[] pixels = Enumerable.Repeat(new Color32(255, 255, 255, 255), size * size).ToArray();
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                File.WriteAllBytes(FlatSquareSpritePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }

            AssetDatabase.ImportAsset(FlatSquareSpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(FlatSquareSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 64f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(FlatSquareSpritePath);
        }

        private static PhysicsMaterial2D EnsureZeroFrictionPhysicsMaterial()
        {
            EnsureFolderExists("Assets/Physics");

            PhysicsMaterial2D mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(ZeroFrictionMatPath);
            if (mat == null)
            {
                mat = new PhysicsMaterial2D("PlayerZeroFriction2D")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                AssetDatabase.CreateAsset(mat, ZeroFrictionMatPath);
            }
            else
            {
                mat.friction = 0f;
                mat.bounciness = 0f;
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static Material EnsureFlatParticleMaterial(Sprite flatSquareSprite)
        {
            EnsureFolderExists("Assets/Materials");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ParticleMatPath);
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                if (flatSquareSprite != null)
                {
                    mat.mainTexture = flatSquareSprite.texture;
                }

                AssetDatabase.CreateAsset(mat, ParticleMatPath);
            }
            else
            {
                if (shader != null) mat.shader = shader;
                if (flatSquareSprite != null) mat.mainTexture = flatSquareSprite.texture;
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static GameObject CreateOrUpdatePlayerPrefab(
            Sprite squareSprite,
            PhysicsMaterial2D zeroFrictionMat,
            Material particleMat,
            int groundLayer,
            int pogoLayer,
            int hazardLayer,
            int enemyLayer)
        {
            var playerRoot = new GameObject("Player")
            {
                tag = "Player",
                layer = 0
            };

            try
            {
                var sr = playerRoot.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = PlayerTangerine;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 5;

                var rb = playerRoot.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;

                var col = playerRoot.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.8f, 0.95f);
                col.offset = Vector2.zero;
                col.sharedMaterial = zeroFrictionMat;

                var audioSource = playerRoot.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;

                var particleChild = new GameObject("PogoHitParticles_Template");
                particleChild.transform.SetParent(playerRoot.transform, false);
                particleChild.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                ParticleSystem ps = particleChild.AddComponent<ParticleSystem>();
                GameJuice.ConfigurePogoBurstParticleSystem(ps, playOnAwake: false);
                var psRenderer = particleChild.GetComponent<ParticleSystemRenderer>();
                if (psRenderer != null && particleMat != null)
                {
                    psRenderer.sharedMaterial = particleMat;
                }
                particleChild.SetActive(false);

                var slashChild = new GameObject("DownSlashVisual");
                slashChild.transform.SetParent(playerRoot.transform, false);
                slashChild.transform.localPosition = new Vector3(0f, -0.62f, 0f);
                slashChild.transform.localScale = new Vector3(1.2f, 0.55f, 1f);
                var slashSr = slashChild.AddComponent<SpriteRenderer>();
                slashSr.sprite = squareSprite;
                slashSr.color = new Color32(0xA5, 0xF3, 0xFC, 0xC8);
                slashSr.sortingLayerName = "Default";
                slashSr.sortingOrder = 6;
                slashSr.enabled = false;

                var spriteAnimator = playerRoot.AddComponent<PlayerSpriteAnimator>();
                PlayerSpriteSheetSlicer.SliceAllAndConfigureAnimator(spriteAnimator);
                if (spriteAnimator.HasValidSprites)
                {
                    sr.color = Color.white;
                }

                // Add PlayerController2D BEFORE PlayerCombat & PlayerHealth (which have [RequireComponent(typeof(PlayerController2D))])
                // so Unity never creates a second duplicate PlayerController2D on the same Player GameObject!
                var controller = playerRoot.GetComponent<PlayerController2D>();
                if (controller == null)
                {
                    controller = playerRoot.AddComponent<PlayerController2D>();
                }

                var combat = playerRoot.AddComponent<PlayerCombat>();
                combat.ConfigureEnemyLayer(1 << enemyLayer);

                playerRoot.AddComponent<PlayerHealth>();

                controller.ConfigureReferences(
                    groundMask: 1 << groundLayer,
                    pogoMask: 1 << pogoLayer,
                    hazardMask: 1 << hazardLayer,
                    source: audioSource,
                    pogoParticles: ps,
                    camFollow: null,
                    slashVisual: slashSr,
                    animator: spriteAnimator,
                    enemyMask: 1 << enemyLayer,
                    combat: combat);

                return PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerRoot);
            }
        }

        private static void CreateOrUpdatePogoShardPrefab(
            Sprite squareSprite,
            int pogoLayer,
            Sprite[] pogoShardIdleSprites,
            Texture2D pogoShardIdleTex)
        {
            var go = new GameObject("PogoShard")
            {
                layer = pogoLayer,
                tag = "Pogo"
            };

            try
            {
                go.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                bool hasCustomIdle = pogoShardIdleSprites != null && pogoShardIdleSprites.Length > 0 && pogoShardIdleSprites[0] != null;
                sr.sprite = hasCustomIdle ? pogoShardIdleSprites[0] : squareSprite;
                sr.color = hasCustomIdle ? Color.white : PogoElectricCyan;
                sr.sortingOrder = 2;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = false;

                var pogoTarget = go.AddComponent<PogoTarget>();
                pogoTarget.ConfigureIdleSprites(pogoShardIdleSprites, pogoShardIdleTex);
                PrefabUtility.SaveAsPrefabAsset(go, PogoShardPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void CreateOrUpdateCheckpointPrefab(Sprite squareSprite)
        {
            var go = new GameObject("Checkpoint");
            try
            {
                go.transform.localScale = new Vector3(0.65f, 1.8f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = new Color32(0x64, 0x74, 0x8B, 0xFF);
                sr.sortingOrder = 1;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = true;

                go.AddComponent<Checkpoint>();
                PrefabUtility.SaveAsPrefabAsset(go, CheckpointPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void ConfigureEnemyVisualAndAnimator(
            GameObject go,
            SpriteRenderer sr,
            BoxCollider2D col,
            Vector2 colliderSize,
            Color fallbackColor,
            EnemySpriteAnimator.EnemyKind kind,
            Sprite[] sprites,
            Texture2D tex,
            Sprite squareSprite)
        {
            bool hasSprites = sprites != null && sprites.Length >= 9 && sprites[0] != null;
            if (hasSprites)
            {
                go.transform.localScale = Vector3.one;
                sr.sprite = sprites[0];
                sr.color = Color.white;
                col.size = colliderSize;
                var anim = go.AddComponent<EnemySpriteAnimator>();
                anim.Configure(kind, sprites, tex);
            }
            else
            {
                go.transform.localScale = new Vector3(colliderSize.x, colliderSize.y, 1f);
                sr.sprite = squareSprite;
                sr.color = fallbackColor;
                col.size = Vector2.one;
            }
        }

        private static void CreateOrUpdateEnemyPrefabs(
            Sprite squareSprite,
            PhysicsMaterial2D zeroFrictionMat,
            int groundLayer,
            int enemyLayer,
            Sprite[] chargerSprites, Texture2D chargerTex,
            Sprite[] shooterSprites, Texture2D shooterTex,
            Sprite[] swooperSprites, Texture2D swooperTex)
        {
            // 1. GroundChargerEnemy
            var charger = new GameObject("GroundChargerEnemy") { layer = enemyLayer, tag = "Enemy" };
            try
            {
                var sr = charger.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = charger.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;
                rb.sharedMaterial = zeroFrictionMat;

                var col = charger.AddComponent<BoxCollider2D>();
                col.sharedMaterial = zeroFrictionMat;

                ConfigureEnemyVisualAndAnimator(
                    charger, sr, col, new Vector2(0.90f, 0.85f), ChargerRose,
                    EnemySpriteAnimator.EnemyKind.GroundCharger, chargerSprites, chargerTex, squareSprite);

                charger.AddComponent<GroundChargerEnemy>();
                PrefabUtility.SaveAsPrefabAsset(charger, ChargerEnemyPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(charger);
            }

            // 2. GroundShooterEnemy
            var shooter = new GameObject("GroundShooterEnemy") { layer = enemyLayer, tag = "Enemy" };
            try
            {
                var sr = shooter.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = shooter.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;
                rb.sharedMaterial = zeroFrictionMat;

                var col = shooter.AddComponent<BoxCollider2D>();
                col.sharedMaterial = zeroFrictionMat;

                ConfigureEnemyVisualAndAnimator(
                    shooter, sr, col, new Vector2(0.85f, 0.95f), ShooterViolet,
                    EnemySpriteAnimator.EnemyKind.GroundShooter, shooterSprites, shooterTex, squareSprite);

                shooter.AddComponent<GroundShooterEnemy>();
                PrefabUtility.SaveAsPrefabAsset(shooter, ShooterEnemyPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(shooter);
            }

            // 3. AirSwooperEnemy
            var swooper = new GameObject("AirSwooperEnemy") { layer = enemyLayer, tag = "Enemy" };
            try
            {
                var sr = swooper.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = swooper.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                var col = swooper.AddComponent<BoxCollider2D>();
                col.isTrigger = true;

                ConfigureEnemyVisualAndAnimator(
                    swooper, sr, col, new Vector2(0.80f, 0.70f), SwooperAmber,
                    EnemySpriteAnimator.EnemyKind.AirSwooper, swooperSprites, swooperTex, squareSprite);

                swooper.AddComponent<AirSwooperEnemy>();
                PrefabUtility.SaveAsPrefabAsset(swooper, SwooperEnemyPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(swooper);
            }
        }

        private static HealthUI CreateHealthHudCanvas(
            Font uiFont,
            Sprite[] uiButtons,
            Sprite uiPausePanel,
            Sprite uiPauseIcon,
            bool isTutorialMode = false)
        {
            var canvasGo = new GameObject("HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var healthUI = canvasGo.AddComponent<HealthUI>();
            healthUI.UpdateHealthBars(5, 5);

            Sprite emeraldBtn = (uiButtons != null && uiButtons.Length >= 1) ? uiButtons[0] : null;
            Sprite slateBtn = (uiButtons != null && uiButtons.Length >= 2) ? uiButtons[1] : null;
            Sprite crimsonBtn = (uiButtons != null && uiButtons.Length >= 3) ? uiButtons[2] : null;
            Sprite hoverBtn = (uiButtons != null && uiButtons.Length >= 4) ? uiButtons[3] : null;

            string victoryTitle = isTutorialMode ? "TUTORIAL COMPLETE" : "LEVEL COMPLETE";
            string victorySummary = isTutorialMode
                ? "ALL CORE MECHANICS MASTERED\nREADY FOR BOUNCE BOUND"
                : "MONOLITH PORTAL REACHED\nALL 4 AREAS CONQUERED";
            string primaryBtnText = isTutorialMode ? "START GAME" : "PLAY AGAIN";
            string primaryTargetScene = isTutorialMode ? "Level_01_Main" : string.Empty;

            GameObject victoryPanel = HealthUI.BuildVictoryPanelHierarchy(
                canvasGo.transform,
                uiFont,
                uiPausePanel,
                emeraldBtn,
                slateBtn,
                hoverBtn,
                out UnityEngine.UI.Button playAgainBtn,
                out UnityEngine.UI.Button mainMenuBtn,
                victoryTitle,
                victorySummary,
                primaryBtnText);
            healthUI.ConfigureVictoryPanel(victoryPanel, playAgainBtn, mainMenuBtn, primaryTargetScene);

            var pauseCtrl = canvasGo.AddComponent<Bouncebound.UI.PauseMenuController>();
            pauseCtrl.ConfigureUIFont(uiFont);
            if (uiButtons != null && uiButtons.Length >= 4)
            {
                pauseCtrl.ConfigureUISprites(uiPausePanel, uiPauseIcon, emeraldBtn, slateBtn, crimsonBtn, hoverBtn);
            }

            Bouncebound.UI.MainMenuController.EnsureEventSystemExists();
            return healthUI;
        }

        private static Camera CreateMainCamera(out CameraFollow2D cameraFollow)
        {
            var camGo = new GameObject("Main Camera")
            {
                tag = "MainCamera"
            };
            camGo.transform.position = new Vector3(-11.0f, 0.75f, -10f);

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.0f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CameraSlateDark;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;

            camGo.AddComponent<AudioListener>();

            var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = false;

            cameraFollow = camGo.AddComponent<CameraFollow2D>();
            return cam;
        }

        private static void CreateGlobalLight2D()
        {
            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.color = Color.white;
            light2D.intensity = 1.0f;
        }

        private static GameJuice CreateGameJuiceManager(Material particleMat)
        {
            var juiceGo = new GameObject("GameJuice");
            var juice = juiceGo.AddComponent<GameJuice>();
            if (particleMat != null)
            {
                var so = new SerializedObject(juice);
                so.FindProperty("flatParticleMaterial").objectReferenceValue = particleMat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return juice;
        }

        private static void BuildFourAreaProgressiveLevel(
            Sprite squareSprite,
            PhysicsMaterial2D zeroFrictionMat,
            Sprite[] pogoShardIdleSprites,
            Texture2D pogoShardIdleTex,
            Sprite[] chargerSprites, Texture2D chargerTex,
            Sprite[] shooterSprites, Texture2D shooterTex,
            Sprite[] swooperSprites, Texture2D swooperTex,
            int groundLayer,
            int pogoLayer,
            int hazardLayer,
            int enemyLayer,
            out int groundCount,
            out int pogoCount,
            out int hazardCount,
            out int enemyCount,
            out int checkpointCount)
        {
            var envRoot = new GameObject("Environment");

            var groundRoot = new GameObject("Ground_Platforms");
            groundRoot.transform.SetParent(envRoot.transform, false);

            var pogoRoot = new GameObject("Pogo_Shards");
            pogoRoot.transform.SetParent(envRoot.transform, false);

            var checkpointRoot = new GameObject("Checkpoints");
            checkpointRoot.transform.SetParent(envRoot.transform, false);

            var enemyRoot = new GameObject("Enemies");
            enemyRoot.transform.SetParent(envRoot.transform, false);

            var hazardRoot = new GameObject("Hazards");
            hazardRoot.transform.SetParent(envRoot.transform, false);

            int localGroundCount = 0;
            int localPogoCount = 0;
            int localHazardCount = 0;
            int localEnemyCount = 0;
            int localCheckpointCount = 0;

            void AddGround(string objName, Vector2 pos, Vector2 size)
            {
                var go = new GameObject(objName) { layer = groundLayer };
                go.transform.SetParent(groundRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = GroundMutedSlate;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 1;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = false;
                localGroundCount++;
            }

            void AddPogoShard(string objName, Vector2 pos)
            {
                var go = new GameObject(objName)
                {
                    layer = pogoLayer,
                    tag = "Pogo"
                };
                go.transform.SetParent(pogoRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                bool hasCustomIdle = pogoShardIdleSprites != null && pogoShardIdleSprites.Length > 0 && pogoShardIdleSprites[0] != null;
                sr.sprite = hasCustomIdle ? pogoShardIdleSprites[0] : squareSprite;
                sr.color = hasCustomIdle ? Color.white : PogoElectricCyan;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 2;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = false;

                var pogoTarget = go.AddComponent<PogoTarget>();
                pogoTarget.ConfigureIdleSprites(pogoShardIdleSprites, pogoShardIdleTex);
                localPogoCount++;
            }

            void AddCheckpoint(string objName, string title, Vector2 pos, bool isGoal = false)
            {
                var go = new GameObject(objName);
                go.transform.SetParent(checkpointRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = isGoal ? new Vector3(1.4f, 3.2f, 1f) : new Vector3(0.65f, 1.8f, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = isGoal ? new Color32(0xF5, 0x9E, 0x0B, 0xFF) : new Color32(0x64, 0x74, 0x8B, 0xFF);
                sr.sortingOrder = 1;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = true;

                var cp = go.AddComponent<Checkpoint>();
                var so = new SerializedObject(cp);
                so.FindProperty("areaTitle").stringValue = title;
                so.FindProperty("isGoalPortal").boolValue = isGoal;
                so.ApplyModifiedPropertiesWithoutUndo();
                localCheckpointCount++;
            }

            void AddChargerEnemy(string objName, Vector2 pos)
            {
                var go = new GameObject(objName) { layer = enemyLayer, tag = "Enemy" };
                go.transform.SetParent(enemyRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;
                rb.sharedMaterial = zeroFrictionMat;

                var col = go.AddComponent<BoxCollider2D>();
                col.sharedMaterial = zeroFrictionMat;

                ConfigureEnemyVisualAndAnimator(
                    go, sr, col, new Vector2(0.90f, 0.85f), ChargerRose,
                    EnemySpriteAnimator.EnemyKind.GroundCharger, chargerSprites, chargerTex, squareSprite);

                go.AddComponent<GroundChargerEnemy>();
                localEnemyCount++;
            }

            void AddShooterEnemy(string objName, Vector2 pos)
            {
                var go = new GameObject(objName) { layer = enemyLayer, tag = "Enemy" };
                go.transform.SetParent(enemyRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;
                rb.sharedMaterial = zeroFrictionMat;

                var col = go.AddComponent<BoxCollider2D>();
                col.sharedMaterial = zeroFrictionMat;

                ConfigureEnemyVisualAndAnimator(
                    go, sr, col, new Vector2(0.85f, 0.95f), ShooterViolet,
                    EnemySpriteAnimator.EnemyKind.GroundShooter, shooterSprites, shooterTex, squareSprite);

                go.AddComponent<GroundShooterEnemy>();
                localEnemyCount++;
            }

            void AddAirSwooperEnemy(string objName, Vector2 pos, float roamRadius = 8.5f)
            {
                var go = new GameObject(objName) { layer = enemyLayer, tag = "Enemy" };
                go.transform.SetParent(enemyRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;

                ConfigureEnemyVisualAndAnimator(
                    go, sr, col, new Vector2(0.80f, 0.70f), SwooperAmber,
                    EnemySpriteAnimator.EnemyKind.AirSwooper, swooperSprites, swooperTex, squareSprite);

                var swooper = go.AddComponent<AirSwooperEnemy>();
                swooper.SetHomePosition(pos, roamRadius);
                localEnemyCount++;
            }

            void AddHazard(string objName, Vector2 pos, Vector2 size)
            {
                var go = new GameObject(objName)
                {
                    layer = hazardLayer,
                    tag = "Hazard"
                };
                go.transform.SetParent(hazardRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = HazardCrimson;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 0;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = true;
                localHazardCount++;
            }

            // =========================================================================
            // AREA 1 — OPEN FIELD (Entry & Combat Sandbox, x = -16 .. 56)
            // =========================================================================
            AddGround("Ground_BoundaryLeft", new Vector2(-16.5f, 4.0f), new Vector2(1.0f, 16.0f));
            AddGround("A1_Field_01_EntryPlain_18x1", new Vector2(-7.0f, -2.0f), new Vector2(18.0f, 1.0f));
            AddCheckpoint("Checkpoint_01_OpenField", "Area 1 - Open Field", new Vector2(-12.5f, -0.6f));

            // Stepped combat sandbox & practice terraces
            AddGround("A1_Field_02_UpperTerrace_8x1", new Vector2(2.0f, 1.2f), new Vector2(8.0f, 1.0f));
            AddGround("A1_Field_03_WideArena_22x1", new Vector2(16.0f, -2.0f), new Vector2(22.0f, 1.0f));
            AddGround("A1_Field_04_HighWatch_8x1", new Vector2(18.0f, 2.4f), new Vector2(8.0f, 1.0f));
            AddGround("A1_Field_05_EastPlain_16x1", new Vector2(39.0f, -1.0f), new Vector2(16.0f, 1.0f));
            AddGround("A1_Field_06_SuperPogoGate_6x1", new Vector2(52.5f, 7.6f), new Vector2(6.0f, 1.0f));

            // Area 1 Enemies & Pogo Shards
            AddChargerEnemy("A1_Enemy_Charger_01", new Vector2(11.0f, -0.8f));
            AddChargerEnemy("A1_Enemy_Charger_02", new Vector2(21.5f, -0.8f));
            AddShooterEnemy("A1_Enemy_Shooter_01", new Vector2(18.5f, 3.6f));
            AddChargerEnemy("A1_Enemy_Charger_03", new Vector2(38.0f, 0.2f));
            AddShooterEnemy("A1_Enemy_Shooter_02", new Vector2(44.5f, 0.2f));

            // Down-Dash Pogo + Double Jump Gate out of Area 1 into Area 2
            AddPogoShard("A1_Pogo_Warmup_01", new Vector2(28.8f, -1.2f));
            AddPogoShard("A1_Pogo_SuperGate_02", new Vector2(48.2f, -1.6f));

            // =========================================================================
            // AREA 2 — SHATTERED RUINS (Platforming & Chasing, x = 56 .. 138)
            // =========================================================================
            AddGround("A2_Ruins_01_CheckpointPlaza_10x1", new Vector2(61.5f, 7.6f), new Vector2(10.0f, 1.0f));
            AddCheckpoint("Checkpoint_02_ShatteredRuins", "Area 2 - Shattered Ruins", new Vector2(58.5f, 9.0f));

            AddGround("A2_Ruins_02_PillarA_8x1", new Vector2(74.5f, 6.4f), new Vector2(8.0f, 1.0f));
            AddGround("A2_Ruins_03_PillarB_10x1", new Vector2(88.0f, 8.2f), new Vector2(10.0f, 1.0f));
            AddGround("A2_Ruins_04_LowerBridge_12x1", new Vector2(103.0f, 5.0f), new Vector2(12.0f, 1.0f));
            AddGround("A2_Ruins_05_UpperSniper_8x1", new Vector2(104.0f, 10.2f), new Vector2(8.0f, 1.0f));
            AddGround("A2_Ruins_06_RuinsExit_12x1", new Vector2(122.0f, 6.8f), new Vector2(12.0f, 1.0f));
            AddGround("A2_Ruins_07_HighBridge_8x1", new Vector2(134.5f, 15.4f), new Vector2(8.0f, 1.0f));

            // Area 2 Pogo Shards & Enemies
            AddPogoShard("A2_Pogo_Gap1", new Vector2(68.2f, 6.8f));
            AddPogoShard("A2_Pogo_Gap2", new Vector2(81.0f, 7.2f));
            AddPogoShard("A2_Pogo_Gap3", new Vector2(95.5f, 6.5f));
            AddPogoShard("A2_Pogo_Gap4", new Vector2(112.5f, 6.0f));
            AddPogoShard("A2_Pogo_SuperTower", new Vector2(129.5f, 6.2f));

            AddChargerEnemy("A2_Enemy_Charger_01", new Vector2(74.5f, 7.6f));
            AddShooterEnemy("A2_Enemy_Shooter_01", new Vector2(89.5f, 9.4f));
            AddAirSwooperEnemy("A2_Enemy_Swooper_01", new Vector2(81.5f, 11.2f), 8.0f);
            AddChargerEnemy("A2_Enemy_Charger_02", new Vector2(103.0f, 6.2f));
            AddShooterEnemy("A2_Enemy_Shooter_02", new Vector2(104.5f, 11.4f));
            AddAirSwooperEnemy("A2_Enemy_Swooper_02", new Vector2(114.0f, 10.5f), 8.5f);
            AddChargerEnemy("A2_Enemy_Charger_03", new Vector2(122.5f, 8.0f));

            // =========================================================================
            // AREA 3 — CRYSTAL CHASM (Pogo & Dash Combo over Spikes, x = 138 .. 218)
            // =========================================================================
            AddGround("A3_Chasm_01_CheckpointLedge_10x1", new Vector2(145.0f, 15.4f), new Vector2(10.0f, 1.0f));
            AddCheckpoint("Checkpoint_03_CrystalChasm", "Area 3 - Crystal Chasm", new Vector2(142.0f, 16.8f));

            // Chasm 3A: Long Pogo + Air-Dash + Aerial Enemy Pogo chain
            AddPogoShard("A3_Pogo_Chain_01", new Vector2(153.5f, 14.8f));
            AddPogoShard("A3_Pogo_Chain_02", new Vector2(159.0f, 15.6f));
            AddAirSwooperEnemy("A3_Enemy_Swooper_01", new Vector2(164.5f, 16.2f), 7.5f);
            AddPogoShard("A3_Pogo_Chain_03", new Vector2(170.0f, 15.2f));

            AddGround("A3_Chasm_02_MidIsland_10x1", new Vector2(178.0f, 15.0f), new Vector2(10.0f, 1.0f));
            AddChargerEnemy("A3_Enemy_Charger_01", new Vector2(177.5f, 16.2f));
            AddShooterEnemy("A3_Enemy_Shooter_01", new Vector2(181.5f, 16.2f));

            // Chasm 3B: Down-Dash Pogo (2x Bounce) + Double Jump Gauntlet
            AddPogoShard("A3_Pogo_Chain_04", new Vector2(186.5f, 14.2f));
            AddAirSwooperEnemy("A3_Enemy_Swooper_02", new Vector2(192.0f, 15.5f), 8.0f);
            AddPogoShard("A3_Pogo_Chain_05", new Vector2(197.5f, 14.6f));
            AddPogoShard("A3_Pogo_SuperLaunch_06", new Vector2(203.0f, 14.0f));

            AddGround("A3_Chasm_03_EastSummit_10x1", new Vector2(211.0f, 22.8f), new Vector2(10.0f, 1.0f));

            // =========================================================================
            // AREA 4 — SPIRE ASCENT & GOAL (Vertical Finale & Monolith Portal, x = 218 .. 285)
            // =========================================================================
            AddGround("A4_Spire_01_BasePlaza_12x1", new Vector2(224.0f, 22.8f), new Vector2(12.0f, 1.0f));
            AddCheckpoint("Checkpoint_04_SpireBase", "Area 4 - Spire Ascent", new Vector2(220.0f, 24.2f));
            AddChargerEnemy("A4_Enemy_Charger_01", new Vector2(226.5f, 24.0f));

            // Spire Tier 1 (Down-Dash Pogo + Double Jump)
            AddPogoShard("A4_Pogo_SpireTier1", new Vector2(232.0f, 22.0f));
            AddGround("A4_Spire_02_Tier1Ledge_10x1", new Vector2(238.5f, 30.8f), new Vector2(10.0f, 1.0f));
            AddShooterEnemy("A4_Enemy_Shooter_01", new Vector2(239.5f, 32.0f));
            AddAirSwooperEnemy("A4_Enemy_Swooper_01", new Vector2(234.5f, 34.0f), 8.0f);

            // Spire Tier 2 (Aerial Chain + Down-Dash Pogo)
            AddPogoShard("A4_Pogo_SpireTier2A", new Vector2(246.5f, 30.2f));
            AddPogoShard("A4_Pogo_SpireTier2B", new Vector2(251.5f, 29.8f));
            AddGround("A4_Spire_03_Tier2Ledge_10x1", new Vector2(258.0f, 38.6f), new Vector2(10.0f, 1.0f));
            AddChargerEnemy("A4_Enemy_Charger_02", new Vector2(257.5f, 39.8f));
            AddShooterEnemy("A4_Enemy_Shooter_02", new Vector2(261.5f, 39.8f));

            // Spire Tier 3 -> Final Monolith Goal Summit
            AddPogoShard("A4_Pogo_FinalSuperLaunch", new Vector2(265.0f, 37.8f));
            AddAirSwooperEnemy("A4_Enemy_Swooper_02", new Vector2(269.0f, 42.5f), 7.5f);
            AddGround("A4_Spire_04_MonolithSummit_16x1", new Vector2(276.0f, 46.4f), new Vector2(16.0f, 1.0f));
            AddCheckpoint("Monolith_Goal_Portal", "Goal - Monolith Portal", new Vector2(281.0f, 48.5f), isGoal: true);
            AddGround("Ground_BoundaryRight", new Vector2(284.5f, 52.0f), new Vector2(1.0f, 14.0f));

            // =========================================================================
            // SPIKES & ABYSS HAZARDS ACROSS ALL 4 AREAS
            // =========================================================================
            AddHazard("Hazard_A1_GapSpikes", new Vector2(49.5f, -5.5f), new Vector2(14.0f, 1.0f));
            AddHazard("Hazard_A2_RuinsSpikes", new Vector2(96.0f, 1.2f), new Vector2(72.0f, 1.0f));
            AddHazard("Hazard_A3_ChasmSpikes", new Vector2(178.0f, 9.5f), new Vector2(68.0f, 1.0f));
            AddHazard("Hazard_A4_SpireSpikes", new Vector2(252.0f, 17.5f), new Vector2(64.0f, 1.0f));
            AddHazard("Hazard_GlobalAbyssFloor", new Vector2(135.0f, -9.5f), new Vector2(340.0f, 1.5f));

            groundCount = localGroundCount;
            pogoCount = localPogoCount;
            hazardCount = localHazardCount;
            enemyCount = localEnemyCount;
            checkpointCount = localCheckpointCount;
        }

        private static void BuildAndSaveMainMenuScene(Sprite flatSquareSprite, Font customFont, Sprite[] uiButtons, Sprite uiPausePanel)
        {
            Sprite emeraldBtn = (uiButtons != null && uiButtons.Length >= 1) ? uiButtons[0] : null;
            Sprite slateBtn = (uiButtons != null && uiButtons.Length >= 2) ? uiButtons[1] : null;
            Sprite crimsonBtn = (uiButtons != null && uiButtons.Length >= 3) ? uiButtons[2] : null;
            Sprite hoverBtn = (uiButtons != null && uiButtons.Length >= 4) ? uiButtons[3] : null;
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateMainCamera(out _);
            CreateGlobalLight2D();
            ParkourTilemapSetup.ParkourTilesetAndLevelBuilder.BuildParallaxBackgroundInActiveScene(new Vector2(-11.0f, 0.75f));
            CreateAmbientBgmObject(isGameplayTrack: false, volume: 0.16f);
            Bouncebound.UI.MainMenuController.EnsureEventSystemExists();

            var canvasGo = new GameObject("MainMenu_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            Font uiFont = customFont != null ? customFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null)
            {
                uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            // Subtle dark backdrop so UI text pops clearly over parallax mountains
            var backdropGo = new GameObject("MenuBackdrop");
            backdropGo.transform.SetParent(canvasGo.transform, false);
            var backdropRt = backdropGo.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            var backdropImg = backdropGo.AddComponent<UnityEngine.UI.Image>();
            backdropImg.color = new Color32(0x0B, 0x0F, 0x19, 0x7A);
            backdropImg.raycastTarget = false;

            // Main Panel
            var mainPanel = new GameObject("Main_Panel");
            mainPanel.transform.SetParent(canvasGo.transform, false);
            var mainRt = mainPanel.AddComponent<RectTransform>();
            mainRt.anchorMin = Vector2.zero;
            mainRt.anchorMax = Vector2.one;
            mainRt.offsetMin = Vector2.zero;
            mainRt.offsetMax = Vector2.zero;

            Sprite logoSprite = EnsureSingleUISprite(MainMenuLogoPath);
            if (logoSprite != null)
            {
                var logoGo = new GameObject("GameLogo_Image");
                logoGo.transform.SetParent(mainPanel.transform, false);
                var logoRt = logoGo.AddComponent<RectTransform>();
                logoRt.anchorMin = new Vector2(0.5f, 0.5f);
                logoRt.anchorMax = new Vector2(0.5f, 0.5f);
                logoRt.pivot = new Vector2(0.5f, 0.5f);
                logoRt.anchoredPosition = new Vector2(0f, 215f);
                logoRt.sizeDelta = new Vector2(760f, 420f);
                var logoImg = logoGo.AddComponent<UnityEngine.UI.Image>();
                logoImg.sprite = logoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
            }
            else
            {
                var titleGo = new GameObject("GameTitle_Text");
                titleGo.transform.SetParent(mainPanel.transform, false);
                var titleRt = titleGo.AddComponent<RectTransform>();
                titleRt.anchorMin = new Vector2(0.5f, 0.5f);
                titleRt.anchorMax = new Vector2(0.5f, 0.5f);
                titleRt.pivot = new Vector2(0.5f, 0.5f);
                titleRt.anchoredPosition = new Vector2(0f, 200f);
                titleRt.sizeDelta = new Vector2(900f, 140f);
                var titleText = titleGo.AddComponent<UnityEngine.UI.Text>();
                titleText.font = uiFont;
                titleText.fontSize = 96;
                titleText.fontStyle = FontStyle.Bold;
                titleText.alignment = TextAnchor.MiddleCenter;
                titleText.color = new Color32(0x00, 0xF0, 0xFF, 0xFF);
                titleText.text = "BOUNCE BOUND";
            }

            var playBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                mainPanel.transform, "PlayButton", "PLAY", new Vector2(0f, -20f), new Color32(0x10, 0xB9, 0x81, 0xFF), uiFont, emeraldBtn, hoverBtn);
            var settingsBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                mainPanel.transform, "SettingsButton", "SETTINGS", new Vector2(0f, -106f), new Color32(0x33, 0x41, 0x55, 0xFF), uiFont, slateBtn, hoverBtn);
            var quitBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                mainPanel.transform, "QuitButton", "QUIT", new Vector2(0f, -192f), new Color32(0xEF, 0x44, 0x44, 0xFF), uiFont, crimsonBtn, hoverBtn);

            // Settings Panel
            var settingsPanel = new GameObject("Settings_Panel");
            settingsPanel.transform.SetParent(canvasGo.transform, false);
            var spRt = settingsPanel.AddComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 0.5f);
            spRt.anchorMax = new Vector2(0.5f, 0.5f);
            spRt.pivot = new Vector2(0.5f, 0.5f);
            spRt.sizeDelta = uiPausePanel != null ? new Vector2(460f, 440f) : new Vector2(520f, 340f);
            var spImg = settingsPanel.AddComponent<UnityEngine.UI.Image>();
            if (uiPausePanel != null)
            {
                spImg.sprite = uiPausePanel;
                spImg.color = Color.white;
            }
            else
            {
                spImg.color = new Color32(0x1E, 0x29, 0x3B, 0xF5);
            }

            var spTitleGo = new GameObject("Settings_Title");
            spTitleGo.transform.SetParent(settingsPanel.transform, false);
            var spTitleRt = spTitleGo.AddComponent<RectTransform>();
            spTitleRt.anchorMin = new Vector2(0.5f, 1f);
            spTitleRt.anchorMax = new Vector2(0.5f, 1f);
            spTitleRt.pivot = new Vector2(0.5f, 1f);
            spTitleRt.anchoredPosition = new Vector2(0f, -28f);
            spTitleRt.sizeDelta = new Vector2(400f, 52f);
            var spTitle = spTitleGo.AddComponent<UnityEngine.UI.Text>();
            spTitle.font = uiFont;
            spTitle.fontSize = 36;
            spTitle.fontStyle = FontStyle.Bold;
            spTitle.alignment = TextAnchor.MiddleCenter;
            spTitle.color = new Color32(0x00, 0xF0, 0xFF, 0xFF);
            spTitle.text = "SETTINGS";

            var volLabelGo = new GameObject("Volume_Label");
            volLabelGo.transform.SetParent(settingsPanel.transform, false);
            var volLabelRt = volLabelGo.AddComponent<RectTransform>();
            volLabelRt.anchorMin = new Vector2(0.5f, 0.5f);
            volLabelRt.anchorMax = new Vector2(0.5f, 0.5f);
            volLabelRt.anchoredPosition = new Vector2(-50f, 44f);
            volLabelRt.sizeDelta = new Vector2(260f, 36f);
            var volLabel = volLabelGo.AddComponent<UnityEngine.UI.Text>();
            volLabel.font = uiFont;
            volLabel.fontSize = 24;
            volLabel.fontStyle = FontStyle.Bold;
            volLabel.alignment = TextAnchor.MiddleLeft;
            volLabel.color = Color.white;
            volLabel.text = "Master Volume";

            var volValueGo = new GameObject("Volume_Value");
            volValueGo.transform.SetParent(settingsPanel.transform, false);
            var volValueRt = volValueGo.AddComponent<RectTransform>();
            volValueRt.anchorMin = new Vector2(0.5f, 0.5f);
            volValueRt.anchorMax = new Vector2(0.5f, 0.5f);
            volValueRt.anchoredPosition = new Vector2(130f, 44f);
            volValueRt.sizeDelta = new Vector2(100f, 36f);
            var volValueText = volValueGo.AddComponent<UnityEngine.UI.Text>();
            volValueText.font = uiFont;
            volValueText.fontSize = 24;
            volValueText.fontStyle = FontStyle.Bold;
            volValueText.alignment = TextAnchor.MiddleRight;
            volValueText.color = new Color32(0x10, 0xB9, 0x81, 0xFF);
            volValueText.text = "100%";

            // Volume Slider
            var sliderGo = new GameObject("Volume_Slider");
            sliderGo.transform.SetParent(settingsPanel.transform, false);
            var sliderRt = sliderGo.AddComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0.5f, 0.5f);
            sliderRt.anchorMax = new Vector2(0.5f, 0.5f);
            sliderRt.anchoredPosition = new Vector2(0f, -4f);
            sliderRt.sizeDelta = new Vector2(360f, 28f);

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = flatSquareSprite;
            bgImg.color = new Color32(0x0F, 0x17, 0x2A, 0xFF);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillArea.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
            fillImg.sprite = flatSquareSprite;
            fillImg.color = new Color32(0x10, 0xB9, 0x81, 0xFF);

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = Vector2.zero;
            haRt.offsetMax = Vector2.zero;

            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(handleArea.transform, false);
            var handleRt = handleGo.AddComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(24f, 28f);
            var handleImg = handleGo.AddComponent<UnityEngine.UI.Image>();
            handleImg.sprite = flatSquareSprite;
            handleImg.color = new Color32(0x00, 0xF0, 0xFF, 0xFF);

            var slider = sliderGo.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            var backBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                settingsPanel.transform, "BackButton", "BACK", new Vector2(0f, -106f), new Color32(0x33, 0x41, 0x55, 0xFF), uiFont, slateBtn, hoverBtn);

            // Tutorial Confirmation Modal Panel ("Do you want to start tutorial?")
            var tutorialModalOverlay = new GameObject("TutorialPromptPanel");
            tutorialModalOverlay.transform.SetParent(canvasGo.transform, false);
            var tmOverlayRt = tutorialModalOverlay.AddComponent<RectTransform>();
            tmOverlayRt.anchorMin = Vector2.zero;
            tmOverlayRt.anchorMax = Vector2.one;
            tmOverlayRt.offsetMin = Vector2.zero;
            tmOverlayRt.offsetMax = Vector2.zero;
            var tmOverlayImg = tutorialModalOverlay.AddComponent<UnityEngine.UI.Image>();
            tmOverlayImg.color = new Color32(0x0B, 0x0F, 0x19, 0xD8);

            var tmCardGo = new GameObject("TutorialPrompt_Card");
            tmCardGo.transform.SetParent(tutorialModalOverlay.transform, false);
            var tmCardRt = tmCardGo.AddComponent<RectTransform>();
            tmCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            tmCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            tmCardRt.pivot = new Vector2(0.5f, 0.5f);
            tmCardRt.sizeDelta = uiPausePanel != null ? new Vector2(460f, 440f) : new Vector2(480f, 360f);
            var tmCardImg = tmCardGo.AddComponent<UnityEngine.UI.Image>();
            if (uiPausePanel != null)
            {
                tmCardImg.sprite = uiPausePanel;
                tmCardImg.color = Color.white;
            }
            else
            {
                tmCardImg.color = new Color32(0x1E, 0x29, 0x3B, 0xF8);
            }

            var tmHeaderGo = new GameObject("TutorialPrompt_Header");
            tmHeaderGo.transform.SetParent(tmCardGo.transform, false);
            var tmHeaderRt = tmHeaderGo.AddComponent<RectTransform>();
            tmHeaderRt.anchorMin = new Vector2(0.5f, 1f);
            tmHeaderRt.anchorMax = new Vector2(0.5f, 1f);
            tmHeaderRt.pivot = new Vector2(0.5f, 1f);
            tmHeaderRt.anchoredPosition = new Vector2(0f, -38f);
            tmHeaderRt.sizeDelta = new Vector2(400f, 48f);
            var tmHeaderTxt = tmHeaderGo.AddComponent<UnityEngine.UI.Text>();
            tmHeaderTxt.font = uiFont;
            tmHeaderTxt.fontSize = 36;
            tmHeaderTxt.fontStyle = FontStyle.Normal;
            tmHeaderTxt.alignment = TextAnchor.MiddleCenter;
            tmHeaderTxt.color = new Color32(0x22, 0xD3, 0xEE, 0xFF);
            tmHeaderTxt.text = "TUTORIAL";

            var tmQuestionGo = new GameObject("TutorialPrompt_Question");
            tmQuestionGo.transform.SetParent(tmCardGo.transform, false);
            var tmQuestionRt = tmQuestionGo.AddComponent<RectTransform>();
            tmQuestionRt.anchorMin = new Vector2(0.5f, 1f);
            tmQuestionRt.anchorMax = new Vector2(0.5f, 1f);
            tmQuestionRt.pivot = new Vector2(0.5f, 1f);
            tmQuestionRt.anchoredPosition = new Vector2(0f, -100f);
            tmQuestionRt.sizeDelta = new Vector2(390f, 76f);
            var tmQuestionTxt = tmQuestionGo.AddComponent<UnityEngine.UI.Text>();
            tmQuestionTxt.font = uiFont;
            tmQuestionTxt.fontSize = 26;
            tmQuestionTxt.fontStyle = FontStyle.Normal;
            tmQuestionTxt.alignment = TextAnchor.MiddleCenter;
            tmQuestionTxt.color = new Color32(0xF8, 0xFA, 0xFC, 0xFF);
            tmQuestionTxt.text = "Do you want to start tutorial?";

            var tutYesBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                tmCardGo.transform, "TutorialYesButton", "YES", new Vector2(0f, -14f), new Color32(0x10, 0xB9, 0x81, 0xFF), uiFont, emeraldBtn, hoverBtn);
            var tutNoBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                tmCardGo.transform, "TutorialNoButton", "NO", new Vector2(0f, -108f), new Color32(0x33, 0x41, 0x55, 0xFF), uiFont, slateBtn, hoverBtn);

            var menuCtrl = canvasGo.AddComponent<Bouncebound.UI.MainMenuController>();
            menuCtrl.BindUI(
                mainPanel,
                settingsPanel,
                slider,
                volValueText,
                playBtn,
                settingsBtn,
                quitBtn,
                backBtn,
                tutorialModalOverlay,
                tutYesBtn,
                tutNoBtn);

            settingsPanel.SetActive(false);
            tutorialModalOverlay.SetActive(false);

            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);
        }

        private static void BuildAndSaveTutorialScene(
            GameObject playerPrefab,
            Sprite squareSprite,
            PhysicsMaterial2D zeroFrictionMat,
            Material particleMat,
            Font uiFont,
            Sprite[] uiButtons,
            Sprite uiPausePanel,
            Sprite uiPauseIcon,
            Sprite[] pogoShardIdleSprites,
            Texture2D pogoShardIdleTex,
            Sprite[] chargerSprites, Texture2D chargerTex,
            Sprite[] swooperSprites, Texture2D swooperTex,
            int groundLayer,
            int pogoLayer,
            int hazardLayer,
            int enemyLayer)
        {
            Scene tutScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateMainCamera(out CameraFollow2D cameraFollow);
            CreateGlobalLight2D();
            ParkourTilemapSetup.ParkourTilesetAndLevelBuilder.BuildParallaxBackgroundInActiveScene(new Vector2(-12.5f, 0.75f));
            CreateAmbientBgmObject(isGameplayTrack: true, volume: 0.14f);
            CreateGameJuiceManager(particleMat);
            HealthUI healthUI = CreateHealthHudCanvas(uiFont, uiButtons, uiPausePanel, uiPauseIcon, isTutorialMode: true);

            GameObject playerInstance = PrefabUtility.InstantiatePrefab(playerPrefab) as GameObject;
            if (playerInstance != null)
            {
                playerInstance.name = "Player";
                playerInstance.transform.position = new Vector3(-12.5f, -0.5f, 0f);
                var controller = playerInstance.GetComponent<PlayerController2D>();
                if (controller != null)
                {
                    var so = new SerializedObject(controller);
                    so.FindProperty("cameraFollow").objectReferenceValue = cameraFollow;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                if (playerInstance.TryGetComponent(out PlayerHealth playerHealth))
                {
                    playerHealth.SetHealthUI(healthUI);
                }

                cameraFollow.Target = playerInstance.transform;
            }

            var envRoot = new GameObject("Tutorial_Environment");
            var groundRoot = new GameObject("Ground_Platforms");
            groundRoot.transform.SetParent(envRoot.transform, false);
            var pogoRoot = new GameObject("Pogo_Shards");
            pogoRoot.transform.SetParent(envRoot.transform, false);
            var checkpointRoot = new GameObject("Checkpoints");
            checkpointRoot.transform.SetParent(envRoot.transform, false);
            var enemyRoot = new GameObject("Enemies");
            enemyRoot.transform.SetParent(envRoot.transform, false);
            var hazardRoot = new GameObject("Hazards");
            hazardRoot.transform.SetParent(envRoot.transform, false);
            var hintsRoot = new GameObject("Tutorial_Signboards");
            hintsRoot.transform.SetParent(envRoot.transform, false);

            void AddTutGround(string objName, Vector2 pos, Vector2 size)
            {
                var go = new GameObject(objName) { layer = groundLayer };
                go.transform.SetParent(groundRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = GroundMutedSlate;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 1;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = false;
            }

            void AddTutPogoShard(string objName, Vector2 pos, bool respawnInTutorial = true)
            {
                var go = new GameObject(objName) { layer = pogoLayer, tag = "Pogo" };
                go.transform.SetParent(pogoRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                bool hasCustomIdle = pogoShardIdleSprites != null && pogoShardIdleSprites.Length > 0 && pogoShardIdleSprites[0] != null;
                sr.sprite = hasCustomIdle ? pogoShardIdleSprites[0] : squareSprite;
                sr.color = hasCustomIdle ? Color.white : PogoElectricCyan;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 2;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = false;
                var pogoTarget = go.AddComponent<PogoTarget>();
                pogoTarget.ConfigureIdleSprites(pogoShardIdleSprites, pogoShardIdleTex);
                pogoTarget.ConfigureRespawn(respawnInTutorial, 2.2f);
            }

            void AddTutCheckpoint(string objName, string title, Vector2 pos, bool isGoal = false)
            {
                var go = new GameObject(objName);
                go.transform.SetParent(checkpointRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = isGoal ? new Vector3(1.4f, 3.2f, 1f) : new Vector3(0.65f, 1.8f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = isGoal ? new Color32(0xF5, 0x9E, 0x0B, 0xFF) : new Color32(0x64, 0x74, 0x8B, 0xFF);
                sr.sortingOrder = 1;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = true;
                var cp = go.AddComponent<Checkpoint>();
                var so = new SerializedObject(cp);
                so.FindProperty("areaTitle").stringValue = title;
                so.FindProperty("isGoalPortal").boolValue = isGoal;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            void AddTutChargerEnemy(string objName, Vector2 pos)
            {
                var go = new GameObject(objName) { layer = enemyLayer, tag = "Enemy" };
                go.transform.SetParent(enemyRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.gravityScale = 4.0f;
                rb.sharedMaterial = zeroFrictionMat;
                var col = go.AddComponent<BoxCollider2D>();
                col.sharedMaterial = zeroFrictionMat;
                ConfigureEnemyVisualAndAnimator(
                    go, sr, col, new Vector2(0.90f, 0.85f), ChargerRose,
                    EnemySpriteAnimator.EnemyKind.GroundCharger, chargerSprites, chargerTex, squareSprite);
                go.AddComponent<GroundChargerEnemy>();
            }

            void AddTutAirSwooperEnemy(string objName, Vector2 pos, float roamRadius)
            {
                var go = new GameObject(objName) { layer = enemyLayer, tag = "Enemy" };
                go.transform.SetParent(enemyRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 4;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                ConfigureEnemyVisualAndAnimator(
                    go, sr, col, new Vector2(0.80f, 0.70f), SwooperAmber,
                    EnemySpriteAnimator.EnemyKind.AirSwooper, swooperSprites, swooperTex, squareSprite);
                var swooper = go.AddComponent<AirSwooperEnemy>();
                swooper.SetHomePosition(pos, roamRadius);
            }

            void AddTutHazard(string objName, Vector2 pos, Vector2 size)
            {
                var go = new GameObject(objName) { layer = hazardLayer, tag = "Hazard" };
                go.transform.SetParent(hazardRoot.transform, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = HazardCrimson;
                sr.sortingLayerName = "Default";
                sr.sortingOrder = 0;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.isTrigger = true;
            }

            // =========================================================================
            // ZONA 1 — MOVEMENT, JUMP, & DOUBLE JUMP (No Lethal Spikes — Safe Floor)
            // Single Jump max height = 3.47u | Double Jump max height = 6.53u
            // =========================================================================
            AddTutGround("Tut_Z1_BoundaryLeft", new Vector2(-16.5f, 4.0f), new Vector2(1.0f, 18.0f));
            AddTutGround("Tut_Z1_SpawnPlain_16x1", new Vector2(-8.0f, -2.0f), new Vector2(16.0f, 1.0f));
            AddTutCheckpoint("Tut_Checkpoint_00_Start", "Tutorial - Movement & Jump", new Vector2(-14.2f, -0.6f));
            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_01_MoveAndJump",
                new Vector3(-8.5f, 1.85f, 0f),
                new Vector2(680f, 140f),
                "ZONE 1 : MOVEMENT & JUMP",
                "A / D : Move  |  SPACE : Jump",
                uiFont,
                squareSprite);

            // Low steps (~2.4u height step, teaches Variable Jump & Coyote Time)
            AddTutGround("Tut_Z1_StepA_5x1", new Vector2(3.5f, 0.4f), new Vector2(5.0f, 1.0f));
            AddTutGround("Tut_Z1_StepB_5x1", new Vector2(11.5f, 2.7f), new Vector2(5.0f, 1.0f));

            // Double Jump takeoff & high platform (+5.3u height, 6.5u gap -> strictly requires Double Jump)
            AddTutGround("Tut_Z1_DoubleJumpTakeoff_6x1", new Vector2(18.5f, 0.5f), new Vector2(6.0f, 1.0f));
            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_02_DoubleJump",
                new Vector3(22.5f, 4.85f, 0f),
                new Vector2(760f, 140f),
                "DOUBLE JUMP",
                "PRESS SPACE TWICE IN AIR : Double Jump",
                uiFont,
                squareSprite);

            AddTutGround("Tut_Z1_HighLanding_7x1", new Vector2(31.5f, 5.8f), new Vector2(7.0f, 1.0f));

            // Non-lethal safety floor + return steps under Zone 1 so beginners can retry freely
            AddTutGround("Tut_Z1_SafetyFloor_36x1", new Vector2(17.0f, -4.4f), new Vector2(36.0f, 1.0f));
            AddTutGround("Tut_Z1_RecoveryStep1_4x1", new Vector2(9.5f, -2.2f), new Vector2(4.0f, 1.0f));
            AddTutGround("Tut_Z1_RecoveryStep2_4x1", new Vector2(14.0f, -0.8f), new Vector2(4.0f, 1.0f));

            // =========================================================================
            // ZONA 2 — DASH & MID-AIR DASH (Checkpoint 1 + Chasm Spikes)
            // Dash speed = 24.0 u/s (0.15s) | Jump -> Mid-Air Dash horizontal reach ~12.7u
            // =========================================================================
            AddTutGround("Tut_Z2_Checkpoint1Plaza_10x1", new Vector2(40.0f, 5.8f), new Vector2(10.0f, 1.0f));
            AddTutCheckpoint("Tut_Checkpoint_01_DashZone", "Zone 2 - Dash & Air Dash", new Vector2(37.2f, 7.2f));

            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_03_Dash",
                new Vector3(44.5f, 9.6f, 0f),
                new Vector2(660f, 140f),
                "ZONE 2 : DASH",
                "SHIFT / RIGHT-CLICK : Dash",
                uiFont,
                squareSprite);

            // 9.2u chasm -> Landing Platform 2A
            AddTutGround("Tut_Z2_DashLandingA_10x1", new Vector2(59.2f, 4.8f), new Vector2(10.0f, 1.0f));

            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_04_JumpMidAirDash",
                new Vector3(65.0f, 8.8f, 0f),
                new Vector2(640f, 140f),
                "MID-AIR DASH",
                "JUMP -> MID-AIR DASH",
                uiFont,
                squareSprite);

            // 10.0u chasm ascending +1.4u -> Floating Platform 2B (requires Jump + Mid-Air Dash)
            AddTutGround("Tut_Z2_AirDashFloatingB_10x1", new Vector2(79.2f, 6.2f), new Vector2(10.0f, 1.0f));

            // Hazard spikes at bottom of Zone 2 chasms (with solid basin underneath)
            AddTutGround("Tut_Z2_ChasmBasin_42x1", new Vector2(60.0f, -0.8f), new Vector2(42.0f, 1.0f));
            AddTutHazard("Tut_Z2_ChasmSpikes", new Vector2(60.0f, 0.1f), new Vector2(36.0f, 0.9f));

            // =========================================================================
            // ZONA 3 — COMBAT & POGO MECHANICS (Checkpoint 2 + Sword + 2x PogoShard + Super Pogo)
            // Pogo bounce height = 3.68u | Down-Dash Super Pogo bounce height = 7.36u
            // =========================================================================
            AddTutGround("Tut_Z3_CombatArena_24x1", new Vector2(96.0f, 6.2f), new Vector2(24.0f, 1.0f));
            AddTutCheckpoint("Tut_Checkpoint_02_CombatAndPogo", "Zone 3 - Combat & Pogo", new Vector2(86.5f, 7.6f));

            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_05_SwordSlash",
                new Vector3(95.5f, 10.2f, 0f),
                new Vector2(680f, 140f),
                "ZONE 3 : SWORD COMBAT",
                "J / LEFT-CLICK : Sword Slash",
                uiFont,
                squareSprite);

            AddTutChargerEnemy("Tut_Enemy_Charger_Combat", new Vector2(100.5f, 7.5f));

            // Sub-zone 3B: 2 sequential PogoShards over shallow spike pit up to High Cliff
            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_06_PogoBounce",
                new Vector3(111.5f, 10.6f, 0f),
                new Vector2(960f, 145f),
                "POGO SLASH",
                "HOLD S + SLASH IN AIR : Pogo Bounce (Resets Dash & Jump)",
                uiFont,
                squareSprite);

            AddTutGround("Tut_Z3_ShallowPitBasin_19x1", new Vector2(116.5f, 2.2f), new Vector2(19.0f, 1.0f));
            AddTutHazard("Tut_Z3_ShallowPitSpikes", new Vector2(115.5f, 3.0f), new Vector2(14.5f, 0.8f));

            AddTutPogoShard("Tut_PogoShard_01", new Vector2(112.5f, 6.2f), respawnInTutorial: true);
            AddTutPogoShard("Tut_PogoShard_02", new Vector2(118.0f, 7.3f), respawnInTutorial: true);

            AddTutGround("Tut_Z3_HighCliff_11x1", new Vector2(128.5f, 9.2f), new Vector2(11.0f, 1.0f));

            // Sub-zone 3C: Safe Super Pogo Arena (Enemy + Bounded AirSwooper + Super Pogo Launch Shard)
            AddTutGround("Tut_Z3_SuperPogoArena_18x1", new Vector2(143.0f, 9.2f), new Vector2(18.0f, 1.0f));

            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_07_DownDashSuperPogo",
                new Vector3(142.5f, 13.5f, 0f),
                new Vector2(940f, 145f),
                "CRITICAL SUPER POGO",
                "DOWN-DASH + POGO : 2x Damage & 2x Super Bounce",
                uiFont,
                squareSprite);

            AddTutChargerEnemy("Tut_Enemy_Charger_SuperPogo", new Vector2(141.5f, 10.5f));
            AddTutAirSwooperEnemy("Tut_Enemy_Swooper_Bounded", new Vector2(147.0f, 11.4f), roamRadius: 4.0f);
            AddTutPogoShard("Tut_PogoShard_SuperLaunch", new Vector2(150.5f, 10.3f), respawnInTutorial: true);

            // =========================================================================
            // ZONA 4 — TUTORIAL COMPLETION PORTAL ("TUTORIAL COMPLETE" -> START GAME / MAIN MENU)
            // =========================================================================
            AddTutGround("Tut_Z4_CompletionSummit_14x1", new Vector2(161.0f, 15.6f), new Vector2(14.0f, 1.0f));
            AddTutGround("Tut_Z4_BoundaryRight", new Vector2(168.5f, 21.0f), new Vector2(1.0f, 14.0f));
            AddTutCheckpoint("Tutorial_Goal_Portal", "Goal - Tutorial Complete", new Vector2(163.5f, 17.7f), isGoal: true);

            BuildWorldHintBoard(
                hintsRoot.transform,
                "Sign_08_GoalPortal",
                new Vector3(160.5f, 19.8f, 0f),
                new Vector2(640f, 136f),
                "ZONE 4 : COMPLETION",
                "ENTER THE GOLDEN PORTAL TO START GAME",
                uiFont,
                squareSprite);

            // Global safety abyss hazard
            AddTutHazard("Tut_GlobalAbyssFloor", new Vector2(76.0f, -9.5f), new Vector2(210.0f, 1.5f));

            EditorSceneManager.MarkSceneDirty(tutScene);
            EditorSceneManager.SaveScene(tutScene, TutorialScenePath);
        }

        private static Font LoadCustomUIFont()
        {
            if (File.Exists(CustomUIFontPath))
            {
                AssetDatabase.ImportAsset(CustomUIFontPath, ImportAssetOptions.ForceSynchronousImport);
                var fontImporter = AssetImporter.GetAtPath(CustomUIFontPath) as TrueTypeFontImporter;
                if (fontImporter != null && fontImporter.fontRenderingMode != FontRenderingMode.HintedRaster)
                {
                    fontImporter.fontRenderingMode = FontRenderingMode.HintedRaster;
                    fontImporter.fontSize = 32;
                    fontImporter.SaveAndReimport();
                }

                Font font = AssetDatabase.LoadAssetAtPath<Font>(CustomUIFontPath);
                if (font != null)
                {
                    if (font.material != null && font.material.mainTexture != null)
                    {
                        font.material.mainTexture.filterMode = FilterMode.Point;
                    }

                    return font;
                }
            }

            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return fallback != null ? fallback : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static Sprite EnsureSingleUISprite(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null &&
                (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void CreateAmbientBgmObject(bool isGameplayTrack, float volume)
        {
            var bgmGo = new GameObject("BGM_Ambience");
            var src = bgmGo.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = volume;

            var ctrl = bgmGo.AddComponent<AmbientBgmController>();
            ctrl.Configure(isGameplayTrack, volume);
        }

        private static void CreateArea1OnboardingHints(Font uiFont, Sprite flatSquareSprite)
        {
            var root = new GameObject("Onboarding_Hints");

            BuildWorldHintBoard(
                root.transform,
                "Onboarding_ControlHint_Spawn",
                new Vector3(-8.2f, 2.35f, 0f),
                new Vector2(1340f, 152f),
                "CONTROLS",
                "A/D: Move  |  Space: Jump / Double Jump  |  Shift / Right-Click: Dash  |  J / Left-Click: Slash  |  S + Slash (Air): Pogo",
                uiFont,
                flatSquareSprite);

            BuildWorldHintBoard(
                root.transform,
                "Onboarding_ComboHint_SuperPogo",
                new Vector3(45.5f, 2.55f, 0f),
                new Vector2(1080f, 140f),
                "SUPER POGO COMBO",
                "S + Dash (Downward)  ->  S + Slash (Pogo)  =  2X BOUNCE HEIGHT & 2X CRIT DAMAGE",
                uiFont,
                flatSquareSprite);
        }

        private static void BuildWorldHintBoard(
            Transform parent,
            string boardName,
            Vector3 worldPos,
            Vector2 pixelSize,
            string headerText,
            string bodyText,
            Font uiFont,
            Sprite flatSquareSprite)
        {
            var canvasGo = new GameObject(boardName);
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.position = worldPos;
            canvasGo.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Default";
            canvas.sortingOrder = 3;

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = pixelSize;

            var bgGo = new GameObject("Panel_BG");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = flatSquareSprite;
            bgImg.color = new Color32(0x0F, 0x17, 0x2A, 0xDC);
            bgImg.raycastTarget = false;

            var topBarGo = new GameObject("TopAccentStrip");
            topBarGo.transform.SetParent(canvasGo.transform, false);
            var topBarRt = topBarGo.AddComponent<RectTransform>();
            topBarRt.anchorMin = new Vector2(0f, 1f);
            topBarRt.anchorMax = new Vector2(1f, 1f);
            topBarRt.pivot = new Vector2(0.5f, 1f);
            topBarRt.anchoredPosition = Vector2.zero;
            topBarRt.sizeDelta = new Vector2(0f, 6f);
            var topBarImg = topBarGo.AddComponent<UnityEngine.UI.Image>();
            topBarImg.sprite = flatSquareSprite;
            topBarImg.color = new Color32(0x22, 0xD3, 0xEE, 0xFF);
            topBarImg.raycastTarget = false;

            var headerGo = new GameObject("Header_Text");
            headerGo.transform.SetParent(canvasGo.transform, false);
            var headerRt = headerGo.AddComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0f, -16f);
            headerRt.sizeDelta = new Vector2(-40f, 40f);
            var headerTxt = headerGo.AddComponent<UnityEngine.UI.Text>();
            headerTxt.font = uiFont;
            headerTxt.fontSize = 26;
            headerTxt.fontStyle = FontStyle.Normal;
            headerTxt.alignment = TextAnchor.MiddleCenter;
            headerTxt.color = new Color32(0x22, 0xD3, 0xEE, 0xFF);
            headerTxt.raycastTarget = false;
            headerTxt.text = headerText;

            var bodyGo = new GameObject("Body_Text");
            bodyGo.transform.SetParent(canvasGo.transform, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 0f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.offsetMin = new Vector2(24f, 14f);
            bodyRt.offsetMax = new Vector2(-24f, -54f);
            var bodyTxt = bodyGo.AddComponent<UnityEngine.UI.Text>();
            bodyTxt.font = uiFont;
            bodyTxt.fontSize = 24;
            bodyTxt.fontStyle = FontStyle.Normal;
            bodyTxt.alignment = TextAnchor.MiddleCenter;
            bodyTxt.color = new Color32(0xF8, 0xFA, 0xFC, 0xFF);
            bodyTxt.raycastTarget = false;
            bodyTxt.text = bodyText;
        }

        private static void ConfigureReleaseBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new(MainMenuScenePath, true),
                new(TutorialScenePath, true),
                new(MainLevelScenePath, true)
            };

            if (File.Exists("Assets/Scenes/SampleScene.unity"))
            {
                scenes.Add(new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", false));
            }

            if (File.Exists(ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, false));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Tools/Bouncebound Prototype/Export Windows x64 Release Build (BUILD/playable_build)")]
        public static void BuildReleaseStandalonePlayer()
        {
            BuildAndOpenPrototypeScene();

            string outputDir = Path.GetDirectoryName(ReleaseExecutablePath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = new[] { MainMenuScenePath, TutorialScenePath, MainLevelScenePath },
                locationPathName = ReleaseExecutablePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"[BounceboundRelease] Standalone build FAILED: {summary.result} ({summary.totalErrors} errors).");
            }

            Debug.Log(
                $"[BounceboundRelease] Standalone Windows x64 build SUCCEEDED at '{ReleaseExecutablePath}' " +
                $"({summary.totalSize / (1024f * 1024f):F2} MB in {summary.totalTime.TotalSeconds:F1}s).");
        }

        [MenuItem("Tools/Bouncebound Prototype/Export WebGL Build (BUILD/webgl_build)")]
        public static void BuildReleaseWebGL()
        {
            BuildAndOpenPrototypeScene();

            if (!Directory.Exists(WebGLBuildFolderPath))
            {
                Directory.CreateDirectory(WebGLBuildFolderPath);
            }

            // WebGL optimization & compatibility settings
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.runInBackground = true;

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = new[] { MainMenuScenePath, TutorialScenePath, MainLevelScenePath },
                locationPathName = WebGLBuildFolderPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"[BounceboundRelease] WebGL build FAILED: {summary.result} ({summary.totalErrors} errors).");
            }

            Debug.Log(
                $"[BounceboundRelease] WebGL build SUCCEEDED at '{WebGLBuildFolderPath}' " +
                $"({summary.totalSize / (1024f * 1024f):F2} MB in {summary.totalTime.TotalSeconds:F1}s).");
        }

        private static void EnsureSceneAtBuildIndex0(string sceneAssetPath)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
                .Where(s => !string.Equals(s.path, sceneAssetPath, StringComparison.OrdinalIgnoreCase))
                .ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(sceneAssetPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void RegisterSceneInBuildSettings(string sceneAssetPath)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => string.Equals(s.path, sceneAssetPath, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(sceneAssetPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        [Serializable]
        private struct VerificationReport
        {
            public string version;
            public bool success;
            public string scenePath;
            public string playerPrefabPath;
            public int groundLayer;
            public int pogoLayer;
            public int hazardLayer;
            public int groundPlatformCount;
            public int pogoShardCount;
            public int hazardCount;
            public float cameraOrthoSize;
            public float playerGravityScale;
            public Vector2 playerColliderSize;
            public bool hasGameJuiceManager;
            public string timestampUtc;
        }

        private static void WriteVerificationReport(
            int groundLayer,
            int pogoLayer,
            int hazardLayer,
            int groundCount,
            int pogoCount,
            int hazardCount,
            Camera cam,
            GameObject playerInstance,
            bool hasJuice)
        {
            Rigidbody2D rb = playerInstance != null ? playerInstance.GetComponent<Rigidbody2D>() : null;
            BoxCollider2D col = playerInstance != null ? playerInstance.GetComponent<BoxCollider2D>() : null;

            var report = new VerificationReport
            {
                version = CurrentVersion,
                success = true,
                scenePath = MainLevelScenePath,
                playerPrefabPath = PlayerPrefabPath,
                groundLayer = groundLayer,
                pogoLayer = pogoLayer,
                hazardLayer = hazardLayer,
                groundPlatformCount = groundCount,
                pogoShardCount = pogoCount,
                hazardCount = hazardCount,
                cameraOrthoSize = cam != null ? cam.orthographicSize : 0f,
                playerGravityScale = rb != null ? rb.gravityScale : 0f,
                playerColliderSize = col != null ? col.size : Vector2.zero,
                hasGameJuiceManager = hasJuice,
                timestampUtc = DateTime.UtcNow.ToString("O")
            };

            Directory.CreateDirectory("Temp");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
        }
    }
}
