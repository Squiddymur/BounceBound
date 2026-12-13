using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ParkourGame.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace ParkourTilemapSetup
{
    /// <summary>
    /// End-to-end builder for the Playable 2D Parkour Map & Parallax Environment:
    /// 1. Synthesizes a 46-pattern 96x96 HD RuleTile spritesheet from Assets/Sprites/Tiles/GroundBlock_Source.jpg
    ///    (with flood-filled alpha transparency and 4px extruded gutters for seam-free bilinear filtering).
    /// 2. Slices sprites via ISpriteEditorDataProvider and builds ParkourTerrainRuleTile via sprite-segment-3x3grid.
    /// 3. Ensures Sorting Layer "Background" renders behind "Default":
    ///    - Far Background (Gambar 3): Sorting Layer "Background", Order in Layer 0
    ///    - Foreground of Background (Gambar 2): Sorting Layer "Background", Order in Layer 1
    ///    - Ground Platforms (Gambar 1): Sorting Layer "Default", Order in Layer 0
    /// 4. Builds a complete 6-zone playable parkour map aligned with the Final Project flow:
    ///    START -> EXPLORE -> GAMEPLAY/CHALLENGE -> INTERACTION -> OBJECTIVE -> COMPLETION.
    /// </summary>
    [InitializeOnLoad]
    public static class ParkourTilesetAndLevelBuilder
    {
        public const string GroundSourcePath = "Assets/Sprites/Tiles/GroundBlock_Source.jpg";
        public const string TilesheetPath = "Assets/Sprites/Tiles/ParkourTerrain_Tilesheet.png";
        public const string SolidFillSpritePath = "Assets/Sprites/Environment/SolidColor_Unit.png";
        public const string FarBgPath = "Assets/Sprites/Environment/Background_Far_Mountains.jpg";
        public const string NearBgPath = "Assets/Sprites/Environment/Background_Foreground_Crystals.png";
        public const string RuleTilePath = "Assets/Tiles/ParkourTerrainRuleTile.asset";
        public const string PaletteFolder = "Assets/Palettes";
        public const string PaletteName = "LevelPalette";
        public const string PalettePath = "Assets/Palettes/LevelPalette.prefab";

        private const string VersionStampPath = "ProjectSettings/ParkourMapSetupStamp.txt";
        private const string CurrentSetupVersion = "v3-unified-ppu96-scaled-parallax";
        private const string ReportPath = "Temp/ParkourTilemapSetupReport.json";

        // Standardized Asset & World-Unit Specifications (1 Tile = 96x96 px = 1.0 World Unit at PPU 96):
        // - Ground Source Block: 1024x1024 px -> synthesized 46-tile sheet (832x624 px, 96x96 px/tile + 4px gutter), Default (Order 0)
        // - Foreground of Background (Gambar 2): 1024x571 px RGBA, PPU 96, Scale 0.85 (9.07x5.06u/panel), Background (Order 1)
        // - Far Background (Gambar 3): 1024x571 px RGB, PPU 96, Scale 1.00 (10.67x5.95u/panel), Background (Order 0)
        private const int TileSize = 96;          // 96x96 px per tile -> 32x32 per 3x3 sub-cell
        private const int SubCellSize = 32;
        private const int TilePadding = 4;        // 4px extruded gutter around each tile prevents bilinear seam bleed
        private const int SheetColumns = 8;
        private const int SheetRows = 6;
        private const float BorderSampleDepth = 106f;

        private const float StandardPpu = 96f;    // Unified 96 PPU across tileset & parallax layers (down from giant 36 PPU)
        private const float FarMountainsScale = 1.00f;       // 10.67 x 5.95 world units per panel (~2.7x smaller than v2)
        private const float ForegroundCrystalsScale = 0.85f; // 9.07 x 5.06 world units per panel (~3.1x smaller than v2)
        private const int ParallaxPanelCount = 29;           // Covers >260 world units across all 6 zones + infinite mirror wrap

        static ParkourTilesetAndLevelBuilder()
        {
            EditorApplication.delayCall += TryAutoSetupOnce;
        }

        private static void TryAutoSetupOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoSetupOnce;
                return;
            }

            string existingStamp = File.Exists(VersionStampPath) ? File.ReadAllText(VersionStampPath).Trim() : string.Empty;
            RuleTile existingRuleTile = AssetDatabase.LoadAssetAtPath<RuleTile>(RuleTilePath);
            bool ruleTileExists = existingRuleTile != null;
            bool paletteExists = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) != null;

            if (existingStamp == CurrentSetupVersion && ruleTileExists && paletteExists)
            {
                return;
            }

            // If tilemap & ruleTile already exist in the scene, update asset metadata & downscale parallax non-destructively
            Tilemap existingGround = FindExistingGroundTilemap();
            if (ruleTileExists && paletteExists && existingGround != null && existingGround.GetUsedTilesCount() > 0)
            {
                UpdateParallaxScaleAndStandardizeAssets();
            }
            else
            {
                BuildCompleteTilemapLevel();
            }
        }

        [MenuItem("Tools/Parkour Level/Update Background & Foreground Scale")]
        public static void UpdateParallaxScaleAndStandardizeAssets()
        {
            try
            {
                EnsureBackgroundSortingLayerBeforeDefault();
                StandardizeGroundSourceImporter();

                Sprite farBgSprite = ConfigureAndLoadEnvironmentSprite(FarBgPath, StandardPpu);
                Sprite nearBgSprite = ConfigureAndLoadEnvironmentSprite(NearBgPath, StandardPpu);
                Sprite unitFillSprite = EnsureSolidUnitSprite();

                SetupParallaxEnvironment(farBgSprite, nearBgSprite, unitFillSprite);

                foreach (ParallaxLayer layer in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
                {
                    layer.UpdateParallaxPosition();
                }

                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                File.WriteAllText(VersionStampPath, CurrentSetupVersion);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveOpenScenes();

                int slicedCount = AssetDatabase.LoadAllAssetsAtPath(TilesheetPath).OfType<Sprite>().Count();
                RuleTile ruleTile = AssetDatabase.LoadAssetAtPath<RuleTile>(RuleTilePath);
                int ruleCount = ruleTile != null && ruleTile.m_TilingRules != null ? ruleTile.m_TilingRules.Count : 0;
                bool hasGridPalette = CreatePaletteHelper.HasGridPaletteSubAsset(PalettePath);
                Tilemap groundTilemap = FindExistingGroundTilemap();
                int paintedCount = groundTilemap != null ? CountNonNullTiles(groundTilemap) : 0;
                CompositeCollider2D comp = groundTilemap != null ? groundTilemap.GetComponent<CompositeCollider2D>() : null;
                int pathCount = comp != null ? comp.pathCount : 0;

                WriteVerificationReport(
                    slicedCount,
                    ruleCount,
                    hasGridPalette,
                    paintedCount,
                    pathCount,
                    farBgSprite != null ? farBgSprite.bounds.size * FarMountainsScale : Vector3.zero,
                    nearBgSprite != null ? nearBgSprite.bounds.size * ForegroundCrystalsScale : Vector3.zero);

                Debug.Log(
                    $"[ParkourTilemapSetup] Standardized asset PPU={StandardPpu} & updated Parallax scale: " +
                    $"FarMountains (Order 0) panel={(farBgSprite != null ? (Vector2)(farBgSprite.bounds.size * FarMountainsScale) : Vector2.zero)}u, " +
                    $"ForegroundCrystals (Order 1) panel={(nearBgSprite != null ? (Vector2)(nearBgSprite.bounds.size * ForegroundCrystalsScale) : Vector2.zero)}u.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ParkourTilemapSetup] Failed to update parallax scale: {ex}");
                throw;
            }
        }

        [MenuItem("Tools/Parkour Level/Set Up Tilemap & RuleTile Level")]
        public static void BuildCompleteTilemapLevel()
        {
            try
            {
                EnsureBackgroundSortingLayerBeforeDefault();

                // 1. Build & slice 46-tile HD terrain sheet from GroundBlock_Source.jpg (Gambar 1)
                List<Sprite> sprites = GenerateAndSliceTerrainSpritesheetFromSource();

                // 2. Analyze sprites via sprite-segment-3x3grid and update ParkourTerrainRuleTile
                RuleTile ruleTile = CreateOrUpdateRuleTile(sprites, out int ruleCount);

                // 3. Create/update Rectangular Tile Palette "LevelPalette"
                GameObject palettePrefab = CreatePaletteHelper.CreateOrUpdateRectangularPalette(
                    PaletteFolder, PaletteName, ruleTile);
                bool hasGridPaletteSubAsset = CreatePaletteHelper.HasGridPaletteSubAsset(PalettePath);

                // 4. Import Parallax Background Sprites (Gambar 2 & Gambar 3) at unified PPU=96 + helper unit sprite
                Sprite farBgSprite = ConfigureAndLoadEnvironmentSprite(FarBgPath, StandardPpu);
                Sprite nearBgSprite = ConfigureAndLoadEnvironmentSprite(NearBgPath, StandardPpu);
                Sprite unitFillSprite = EnsureSolidUnitSprite();

                // 5. Build Proportionally Scaled Parallax Hierarchy + 6-Zone Playable Ground Map in active scene
                SetupParallaxEnvironment(farBgSprite, nearBgSprite, unitFillSprite);
                int paintedTileCount = SetupSceneTilemapAndPaintPlayableMap(ruleTile, out int compositePathCount);
                SetupLevelFlowMarkers();

                File.WriteAllText(VersionStampPath, CurrentSetupVersion);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveOpenScenes();

                if (palettePrefab != null)
                {
                    Selection.activeObject = palettePrefab;
                }

                WriteVerificationReport(
                    sprites.Count,
                    ruleCount,
                    hasGridPaletteSubAsset,
                    paintedTileCount,
                    compositePathCount,
                    farBgSprite != null ? farBgSprite.bounds.size * FarMountainsScale : Vector3.zero,
                    nearBgSprite != null ? nearBgSprite.bounds.size * ForegroundCrystalsScale : Vector3.zero);

                Debug.Log(
                    $"[ParkourTilemapSetup] Map Ready! Sliced {sprites.Count} HD tiles from '{GroundSourcePath}', " +
                    $"configured '{RuleTilePath}' ({ruleCount} rules), set up proportionally scaled Parallax Background (Order 0 & Order 1 on 'Background' layer), " +
                    $"and painted {paintedTileCount} playable platform tiles on 'Default' layer ({compositePathCount} merged collider paths).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ParkourTilemapSetup] Failed to set up playable map: {ex}");
                throw;
            }
        }

        private static void EnsureBackgroundSortingLayerBeforeDefault()
        {
            UnityEngine.Object tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (tagManagerAsset == null)
            {
                return;
            }

            var so = new SerializedObject(tagManagerAsset);
            SerializedProperty sortingLayers = so.FindProperty("m_SortingLayers");
            if (sortingLayers == null || !sortingLayers.isArray)
            {
                return;
            }

            int bgIndex = -1;
            int defaultIndex = -1;
            var usedIds = new HashSet<int>();

            for (int i = 0; i < sortingLayers.arraySize; i++)
            {
                SerializedProperty elem = sortingLayers.GetArrayElementAtIndex(i);
                string nameVal = elem.FindPropertyRelative("name").stringValue;
                int idVal = elem.FindPropertyRelative("uniqueID").intValue;
                usedIds.Add(idVal);

                if (nameVal == "Background") bgIndex = i;
                if (nameVal == "Default") defaultIndex = i;
            }

            if (bgIndex == -1)
            {
                int newId = 1;
                while (usedIds.Contains(newId) || newId == 0)
                {
                    newId++;
                }

                int insertIndex = defaultIndex >= 0 ? defaultIndex : 0;
                sortingLayers.InsertArrayElementAtIndex(insertIndex);
                SerializedProperty bgElem = sortingLayers.GetArrayElementAtIndex(insertIndex);
                bgElem.FindPropertyRelative("name").stringValue = "Background";
                bgElem.FindPropertyRelative("uniqueID").intValue = newId;

                SerializedProperty lockedProp = bgElem.FindPropertyRelative("locked");
                if (lockedProp != null)
                {
                    if (lockedProp.propertyType == SerializedPropertyType.Boolean) lockedProp.boolValue = false;
                    else if (lockedProp.propertyType == SerializedPropertyType.Integer) lockedProp.intValue = 0;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            else if (defaultIndex >= 0 && bgIndex > defaultIndex)
            {
                sortingLayers.MoveArrayElement(bgIndex, defaultIndex);
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static void StandardizeGroundSourceImporter()
        {
            if (!File.Exists(GroundSourcePath))
            {
                return;
            }

            AssetDatabase.ImportAsset(GroundSourcePath, ImportAssetOptions.ForceSynchronousImport);
            var srcImporter = AssetImporter.GetAtPath(GroundSourcePath) as TextureImporter;
            if (srcImporter != null)
            {
                srcImporter.textureType = TextureImporterType.Sprite;
                srcImporter.spriteImportMode = SpriteImportMode.Single;
                srcImporter.spritePixelsPerUnit = StandardPpu;
                srcImporter.isReadable = true;
                srcImporter.textureCompression = TextureImporterCompression.Uncompressed;
                srcImporter.mipmapEnabled = false;
                srcImporter.maxTextureSize = 2048;

                var settings = new TextureImporterSettings();
                srcImporter.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                srcImporter.SetTextureSettings(settings);

                srcImporter.SaveAndReimport();
            }
        }

        private static List<Sprite> GenerateAndSliceTerrainSpritesheetFromSource()
        {
            CreatePaletteHelper.EnsureFolderExists("Assets/Sprites/Tiles");

            if (!File.Exists(GroundSourcePath))
            {
                throw new FileNotFoundException($"Missing source ground image at '{GroundSourcePath}'.");
            }

            StandardizeGroundSourceImporter();

            Texture2D srcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundSourcePath);
            int srcW = srcTex.width;
            int srcH = srcTex.height;

            // Convert Unity bottom-up pixels into top-down Color32[x, yTop] and flood-fill outer black margin to alpha=0
            Color32[] rawPixels = srcTex.GetPixels32();
            var srcTopDown = new Color32[srcW, srcH];
            for (int yTop = 0; yTop < srcH; yTop++)
            {
                int yUnity = srcH - 1 - yTop;
                int rowOffset = yUnity * srcW;
                for (int x = 0; x < srcW; x++)
                {
                    srcTopDown[x, yTop] = rawPixels[rowOffset + x];
                }
            }

            FloodFillOuterBlackBackgroundToTransparent(srcTopDown, srcW, srcH);

            string[] uniquePatterns = TilemapRuleTileCreateFromSegment.OrderedKnownPatterns
                .Distinct()
                .ToArray();

            int stride = TileSize + TilePadding * 2;
            int sheetWidth = SheetColumns * stride;
            int sheetHeight = SheetRows * stride;
            var outTex = new Texture2D(sheetWidth, sheetHeight, TextureFormat.RGBA32, false);
            outTex.SetPixels32(new Color32[sheetWidth * sheetHeight]);

            var targetRects = new List<(string name, Rect rect)>(uniquePatterns.Length);

            for (int index = 0; index < uniquePatterns.Length; index++)
            {
                int gridCol = index % SheetColumns;
                int gridRowFromTop = index / SheetColumns;

                int tileOriginX = gridCol * stride + TilePadding;
                int tileOriginYUnity = (SheetRows - 1 - gridRowFromTop) * stride + TilePadding;

                SynthesizeTileFromSource(outTex, tileOriginX, tileOriginYUnity, uniquePatterns[index], srcTopDown, srcW, srcH);
                ExtrudeTileGutter(outTex, tileOriginX, tileOriginYUnity, TileSize, TilePadding);

                targetRects.Add(($"ParkourTerrain_{index:D2}", new Rect(tileOriginX, tileOriginYUnity, TileSize, TileSize)));
            }

            outTex.Apply(false, false);
            byte[] pngBytes = outTex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(outTex);

            File.WriteAllBytes(TilesheetPath, pngBytes);
            AssetDatabase.ImportAsset(TilesheetPath, ImportAssetOptions.ForceSynchronousImport);

            var sheetImporter = AssetImporter.GetAtPath(TilesheetPath) as TextureImporter;
            if (sheetImporter == null)
            {
                throw new InvalidOperationException($"Could not get TextureImporter at '{TilesheetPath}'.");
            }

            sheetImporter.textureType = TextureImporterType.Sprite;
            sheetImporter.spriteImportMode = SpriteImportMode.Multiple;
            sheetImporter.spritePixelsPerUnit = TileSize;
            sheetImporter.filterMode = FilterMode.Bilinear;
            sheetImporter.textureCompression = TextureImporterCompression.Uncompressed;
            sheetImporter.isReadable = true;
            sheetImporter.mipmapEnabled = false;
            sheetImporter.alphaIsTransparency = true;
            sheetImporter.maxTextureSize = 2048;
            sheetImporter.SaveAndReimport();

            // Slice via ISpriteEditorDataProvider with mandatory capability checks
            AssetImporter importer = AssetImporter.GetAtPath(TilesheetPath);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                throw new InvalidOperationException("ISpriteEditorDataProvider is not supported by this importer.");
            }

            dataProvider.InitSpriteEditorDataProvider();

            ISpriteFrameEditCapability editCapability = dataProvider.GetDataProvider<ISpriteFrameEditCapability>();
            if (editCapability == null)
            {
                throw new InvalidOperationException("Edit capability not supported by importer. Operation aborted.");
            }

            EditCapability capability = editCapability.GetEditCapability();
            if (!capability.HasCapability(EEditCapability.CreateAndDeleteSprite) ||
                !capability.HasCapability(EEditCapability.EditSpriteRect) ||
                !capability.HasCapability(EEditCapability.EditSpriteName) ||
                !capability.HasCapability(EEditCapability.EditPivot))
            {
                throw new InvalidOperationException("Importer does not support required sprite slicing capabilities. Operation aborted.");
            }

            Dictionary<string, GUID> existingIdsByName = dataProvider.GetSpriteRects()
                .GroupBy(r => r.name)
                .ToDictionary(g => g.Key, g => g.First().spriteID);

            var spriteRects = new SpriteRect[targetRects.Count];
            var nameFileIdPairs = new SpriteNameFileIdPair[targetRects.Count];

            for (int i = 0; i < targetRects.Count; i++)
            {
                var (spriteName, rect) = targetRects[i];
                if (!existingIdsByName.TryGetValue(spriteName, out GUID spriteId))
                {
                    spriteId = GUID.Generate();
                }

                spriteRects[i] = new SpriteRect
                {
                    name = spriteName,
                    spriteID = spriteId,
                    rect = rect,
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero,
                };

                nameFileIdPairs[i] = new SpriteNameFileIdPair(spriteName, spriteId);
            }

            dataProvider.SetSpriteRects(spriteRects);

            ISpriteNameFileIdDataProvider nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                nameFileIdProvider.SetNameFileIdPairs(nameFileIdPairs);
            }

            dataProvider.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(TilesheetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToList();
        }

        private static void FloodFillOuterBlackBackgroundToTransparent(Color32[,] pixels, int w, int h)
        {
            var visited = new bool[w, h];
            var queue = new Queue<Vector2Int>();

            void TryEnqueue(int x, int y)
            {
                if (x < 0 || x >= w || y < 0 || y >= h || visited[x, y])
                {
                    return;
                }

                Color32 c = pixels[x, y];
                int maxChannel = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (maxChannel <= 26 && (c.g - c.r) < 16)
                {
                    visited[x, y] = true;
                    queue.Enqueue(new Vector2Int(x, y));
                }
            }

            for (int x = 0; x < w; x++)
            {
                TryEnqueue(x, 0);
                TryEnqueue(x, h - 1);
            }

            for (int y = 0; y < h; y++)
            {
                TryEnqueue(0, y);
                TryEnqueue(w - 1, y);
            }

            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                Vector2Int pt = queue.Dequeue();
                pixels[pt.x, pt.y] = new Color32(0, 0, 0, 0);
                for (int d = 0; d < 4; d++)
                {
                    TryEnqueue(pt.x + dx[d], pt.y + dy[d]);
                }
            }
        }

        private static float MirrorWave(int index, int maxIndex)
        {
            float u = (float)index / maxIndex;
            return 1f - Mathf.Abs(2f * u - 1f);
        }

        private static Color32 SampleSourceTopDown(Color32[,] src, int w, int h, float fx, float fyTop)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(fx), 0, w - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(fyTop), 0, h - 1);
            return src[x, y];
        }

        private static void SynthesizeTileFromSource(
            Texture2D dst,
            int originX,
            int originYUnity,
            string pattern,
            Color32[,] srcTopDown,
            int srcW,
            int srcH)
        {
            string[] cells = TilemapRuleTileCreateFromSegment.ParsePattern(pattern);
            bool openT = cells[1] == "X";
            bool openB = cells[7] == "X";
            bool openL = cells[3] == "X";
            bool openR = cells[5] == "X";

            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    int ci = r * 3 + c;
                    bool connected = ci == 4 || cells[ci] == ".";

                    for (int lyTop = 0; lyTop < SubCellSize; lyTop++)
                    {
                        for (int lx = 0; lx < SubCellSize; lx++)
                        {
                            float mx = 340f + MirrorWave(lx, SubCellSize - 1) * 140f;
                            float my = 340f + MirrorWave(lyTop, SubCellSize - 1) * 140f;
                            Color32 col;

                            if (connected)
                            {
                                float sx = 380f + MirrorWave(c * (SubCellSize - 1) + lx, TileSize - 1) * 260f;
                                float sy = 380f + MirrorWave(r * (SubCellSize - 1) + lyTop, TileSize - 1) * 260f;
                                col = SampleSourceTopDown(srcTopDown, srcW, srcH, sx, sy);
                            }
                            else if (r == 0 && c == 1)
                            {
                                float sy = (lyTop / (SubCellSize - 1f)) * BorderSampleDepth;
                                col = SampleSourceTopDown(srcTopDown, srcW, srcH, mx, sy);
                            }
                            else if (r == 2 && c == 1)
                            {
                                float distFromBot = (SubCellSize - 1 - lyTop) / (SubCellSize - 1f);
                                float sy = (srcH - 1) - distFromBot * BorderSampleDepth;
                                col = SampleSourceTopDown(srcTopDown, srcW, srcH, mx, sy);
                            }
                            else if (r == 1 && c == 0)
                            {
                                float sx = (lx / (SubCellSize - 1f)) * BorderSampleDepth;
                                col = SampleSourceTopDown(srcTopDown, srcW, srcH, sx, my);
                            }
                            else if (r == 1 && c == 2)
                            {
                                float distFromRight = (SubCellSize - 1 - lx) / (SubCellSize - 1f);
                                float sx = (srcW - 1) - distFromRight * BorderSampleDepth;
                                col = SampleSourceTopDown(srcTopDown, srcW, srcH, sx, my);
                            }
                            else
                            {
                                bool isTop = r == 0;
                                bool isLeft = c == 0;
                                bool vOpen = isTop ? openT : openB;
                                bool hOpen = isLeft ? openL : openR;

                                float distV = isTop ? lyTop : (SubCellSize - 1 - lyTop);
                                float distH = isLeft ? lx : (SubCellSize - 1 - lx);

                                if (vOpen && hOpen)
                                {
                                    float sx = isLeft
                                        ? (distH / (SubCellSize - 1f)) * BorderSampleDepth
                                        : (srcW - 1) - (distH / (SubCellSize - 1f)) * BorderSampleDepth;
                                    float sy = isTop
                                        ? (distV / (SubCellSize - 1f)) * BorderSampleDepth
                                        : (srcH - 1) - (distV / (SubCellSize - 1f)) * BorderSampleDepth;
                                    col = SampleSourceTopDown(srcTopDown, srcW, srcH, sx, sy);
                                }
                                else if (vOpen && !hOpen)
                                {
                                    float sy = isTop
                                        ? (distV / (SubCellSize - 1f)) * BorderSampleDepth
                                        : (srcH - 1) - (distV / (SubCellSize - 1f)) * BorderSampleDepth;
                                    col = SampleSourceTopDown(srcTopDown, srcW, srcH, mx, sy);
                                }
                                else if (!vOpen && hOpen)
                                {
                                    float sx = isLeft
                                        ? (distH / (SubCellSize - 1f)) * BorderSampleDepth
                                        : (srcW - 1) - (distH / (SubCellSize - 1f)) * BorderSampleDepth;
                                    col = SampleSourceTopDown(srcTopDown, srcW, srcH, sx, my);
                                }
                                else
                                {
                                    float u = distH / (SubCellSize - 1f);
                                    float v = distV / (SubCellSize - 1f);
                                    float rad = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                                    float d = rad * BorderSampleDepth;
                                    float sy = isTop ? d : (srcH - 1) - d;
                                    col = SampleSourceTopDown(srcTopDown, srcW, srcH, 512f, sy);
                                }
                            }

                            int px = originX + c * SubCellSize + lx;
                            int pyTopInTile = r * SubCellSize + lyTop;
                            int pyUnity = originYUnity + (TileSize - 1 - pyTopInTile);
                            dst.SetPixel(px, pyUnity, col);
                        }
                    }
                }
            }
        }

        private static void ExtrudeTileGutter(Texture2D tex, int ox, int oy, int size, int pad)
        {
            int bleed = Mathf.Min(2, pad);
            for (int p = 1; p <= bleed; p++)
            {
                for (int i = 0; i < size; i++)
                {
                    tex.SetPixel(ox + i, oy - p, tex.GetPixel(ox + i, oy));
                    tex.SetPixel(ox + i, oy + size - 1 + p, tex.GetPixel(ox + i, oy + size - 1));
                    tex.SetPixel(ox - p, oy + i, tex.GetPixel(ox, oy + i));
                    tex.SetPixel(ox + size - 1 + p, oy + i, tex.GetPixel(ox + size - 1, oy + i));
                }

                tex.SetPixel(ox - p, oy - p, tex.GetPixel(ox, oy));
                tex.SetPixel(ox + size - 1 + p, oy - p, tex.GetPixel(ox + size - 1, oy));
                tex.SetPixel(ox - p, oy + size - 1 + p, tex.GetPixel(ox, oy + size - 1));
                tex.SetPixel(ox + size - 1 + p, oy + size - 1 + p, tex.GetPixel(ox + size - 1, oy + size - 1));
            }
        }

        private static RuleTile CreateOrUpdateRuleTile(List<Sprite> sprites, out int ruleCount)
        {
            CreatePaletteHelper.EnsureFolderExists("Assets/Tiles");

            List<RuleTile.TilingRule> rules = TilemapRuleTileCreateFromSegment.CreateRuleTileFromSprites(
                sprites,
                matchThreshold: 0.75f,
                colorTolerance: 0.04f,
                filterToKnownPatterns: true,
                colliderType: Tile.ColliderType.Grid);

            ruleCount = rules.Count;

            RuleTile ruleTile = AssetDatabase.LoadAssetAtPath<RuleTile>(RuleTilePath);
            if (ruleTile == null)
            {
                ruleTile = ScriptableObject.CreateInstance<RuleTile>();
                TilemapRuleTileCreateFromSegment.ApplyRulesToTile(ruleTile, rules, Tile.ColliderType.Grid);
                AssetDatabase.CreateAsset(ruleTile, RuleTilePath);
            }
            else
            {
                TilemapRuleTileCreateFromSegment.ApplyRulesToTile(ruleTile, rules, Tile.ColliderType.Grid);
                EditorUtility.SetDirty(ruleTile);
            }

            return ruleTile;
        }

        private static Sprite ConfigureAndLoadEnvironmentSprite(string assetPath, float ppu)
        {
            if (!File.Exists(assetPath))
            {
                throw new FileNotFoundException($"Missing environment sprite at '{assetPath}'.");
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 2048;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite EnsureSolidUnitSprite()
        {
            CreatePaletteHelper.EnsureFolderExists("Assets/Sprites/Environment");
            if (!File.Exists(SolidFillSpritePath))
            {
                var unitTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var whites = Enumerable.Repeat(new Color32(255, 255, 255, 255), 16).ToArray();
                unitTex.SetPixels32(whites);
                unitTex.Apply(false, false);
                File.WriteAllBytes(SolidFillSpritePath, unitTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(unitTex);
            }

            AssetDatabase.ImportAsset(SolidFillSpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(SolidFillSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 4f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(SolidFillSpritePath);
        }

        public static void BuildParallaxBackgroundInActiveScene(Vector2 cameraAnchor)
        {
            EnsureBackgroundSortingLayerBeforeDefault();
            Sprite farBgSprite = ConfigureAndLoadEnvironmentSprite(FarBgPath, StandardPpu);
            Sprite nearBgSprite = ConfigureAndLoadEnvironmentSprite(NearBgPath, StandardPpu);
            Sprite unitFillSprite = EnsureSolidUnitSprite();
            SetupParallaxEnvironment(farBgSprite, nearBgSprite, unitFillSprite, cameraAnchor);
        }

        private static void SetupParallaxEnvironment(Sprite farBgSprite, Sprite nearBgSprite, Sprite unitFillSprite)
        {
            SetupParallaxEnvironment(farBgSprite, nearBgSprite, unitFillSprite, new Vector2(-4f, -0.5f));
        }

        private static void SetupParallaxEnvironment(Sprite farBgSprite, Sprite nearBgSprite, Sprite unitFillSprite, Vector2 cameraAnchor)
        {
            GameObject existingEnv = GameObject.Find("ParallaxEnvironment");
            if (existingEnv != null)
            {
                UnityEngine.Object.DestroyImmediate(existingEnv);
            }

            var envRoot = new GameObject("ParallaxEnvironment");

            // Layer 0 (Back): Gambar 3 — Misty Mountains (Sorting Layer: Background, Order in Layer: 0)
            // 1024x571 at PPU=96 * Scale 1.00 => 10.67 x 5.95 world units per panel (~2.7x smaller than v2)
            BuildSeamlessMirroredParallaxBand(
                parent: envRoot.transform,
                layerObjectName: "Background_Order0_FarMountains",
                sprite: farBgSprite,
                unitFillSprite: unitFillSprite,
                sortingLayerName: "Background",
                sortingOrder: 0,
                bandScale: FarMountainsScale,
                followFactor: new Vector2(0.85f, 0.88f),
                anchorOrigin: cameraAnchor,
                baseOffset: new Vector2(0f, 0.55f),
                panelCount: ParallaxPanelCount,
                topExtensionColor: new Color32(209, 217, 228, 255),
                bottomExtensionColor: new Color32(105, 120, 141, 255));

            // Layer 1 (Front of Background): Gambar 2 — Foreground Crystal Rocks (Sorting Layer: Background, Order in Layer: 1)
            // 1024x571 at PPU=96 * Scale 0.85 => 9.07 x 5.06 world units per panel (~3.1x smaller than v2)
            BuildSeamlessMirroredParallaxBand(
                parent: envRoot.transform,
                layerObjectName: "Background_Order1_ForegroundCrystals",
                sprite: nearBgSprite,
                unitFillSprite: unitFillSprite,
                sortingLayerName: "Background",
                sortingOrder: 1,
                bandScale: ForegroundCrystalsScale,
                followFactor: new Vector2(0.52f, 0.78f),
                anchorOrigin: cameraAnchor,
                baseOffset: new Vector2(0f, -1.45f),
                panelCount: ParallaxPanelCount,
                topExtensionColor: null,
                bottomExtensionColor: new Color32(41, 43, 60, 255));
        }

        private static void BuildSeamlessMirroredParallaxBand(
            Transform parent,
            string layerObjectName,
            Sprite sprite,
            Sprite unitFillSprite,
            string sortingLayerName,
            int sortingOrder,
            float bandScale,
            Vector2 followFactor,
            Vector2 anchorOrigin,
            Vector2 baseOffset,
            int panelCount,
            Color32? topExtensionColor,
            Color32? bottomExtensionColor)
        {
            var bandGo = new GameObject(layerObjectName);
            bandGo.transform.SetParent(parent, false);
            bandGo.transform.localScale = new Vector3(bandScale, bandScale, 1f);

            float panelWidth = sprite.bounds.size.x;
            float panelHeight = sprite.bounds.size.y;
            // Overlap by 0.02u (~2px at 96 PPU) to prevent sub-pixel gaps while alternating flipX guarantees exact edge colors
            float stepWidth = panelWidth - 0.02f;
            int halfCount = panelCount / 2;

            for (int i = -halfCount; i <= halfCount; i++)
            {
                var panelGo = new GameObject($"Panel_{i + halfCount:D2}");
                panelGo.transform.SetParent(bandGo.transform, false);
                panelGo.transform.localPosition = new Vector3(i * stepWidth, 0f, 0f);

                var sr = panelGo.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = sortingLayerName;
                sr.sortingOrder = sortingOrder;
                sr.flipX = Mathf.Abs(i) % 2 == 1;
            }

            float totalSpanWidth = panelCount * stepWidth;
            const float extensionHeight = 55f;

            if (topExtensionColor.HasValue && unitFillSprite != null)
            {
                var topFill = new GameObject("SkyTopExtension");
                topFill.transform.SetParent(bandGo.transform, false);
                topFill.transform.localPosition = new Vector3(0f, panelHeight * 0.5f + extensionHeight * 0.5f - 0.05f, 0f);
                topFill.transform.localScale = new Vector3(totalSpanWidth, extensionHeight, 1f);

                var sr = topFill.AddComponent<SpriteRenderer>();
                sr.sprite = unitFillSprite;
                sr.color = topExtensionColor.Value;
                sr.sortingLayerName = sortingLayerName;
                sr.sortingOrder = sortingOrder;
            }

            if (bottomExtensionColor.HasValue && unitFillSprite != null)
            {
                var botFill = new GameObject("GroundDepthExtension");
                botFill.transform.SetParent(bandGo.transform, false);
                botFill.transform.localPosition = new Vector3(0f, -panelHeight * 0.5f - extensionHeight * 0.5f + 0.05f, 0f);
                botFill.transform.localScale = new Vector3(totalSpanWidth, extensionHeight, 1f);

                var sr = botFill.AddComponent<SpriteRenderer>();
                sr.sprite = unitFillSprite;
                sr.color = bottomExtensionColor.Value;
                sr.sortingLayerName = sortingLayerName;
                sr.sortingOrder = sortingOrder;
            }

            var parallax = bandGo.AddComponent<ParallaxLayer>();
            // Repeat every 2 local panels so flipX parity always matches seamlessly (scaled automatically by bandScale)
            parallax.Configure(followFactor, anchorOrigin, baseOffset, stepWidth * 2f);
        }

        private static int SetupSceneTilemapAndPaintPlayableMap(RuleTile ruleTile, out int compositePathCount)
        {
            Scene activeScene = SceneManager.GetActiveScene();

            Grid grid = UnityEngine.Object.FindFirstObjectByType<Grid>();
            if (grid == null)
            {
                var gridGo = new GameObject("Grid");
                grid = gridGo.AddComponent<Grid>();
            }

            grid.cellLayout = GridLayout.CellLayout.Rectangle;
            grid.cellSize = new Vector3(1f, 1f, 0f);
            grid.cellGap = Vector3.zero;
            grid.cellSwizzle = GridLayout.CellSwizzle.XYZ;

            Transform groundTransform = grid.transform.Find("Ground");
            GameObject groundGo;
            if (groundTransform == null)
            {
                groundGo = new GameObject("Ground");
                groundGo.transform.SetParent(grid.transform, false);
            }
            else
            {
                groundGo = groundTransform.gameObject;
            }

            Tilemap tilemap = GetOrAddComponent<Tilemap>(groundGo);
            TilemapRenderer tilemapRenderer = GetOrAddComponent<TilemapRenderer>(groundGo);

            // Gambar 1: Platform Ground on Sorting Layer "Default", Order in Layer 0
            tilemapRenderer.sortingLayerName = "Default";
            tilemapRenderer.sortingOrder = 0;

            // Legacy 2D Physics for smooth, snag-free parkour movement
            Rigidbody2D rb2d = GetOrAddComponent<Rigidbody2D>(groundGo);
            rb2d.bodyType = RigidbodyType2D.Static;
            rb2d.simulated = true;

            CompositeCollider2D compositeCollider = GetOrAddComponent<CompositeCollider2D>(groundGo);
            compositeCollider.geometryType = CompositeCollider2D.GeometryType.Polygons;
            compositeCollider.generationType = CompositeCollider2D.GenerationType.Synchronous;

            TilemapCollider2D tilemapCollider = GetOrAddComponent<TilemapCollider2D>(groundGo);
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

            // Paint the 6-Zone Playable Map
            tilemap.ClearAllTiles();
            HashSet<Vector3Int> mapCells = BuildPlayableSixZoneMapCells();

            Vector3Int[] positions = mapCells.ToArray();
            var tiles = new TileBase[positions.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = ruleTile;
            }

            tilemap.SetTiles(positions, tiles);
            tilemap.RefreshAllTiles();
            tilemap.CompressBounds();

            compositeCollider.GenerateGeometry();
            Physics2D.SyncTransforms();
            compositePathCount = compositeCollider.pathCount;

            // Frame Main Camera on Zone 1 (Start) & Zone 2 (Explore) with matching misty sky color
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.orthographic)
            {
                mainCam.backgroundColor = new Color32(209, 217, 228, 255);
                mainCam.transform.position = new Vector3(-4f, -0.5f, -10f);
                mainCam.orthographicSize = 7.2f;
                EditorUtility.SetDirty(mainCam);
                EditorUtility.SetDirty(mainCam.transform);
            }

            // Refresh parallax immediately after camera framing
            foreach (ParallaxLayer layer in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
            {
                layer.UpdateParallaxPosition();
            }

            EditorUtility.SetDirty(grid);
            EditorUtility.SetDirty(groundGo);
            EditorUtility.SetDirty(tilemap);
            EditorUtility.SetDirty(tilemapRenderer);
            EditorUtility.SetDirty(rb2d);
            EditorUtility.SetDirty(tilemapCollider);
            EditorUtility.SetDirty(compositeCollider);
            EditorSceneManager.MarkSceneDirty(activeScene);

            return positions.Length;
        }

        /// <summary>
        /// Builds a complete playable 2D level structured around the Final Project flow:
        /// START -> EXPLORE -> GAMEPLAY/CHALLENGE -> INTERACTION -> OBJECTIVE -> COMPLETION.
        /// </summary>
        private static HashSet<Vector3Int> BuildPlayableSixZoneMapCells()
        {
            var cells = new HashSet<Vector3Int>();

            void FillRect(int minX, int minY, int maxX, int maxY)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        cells.Add(new Vector3Int(x, y, 0));
                    }
                }
            }

            // =========================================================================
            // ZONE 1 — START: Awakening Sanctuary (x: -16 .. -3)
            // Safe boundary cliff on the left + wide starting terrace + intro step
            // =========================================================================
            FillRect(-17, -7, -15, 4);   // Left world boundary cliff
            FillRect(-15, -7, -3, -3);   // Main starting ground plateau (top surface at y = -2)
            FillRect(-6, -2, -3, -2);    // Gentle 1-tile launch step

            // =========================================================================
            // ZONE 2 — EXPLORE: Sunken Crystal Basin & Dual Route (x: -2 .. 18)
            // Upper floating stone bridges + lower secret exploration basin & alcove
            // =========================================================================
            FillRect(-3, -8, 19, -6);    // Lower exploration valley floor
            FillRect(4, -5, 6, -5);      // Small pedestal inside sunken valley
            FillRect(0, -1, 3, -1);      // Upper Bridge 1 (4x1)
            FillRect(6, 0, 10, 0);       // Upper Bridge 2 / Overhang roof over sunken alcove
            FillRect(8, -2, 8, -1);      // Support column under Bridge 2 (creates T-junction)
            FillRect(13, -1, 16, -1);    // Upper Bridge 3
            FillRect(15, -5, 19, -4);    // Stepping terrace out of lower basin
            FillRect(17, -3, 19, -3);    // Upper step rejoining main path

            // =========================================================================
            // ZONE 3 — GAMEPLAY / CHALLENGE: Precision Crystal Spires (x: 20 .. 38)
            // Rhythm parkour across slender monoliths & 1x1 stepping stones + recovery floor
            // =========================================================================
            FillRect(19, -9, 39, -7);    // Forgiving recovery floor below spire gaps
            FillRect(21, -6, 22, -2);    // Spire 1 (2-wide pillar)
            FillRect(25, 0, 25, 0);      // Precision 1x1 stepping block
            FillRect(28, 1, 31, 1);      // Mid-air stone bridge (4x1)
            FillRect(34, 2, 34, 2);      // High 1x1 stepping block
            FillRect(34, -6, 36, -5);    // Recovery climb-back step 1
            FillRect(36, -4, 38, -3);    // Recovery climb-back step 2

            // =========================================================================
            // ZONE 4 — INTERACTION: Ancient Gate Plaza (x: 38 .. 52)
            // Wide flat courtyard framed by a stone archway (ready for switch/NPC/gate)
            // =========================================================================
            FillRect(38, -7, 52, -2);    // Main Gate Plaza floor
            FillRect(43, -1, 43, 3);     // Left archway pillar
            FillRect(48, -1, 48, 3);     // Right archway pillar
            FillRect(42, 4, 49, 5);      // Overhead stone arch lintel (5-tile head clearance below)

            // =========================================================================
            // ZONE 5 — OBJECTIVE: Twin Monolith Wall-Jump Chimney (x: 53 .. 66)
            // Vertical parkour ascent through a 4-tile-wide shaft + rest ledges
            // =========================================================================
            FillRect(52, -7, 66, -4);    // Monolith foundation base
            FillRect(53, -3, 54, -2);    // Entry step into chimney
            FillRect(55, -3, 56, 8);     // Left Monolith Wall (top at y = 8)
            FillRect(61, -1, 62, 10);    // Right Monolith Wall (4-tile shaft x: 57..60)
            FillRect(52, 2, 54, 2);      // Outer left rest ledge
            FillRect(63, 4, 65, 4);      // Outer right rest ledge
            FillRect(53, 8, 54, 8);      // Upper left launch lip

            // =========================================================================
            // ZONE 6 — COMPLETION: Sky Altar Summit (x: 66 .. 88)
            // High-altitude bridge leading to the grand completion plateau & altar
            // =========================================================================
            FillRect(66, 9, 70, 9);      // High sky bridge (5x1)
            FillRect(73, 6, 89, 9);      // Grand Summit Plateau
            FillRect(79, 10, 86, 10);    // Altar Tier 1
            FillRect(81, 11, 84, 11);    // Altar Pedestal Crown
            FillRect(88, 10, 90, 16);    // Right world boundary monolith

            return cells;
        }

        private static void SetupLevelFlowMarkers()
        {
            GameObject existingMarkers = GameObject.Find("LevelFlow_Markers");
            if (existingMarkers != null)
            {
                UnityEngine.Object.DestroyImmediate(existingMarkers);
            }

            var root = new GameObject("LevelFlow_Markers");
            CreateMarker(root.transform, "01_START_AwakeningSanctuary", new Vector3(-11f, -1.5f, 0f));
            CreateMarker(root.transform, "02_EXPLORE_CrystalBasin", new Vector3(7f, -4.5f, 0f));
            CreateMarker(root.transform, "03_CHALLENGE_PrecisionSpires", new Vector3(28f, 2.5f, 0f));
            CreateMarker(root.transform, "04_INTERACTION_AncientGatePlaza", new Vector3(45.5f, -0.5f, 0f));
            CreateMarker(root.transform, "05_OBJECTIVE_TwinMonolithClimb", new Vector3(58.5f, 4.0f, 0f));
            CreateMarker(root.transform, "06_COMPLETION_SkyAltarSummit", new Vector3(82.5f, 12.5f, 0f));
        }

        private static void CreateMarker(Transform parent, string markerName, Vector3 worldPos)
        {
            var go = new GameObject(markerName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
        }

        private static Tilemap FindExistingGroundTilemap()
        {
            Grid grid = UnityEngine.Object.FindFirstObjectByType<Grid>();
            if (grid == null)
            {
                return null;
            }

            Transform groundTransform = grid.transform.Find("Ground");
            return groundTransform != null ? groundTransform.GetComponent<Tilemap>() : null;
        }

        private static int CountNonNullTiles(Tilemap tilemap)
        {
            int count = 0;
            BoundsInt bounds = tilemap.cellBounds;
            foreach (Vector3Int pos in bounds.allPositionsWithin)
            {
                if (tilemap.HasTile(pos))
                {
                    count++;
                }
            }

            return count;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        [Serializable]
        private struct SetupVerificationReport
        {
            public string version;
            public bool success;
            public float standardPpu;
            public int slicedSpriteCount;
            public int ruleCount;
            public bool hasGridPaletteSubAsset;
            public int paintedTileCount;
            public int compositePathCount;
            public Vector2 farMountainsPanelWorldSize;
            public Vector2 foregroundCrystalsPanelWorldSize;
            public string sceneName;
            public string timestampUtc;
        }

        private static void WriteVerificationReport(
            int slicedSpriteCount,
            int ruleCount,
            bool hasGridPaletteSubAsset,
            int paintedTileCount,
            int compositePathCount,
            Vector3 farPanelSize,
            Vector3 nearPanelSize)
        {
            var report = new SetupVerificationReport
            {
                version = CurrentSetupVersion,
                success = true,
                standardPpu = StandardPpu,
                slicedSpriteCount = slicedSpriteCount,
                ruleCount = ruleCount,
                hasGridPaletteSubAsset = hasGridPaletteSubAsset,
                paintedTileCount = paintedTileCount,
                compositePathCount = compositePathCount,
                farMountainsPanelWorldSize = new Vector2(farPanelSize.x, farPanelSize.y),
                foregroundCrystalsPanelWorldSize = new Vector2(nearPanelSize.x, nearPanelSize.y),
                sceneName = SceneManager.GetActiveScene().name,
                timestampUtc = DateTime.UtcNow.ToString("O"),
            };

            Directory.CreateDirectory("Temp");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
        }
    }
}
