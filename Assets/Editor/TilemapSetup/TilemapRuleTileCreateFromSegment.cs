using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ParkourTilemapSetup
{
    /// <summary>
    /// Creates RuleTile TilingRules by running sprite-segment-3x3grid analysis on sprites
    /// and mapping the resulting 3x3 text patterns to Unity RuleTile neighbor rules.
    /// </summary>
    public static class TilemapRuleTileCreateFromSegment
    {
        private static readonly Dictionary<int, Vector3Int> k_GridIndexToPosition = new()
        {
            { 0, new Vector3Int(-1, 1, 0) },   // Top-Left
            { 1, new Vector3Int(0, 1, 0) },    // Top
            { 2, new Vector3Int(1, 1, 0) },    // Top-Right
            { 3, new Vector3Int(-1, 0, 0) },   // Left
            // 4 is center, skipped
            { 5, new Vector3Int(1, 0, 0) },    // Right
            { 6, new Vector3Int(-1, -1, 0) },  // Bottom-Left
            { 7, new Vector3Int(0, -1, 0) },   // Bottom
            { 8, new Vector3Int(1, -1, 0) },   // Bottom-Right
        };

        /// <summary>
        /// The 47 standard Common Tile Patterns in canonical order.
        /// </summary>
        public static readonly string[] OrderedKnownPatterns =
        {
            ". . . / . * . / . . .",  // 00: Fully surrounded (inner tile)
            "X . . / . * . / . . .",  // 01: Top left corner missing
            ". . X / . * . / . . .",  // 02: Top right corner missing
            ". . . / . * . / X . .",  // 03: Bottom left corner missing
            ". . . / . * . / . . X",  // 04: Bottom right corner missing
            "X . X / . * . / . . .",  // 05: Top corners missing
            ". . . / . * . / X . X",  // 06: Bottom corners missing
            "X . . / . * . / X . .",  // 07: Left corners missing
            ". . X / . * . / . . X",  // 08: Right corners missing
            "X . . / . * . / . . X",  // 09: Top Left and Bottom Right diagonal corners missing
            ". . X / . * . / X . .",  // 10: Top Right and Bottom Left diagonal corners missing
            "X . X / . * . / X . .",  // 11: Top Left, Top Right and Bottom Left corners missing
            "X . X / . * . / . . X",  // 12: Top Left, Top Right and Bottom Right corners missing
            "X . . / . * . / X . X",  // 13: Top Left, Bottom Left and Bottom Right corners missing
            ". . X / . * . / X . X",  // 14: Top Right, Bottom Left and Bottom Right corners missing
            "X . X / . * . / X . X",  // 15: Cross Section
            "X X X / . * . / . . .",  // 16: Flat edge (Top surface exposed)
            ". . . / . * . / X X X",  // 17: Flat edge (Bottom ceiling exposed)
            ". . X / . * X / . . X",  // 18: Flat edge (Right wall exposed)
            "X . . / X * . / X . .",  // 19: Flat edge (Left wall exposed)
            "X X X / . * . / . . X",  // 20: L-Shape, Point Right
            ". . X / . * X / X . X",  // 21: L-Shape, Point Bottom
            "X . . / . * . / X X X",  // 22: L-Shape, Point Left
            "X . X / X * . / X . .",  // 23: L-Shape, Point Top
            "X X X / . * . / X . .",  // 24: L-Shape Inverse, Point Left
            "X . . / X * . / X . X",  // 25: L-Shape Inverse, Point Bottom
            ". . X / . * . / X X X",  // 26: L-Shape Inverse, Point Right
            "X . X / . * . / . . X",  // 27: L-Shape Inverse, Point Top (duplicate of 12 in spec, handled by HashSet)
            "X X X / . * . / X . X",  // 28: T-Shape, face down
            "X . X / . * . / X X X",  // 29: T-Shape, face top
            "X . X / . * X / X . X",  // 30: T-Shape, face left
            "X . X / X * . / X . X",  // 31: T-Shape, face right
            "X X X / . * . / X X X",  // 32: Horizontal bridge
            "X . X / X * X / X . X",  // 33: Vertical bridge
            "X X X / X * . / X . .",  // 34: Corner piece, Top-Left outer
            "X X X / . * X / . . X",  // 35: Corner piece, Top-Right outer
            ". . X / . * X / X X X",  // 36: Corner piece, Bottom-Right outer
            "X . . / X * . / X X X",  // 37: Corner piece, Bottom-Left outer
            "X X X / X * . / X . X",  // 38: Edge end, Bottom Right
            "X X X / . * X / X . X",  // 39: Edge end, Bottom Left
            "X . X / . * X / X X X",  // 40: Edge end, Top Left
            "X . X / X * . / X X X",  // 41: Edge end, Top Right
            "X X X / . * X / X X X",  // 42: Single isolated end, Right cap
            "X X X / X * . / X X X",  // 43: Single isolated end, Left cap
            "X . X / X * X / X X X",  // 44: Single isolated end, Bottom cap
            "X X X / X * X / X . X",  // 45: Single isolated end, Top cap
            "X X X / X * X / X X X",  // 46: Center (isolated single block)
        };

        private static readonly HashSet<string> k_KnownPatterns = new(OrderedKnownPatterns);

        public static List<RuleTile.TilingRule> CreateRuleTileFromSprites(
            IEnumerable<Sprite> sprites,
            float matchThreshold = 0.75f,
            float colorTolerance = 0.04f,
            bool filterToKnownPatterns = true,
            Tile.ColliderType colliderType = Tile.ColliderType.Grid)
        {
            var rules = new List<(RuleTile.TilingRule rule, int specificity, string pattern)>();
            var seenPatterns = new HashSet<string>();

            foreach (Sprite sprite in sprites)
            {
                // Step 1: Run sprite-segment-3x3grid first
                string pattern = SpriteSegment3x3Grid.AnalyzeSpriteGrid(sprite, matchThreshold, colorTolerance);

                // Step 2: Filter to known patterns
                if (filterToKnownPatterns && !k_KnownPatterns.Contains(pattern))
                {
                    Debug.Log($"Sprite '{sprite.name}' skipped (unknown pattern: {pattern})");
                    continue;
                }

                // Step 3: Deduplicate (keep first sprite per pattern)
                if (!seenPatterns.Add(pattern))
                {
                    continue;
                }

                // Step 4: Convert pattern to TilingRule
                var (rule, specificity) = CreateTilingRuleFromPattern(pattern, sprite, colliderType);
                rules.Add((rule, specificity, pattern));
            }

            // Sort by specificity descending (more 'This' rules evaluated first)
            rules.Sort((a, b) => b.specificity.CompareTo(a.specificity));

            return rules.Select(r => r.rule).ToList();
        }

        public static bool IsKnownPattern(string pattern) => k_KnownPatterns.Contains(pattern);

        public static (RuleTile.TilingRule rule, int specificity) CreateTilingRuleFromPattern(
            string pattern,
            Sprite sprite,
            Tile.ColliderType colliderType = Tile.ColliderType.Grid)
        {
            string[] cells = ParsePattern(pattern);
            var neighbors = new List<int>();
            var neighborPositions = new List<Vector3Int>();
            int specificity = 0;

            for (int i = 0; i < 9; i++)
            {
                if (i == 4)
                {
                    continue;
                }

                if (cells[i] == ".")
                {
                    neighbors.Add(RuleTile.TilingRuleOutput.Neighbor.This);
                    neighborPositions.Add(k_GridIndexToPosition[i]);
                    specificity++;
                }
            }

            var rule = new RuleTile.TilingRule
            {
                m_Neighbors = neighbors,
                m_NeighborPositions = neighborPositions,
                m_Sprites = new[] { sprite },
                m_Output = RuleTile.TilingRuleOutput.OutputSprite.Single,
                m_ColliderType = colliderType,
                m_RuleTransform = RuleTile.TilingRuleOutput.Transform.Fixed,
            };

            return (rule, specificity);
        }

        public static string[] ParsePattern(string pattern)
        {
            string[] rows = pattern.Split(new[] { " / " }, StringSplitOptions.None);
            if (rows.Length != 3)
            {
                throw new ArgumentException($"Pattern must have 3 rows, got {rows.Length}: {pattern}");
            }

            string[] cells = new string[9];
            for (int row = 0; row < 3; row++)
            {
                string[] rowCells = rows[row].Split(' ');
                if (rowCells.Length != 3)
                {
                    throw new ArgumentException($"Row {row} must have 3 cells, got {rowCells.Length}: {rows[row]}");
                }

                for (int col = 0; col < 3; col++)
                {
                    cells[row * 3 + col] = rowCells[col];
                }
            }

            return cells;
        }

        public static void ApplyRulesToTile(
            RuleTile ruleTile,
            List<RuleTile.TilingRule> rules,
            Tile.ColliderType defaultColliderType = Tile.ColliderType.Grid)
        {
            ruleTile.m_DefaultColliderType = defaultColliderType;
            ruleTile.m_TilingRules.Clear();
            ruleTile.m_TilingRules.AddRange(rules);

            if (rules.Count > 0 && rules[rules.Count - 1].m_Sprites.Length > 0)
            {
                ruleTile.m_DefaultSprite = rules[rules.Count - 1].m_Sprites[0];
            }

            ruleTile.UpdateNeighborPositions();
        }
    }
}
