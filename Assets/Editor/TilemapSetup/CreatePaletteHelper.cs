using System.Linq;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ParkourTilemapSetup
{
    /// <summary>
    /// Creates and populates a Rectangular Tile Palette using GridPaletteUtility.CreateNewPalette
    /// and verifies the GridPalette sub-asset.
    /// </summary>
    public static class CreatePaletteHelper
    {
        public static GameObject CreateOrUpdateRectangularPalette(
            string folderPath,
            string paletteName,
            TileBase defaultTileToPlace = null)
        {
            EnsureFolderExists(folderPath);
            string expectedPath = $"{folderPath}/{paletteName}.prefab";

            GameObject palettePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(expectedPath);
            if (palettePrefab == null)
            {
                palettePrefab = GridPaletteUtility.CreateNewPalette(
                    folderPath,
                    paletteName,
                    GridLayout.CellLayout.Rectangle,
                    GridPalette.CellSizing.Automatic,
                    new Vector3(1f, 1f, 0f),
                    GridLayout.CellSwizzle.XYZ,
                    TransparencySortMode.Default,
                    new Vector3(0f, 0f, 1f));
            }

            if (palettePrefab == null)
            {
                Debug.LogError($"Failed to create Tile Palette at {expectedPath}");
                return null;
            }

            string actualPath = AssetDatabase.GetAssetPath(palettePrefab);

            // Place the RuleTile onto the palette's Layer1 Tilemap so it is ready to paint immediately
            if (defaultTileToPlace != null)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(palettePrefab) as GameObject;
                if (instance != null)
                {
                    try
                    {
                        Tilemap paletteTilemap = instance.GetComponentInChildren<Tilemap>();
                        if (paletteTilemap != null)
                        {
                            paletteTilemap.SetTile(Vector3Int.zero, defaultTileToPlace);
                            paletteTilemap.CompressBounds();
                            PrefabUtility.ApplyPrefabInstance(instance, InteractionMode.AutomatedAction);
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(instance);
                    }
                }
            }

            // Post-creation guarantee: ensure GridPalette sub-asset exists on the Tile Palette asset
            EnsureGridPaletteSubAsset(actualPath, palettePrefab);

            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<GameObject>(actualPath);
        }

        public static bool HasGridPaletteSubAsset(string paletteAssetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(paletteAssetPath).OfType<GridPalette>().Any();
        }

        private static void EnsureGridPaletteSubAsset(string paletteAssetPath, GameObject palettePrefab)
        {
            if (HasGridPaletteSubAsset(paletteAssetPath))
            {
                return;
            }

            var gridPalette = ScriptableObject.CreateInstance<GridPalette>();
            gridPalette.name = "Palette Settings";
            gridPalette.cellSizing = GridPalette.CellSizing.Automatic;
            gridPalette.transparencySortMode = TransparencySortMode.Default;
            gridPalette.transparencySortAxis = new Vector3(0f, 0f, 1f);

            AssetDatabase.AddObjectToAsset(gridPalette, palettePrefab);
            EditorUtility.SetDirty(palettePrefab);
            AssetDatabase.ImportAsset(paletteAssetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        public static void EnsureFolderExists(string projectRelativeFolder)
        {
            string[] parts = projectRelativeFolder.Split('/');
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
    }
}
