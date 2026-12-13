using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ParkourTilemapSetup
{
    /// <summary>
    /// Segments a Sprite texture into a 3x3 grid and outputs a text pattern
    /// ("A B C / D * F / G H I") based on pixel color matching with the center cell.
    /// </summary>
    public static class SpriteSegment3x3Grid
    {
        public static string AnalyzeSpriteGrid(Sprite sprite, float matchThreshold = 0.75f, float colorTolerance = 0.04f)
        {
            Texture2D texture = sprite.texture;
            Rect rect = sprite.rect;

            int cellWidth = Mathf.Max(1, (int)(rect.width / 3f));
            int cellHeight = Mathf.Max(1, (int)(rect.height / 3f));

            int centerStartX = (int)rect.x + cellWidth;
            int centerStartY = (int)rect.y + cellHeight;
            Color centerColor = GetMajorityColor(texture, centerStartX, centerStartY, cellWidth, cellHeight);

            string[] symbols = new string[9];
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int cellIndex = row * 3 + col;
                    if (cellIndex == 4)
                    {
                        symbols[cellIndex] = "*";
                        continue;
                    }

                    int startX = (int)rect.x + col * cellWidth;
                    int startY = (int)rect.y + (2 - row) * cellHeight; // Flip Y for top-to-bottom output
                    float matchPercentage = GetColorMatchPercentage(
                        texture, startX, startY, cellWidth, cellHeight, centerColor, colorTolerance);

                    symbols[cellIndex] = matchPercentage >= matchThreshold ? "." : "X";
                }
            }

            return $"{symbols[0]} {symbols[1]} {symbols[2]} / {symbols[3]} {symbols[4]} {symbols[5]} / {symbols[6]} {symbols[7]} {symbols[8]}";
        }

        private static Color GetMajorityColor(Texture2D texture, int startX, int startY, int width, int height)
        {
            var colorCounts = new Dictionary<Color32, int>();

            for (int y = startY; y < startY + height; y++)
            {
                for (int x = startX; x < startX + width; x++)
                {
                    Color32 pixel = texture.GetPixel(x, y);
                    if (!colorCounts.TryGetValue(pixel, out int count))
                    {
                        colorCounts[pixel] = 1;
                    }
                    else
                    {
                        colorCounts[pixel] = count + 1;
                    }
                }
            }

            return colorCounts.OrderByDescending(kvp => kvp.Value).First().Key;
        }

        private static float GetColorMatchPercentage(
            Texture2D texture,
            int startX,
            int startY,
            int width,
            int height,
            Color targetColor,
            float colorTolerance)
        {
            int totalPixels = 0;
            int matchingPixels = 0;

            for (int y = startY; y < startY + height; y++)
            {
                for (int x = startX; x < startX + width; x++)
                {
                    totalPixels++;
                    Color pixel = texture.GetPixel(x, y);
                    if (ColorsMatch(pixel, targetColor, colorTolerance))
                    {
                        matchingPixels++;
                    }
                }
            }

            return totalPixels > 0 ? (float)matchingPixels / totalPixels : 0f;
        }

        private static bool ColorsMatch(Color a, Color b, float tolerance)
        {
            return Mathf.Abs(a.r - b.r) < tolerance &&
                   Mathf.Abs(a.g - b.g) < tolerance &&
                   Mathf.Abs(a.b - b.b) < tolerance;
        }
    }
}
