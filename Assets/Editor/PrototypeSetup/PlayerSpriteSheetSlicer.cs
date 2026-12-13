using System;
using System.Collections.Generic;
using System.Linq;
using Bouncebound.Gameplay;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Bouncebound.EditorSetup
{
    /// <summary>
    /// Slices the 7 Player Sprite Sheet PNGs in Assets/Sprites/Player/ using ISpriteEditorDataProvider
    /// following the Safe Core Pattern (with mandatory ISpriteFrameEditCapability checks and
    /// ISpriteNameFileIdDataProvider synchronization for Unity 2021.2+).
    /// </summary>
    public static class PlayerSpriteSheetSlicer
    {
        public const string IdleSheetPath = "Assets/Sprites/Player/Player_Idle.png";
        public const string RunSheetPath = "Assets/Sprites/Player/Player_Run.png";
        public const string DashSheetPath = "Assets/Sprites/Player/Player_Dash.png";
        public const string JumpSheetPath = "Assets/Sprites/Player/Player_Jump.png";
        public const string DoubleJumpSheetPath = "Assets/Sprites/Player/Player_DoubleJump.png";
        public const string FallSheetPath = "Assets/Sprites/Player/Player_Fall.png";
        public const string PogoSheetPath = "Assets/Sprites/Player/Player_Pogo.png";
        public const string AttackSheetPath = "Assets/Sprites/Player/Player_Attack.png";
        public const string PogoShardIdleSheetPath = "Assets/Sprites/Environment/PogoShard_Idle.png";
        public const string AirSwooperSheetPath = "Assets/Sprites/Enemies/Enemy_AirSwooper.png";
        public const string GroundShooterSheetPath = "Assets/Sprites/Enemies/Enemy_GroundShooter.png";
        public const string GroundChargerSheetPath = "Assets/Sprites/Enemies/Enemy_GroundCharger.png";
        public const string UIButtonsSheetPath = "Assets/Sprites/UI/UI_Buttons.png";
        public const string UIPausePanelSheetPath = "Assets/Sprites/UI/UI_PausePanel.png";
        public const string UIPauseIconSheetPath = "Assets/Sprites/UI/UI_PauseIcon.png";

        private static readonly PlayerSpriteAnimator.FrameSliceSpec[] UIButtonSliceSpecs =
        {
            new(89f, 778f, 586f, 172f, 0.50f, 0.50f),
            new(89f, 543f, 586f, 172f, 0.50f, 0.50f),
            new(89f, 309f, 580f, 172f, 0.50f, 0.50f),
            new(90f, 72f, 585f, 172f, 0.50f, 0.50f)
        };

        private static readonly PlayerSpriteAnimator.FrameSliceSpec[] UIPausePanelSliceSpecs =
        {
            new(191f, 173f, 382f, 705f, 0.50f, 0.50f)
        };

        private static readonly PlayerSpriteAnimator.FrameSliceSpec[] UIPauseIconSliceSpecs =
        {
            new(219f, 219f, 586f, 585f, 0.50f, 0.50f)
        };

        public static void SliceAllAndConfigureAnimator(PlayerSpriteAnimator animator)
        {
            Sprite[] idle = SliceSheet(IdleSheetPath, "Player_Idle", PlayerSpriteAnimator.IdleSliceSpecs, PlayerSpriteAnimator.IdlePpu);
            Sprite[] run = SliceSheet(RunSheetPath, "Player_Run", PlayerSpriteAnimator.RunSliceSpecs, PlayerSpriteAnimator.RunPpu);
            Sprite[] dash = SliceSheet(DashSheetPath, "Player_Dash", PlayerSpriteAnimator.DashSliceSpecs, PlayerSpriteAnimator.DashPpu);
            Sprite[] jump = SliceSheet(JumpSheetPath, "Player_Jump", PlayerSpriteAnimator.JumpSliceSpecs, PlayerSpriteAnimator.JumpPpu);
            Sprite[] doubleJump = SliceSheet(DoubleJumpSheetPath, "Player_DoubleJump", PlayerSpriteAnimator.DoubleJumpSliceSpecs, PlayerSpriteAnimator.DoubleJumpPpu);
            Sprite[] fall = SliceSheet(FallSheetPath, "Player_Fall", PlayerSpriteAnimator.FallSliceSpecs, PlayerSpriteAnimator.FallPpu);
            Sprite[] pogo = SliceSheet(PogoSheetPath, "Player_Pogo", PlayerSpriteAnimator.PogoSliceSpecs, PlayerSpriteAnimator.PogoPpu);
            Sprite[] attack = SliceSheet(AttackSheetPath, "Player_Attack", PlayerSpriteAnimator.AttackSliceSpecs, PlayerSpriteAnimator.AttackPpu);

            if (animator != null)
            {
                animator.ConfigureSpriteArrays(idle, run, dash, jump, doubleJump, fall, pogo, attack);
                animator.ConfigureFallbackTextures(
                    AssetDatabase.LoadAssetAtPath<Texture2D>(IdleSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(RunSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(DashSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(JumpSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(DoubleJumpSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(FallSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(PogoSheetPath),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(AttackSheetPath));
                EditorUtility.SetDirty(animator);
            }
        }

        public static Sprite[] SlicePogoShardIdle(out Texture2D sheetTexture)
        {
            Sprite[] sprites = SliceSheet(
                PogoShardIdleSheetPath,
                "PogoShard_Idle",
                PlayerSpriteAnimator.PogoShardIdleSliceSpecs,
                PlayerSpriteAnimator.PogoShardIdlePpu);
            sheetTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(PogoShardIdleSheetPath);
            return sprites;
        }

        public static Sprite[] SliceEnemySheet(EnemySpriteAnimator.EnemyKind kind, out Texture2D sheetTexture)
        {
            string path = kind switch
            {
                EnemySpriteAnimator.EnemyKind.AirSwooper => AirSwooperSheetPath,
                EnemySpriteAnimator.EnemyKind.GroundShooter => GroundShooterSheetPath,
                _ => GroundChargerSheetPath
            };

            Sprite[] sprites = SliceSheet(
                path,
                $"Enemy_{kind}",
                EnemySpriteAnimator.GetSpecs(kind),
                EnemySpriteAnimator.GetPpu(kind));
            sheetTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return sprites;
        }

        public static Sprite[] SliceUIButtons()
        {
            return SliceSheet(UIButtonsSheetPath, "UI_Button", UIButtonSliceSpecs, 100f);
        }

        public static Sprite SliceUIPausePanel()
        {
            Sprite[] arr = SliceSheet(UIPausePanelSheetPath, "UI_PausePanel", UIPausePanelSliceSpecs, 100f);
            return arr != null && arr.Length > 0 ? arr[0] : null;
        }

        public static Sprite SliceUIPauseIcon()
        {
            Sprite[] arr = SliceSheet(UIPauseIconSheetPath, "UI_PauseIcon", UIPauseIconSliceSpecs, 100f);
            return arr != null && arr.Length > 0 ? arr[0] : null;
        }

        public static void EnsureAllProjectSpritesNonReadable()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprites" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && importer.isReadable)
                {
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
            }
        }

        public static Sprite[] SliceSheet(
            string assetPath,
            string spritePrefix,
            PlayerSpriteAnimator.FrameSliceSpec[] sliceSpecs,
            float pixelsPerUnit)
        {
            var texImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (texImporter == null)
            {
                return Array.Empty<Sprite>();
            }

            // Pre-flight TextureImporter configuration for Multiple Sprite mode (isReadable = false saves 50% CPU RAM)
            bool needsPreImport = texImporter.textureType != TextureImporterType.Sprite
                               || texImporter.spriteImportMode != SpriteImportMode.Multiple
                               || texImporter.isReadable
                               || Mathf.Abs(texImporter.spritePixelsPerUnit - pixelsPerUnit) > 0.01f;

            if (needsPreImport)
            {
                texImporter.textureType = TextureImporterType.Sprite;
                texImporter.spriteImportMode = SpriteImportMode.Multiple;
                texImporter.spritePixelsPerUnit = pixelsPerUnit;
                texImporter.filterMode = FilterMode.Bilinear;
                texImporter.mipmapEnabled = false;
                texImporter.alphaIsTransparency = true;
                texImporter.isReadable = false;
                texImporter.textureCompression = TextureImporterCompression.Uncompressed;

                var settings = new TextureImporterSettings();
                texImporter.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spriteGenerateFallbackPhysicsShape = false;
                texImporter.SetTextureSettings(settings);
                texImporter.SaveAndReimport();
            }

            // 1. Get and Init Data Provider (Safe Core Pattern)
            var importer = AssetImporter.GetAtPath(assetPath);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                throw new Exception($"ISpriteEditorDataProvider not supported for '{assetPath}'. Operation aborted.");
            }

            dataProvider.InitSpriteEditorDataProvider();

            // 2. MANDATORY: Check Capabilities - ABORT if not supported
            var editCapability = dataProvider.GetDataProvider<ISpriteFrameEditCapability>();
            if (editCapability == null)
            {
                throw new Exception("Edit capability not supported by importer. Operation aborted.");
            }

            var capability = editCapability.GetEditCapability();
            if (!capability.HasCapability(EEditCapability.CreateAndDeleteSprite) ||
                !capability.HasCapability(EEditCapability.EditSpriteRect) ||
                !capability.HasCapability(EEditCapability.EditSpriteName) ||
                !capability.HasCapability(EEditCapability.EditPivot))
            {
                throw new Exception("Operation not supported by importer. User action aborted.");
            }

            // 3. Read existing SpriteRects and build sliced rects in original image coordinates
            SpriteRect[] existingRects = dataProvider.GetSpriteRects() ?? Array.Empty<SpriteRect>();
            var existingByName = existingRects.ToDictionary(r => r.name, r => r, StringComparer.Ordinal);

            var newRects = new SpriteRect[sliceSpecs.Length];
            var nameFileIdPairs = new List<SpriteNameFileIdPair>(sliceSpecs.Length);

            for (int i = 0; i < sliceSpecs.Length; i++)
            {
                string frameName = $"{spritePrefix}_{i}";
                if (!existingByName.TryGetValue(frameName, out SpriteRect rectData))
                {
                    rectData = new SpriteRect
                    {
                        name = frameName,
                        spriteID = GUID.Generate()
                    };
                }

                rectData.rect = sliceSpecs[i].rect;
                rectData.alignment = SpriteAlignment.Custom;
                rectData.pivot = sliceSpecs[i].pivot;
                rectData.border = Vector4.zero;

                newRects[i] = rectData;
                nameFileIdPairs.Add(new SpriteNameFileIdPair(frameName, rectData.spriteID));
            }

            // 4. Update ISpriteNameFileIdDataProvider (Unity 2021.2+ requirement) and Apply
            dataProvider.SetSpriteRects(newRects);

            var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                nameFileIdProvider.SetNameFileIdPairs(nameFileIdPairs);
            }

            dataProvider.Apply();
            importer.SaveAndReimport();

            // Load and sort sliced sub-asset Sprites in frame order 0..N-1
            Sprite[] allSprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            var result = new Sprite[sliceSpecs.Length];
            for (int i = 0; i < sliceSpecs.Length; i++)
            {
                string expectedName = $"{spritePrefix}_{i}";
                result[i] = allSprites.FirstOrDefault(s => s.name == expectedName);
            }

            return result;
        }
    }
}
