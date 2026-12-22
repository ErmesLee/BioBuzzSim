using System.IO;
using UnityEditor;
using UnityEngine;

public static class BioBuzzTextureFactory
{
    // Official AprilRobotics tag36h11 36-bit codewords for BIOBUZZ Hive Cells (IDs 30..45)
    private static readonly ulong[] Tag36h11_30To45 =
    {
        0x0000000e2cfda160UL, 0x00000002ff497c63UL, 0x000000047240671bUL, 0x00000005047a2e55UL,
        0x0000000635ca87c7UL, 0x0000000691254166UL, 0x000000068f43d94aUL, 0x00000006ef24bdb6UL,
        0x00000008cdd8f886UL, 0x00000009de96b718UL, 0x0000000aff6e5a8aUL, 0x0000000bae46f029UL,
        0x0000000d225b6d59UL, 0x0000000df8ba8c01UL, 0x0000000e3744a22fUL, 0x0000000fbb59375dUL
    };

    /// <summary>
    /// Creates interlocking EVA foam tile Albedo and Normal maps with subtle matte foam grain
    /// and realistic puzzle-tooth interlocking edge bevels.
    /// </summary>
    public static void CreateFoamTileTextures(string albedoPath, string normalPath, out Texture2D albedoTex, out Texture2D normalTex)
    {
        int size = 512;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float[,] height = new float[size, size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Multi-scale deterministic EVA foam grain
                float h1 = Hash2D(x, y);
                float h2 = Hash2D(x / 2, y / 2);
                float h3 = Hash2D(x / 4, y / 4);
                float grain = (h1 * 0.45f + h2 * 0.35f + h3 * 0.20f) - 0.5f;

                // Subtle edge bevel + interlocking puzzle seam silhouette along tile border
                int edgeDist = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                float borderShade = 1f;
                float bevelH = 0.5f + grain * 0.14f;

                if (edgeDist < 10)
                {
                    float t = edgeDist / 10f;
                    borderShade = Mathf.Lerp(0.76f, 1.0f, t);
                    bevelH = Mathf.Lerp(0.18f, bevelH, t);
                }
                else if (edgeDist < 22)
                {
                    // Interlocking puzzle tooth indentation pattern
                    bool horiz = (y < 22 || y >= size - 22);
                    int coord = horiz ? x : y;
                    int tooth = (coord / 44) % 2;
                    int inTooth = coord % 44;
                    if (tooth == 1 && edgeDist < 18 && inTooth > 8 && inTooth < 36)
                    {
                        borderShade *= 0.94f;
                        bevelH -= 0.08f;
                    }
                }

                float baseGray = (0.215f + grain * 0.022f) * borderShade;
                albedo.SetPixel(x, y, new Color(baseGray * 0.95f, baseGray * 0.99f, baseGray * 1.06f, 1f));
                height[x, y] = bevelH;
            }
        }

        albedo.Apply();
        albedoTex = SaveTexture(albedo, albedoPath, false, FilterMode.Trilinear, true);

        Texture2D normal = HeightToNormalMap(height, size, size, 1.8f);
        normalTex = SaveTexture(normal, normalPath, true, FilterMode.Trilinear, true);
    }

    /// <summary>
    /// Creates realistic varnished maple gymnasium hardwood floorboards (Albedo + Normal)
    /// giving immediate competition-hall scale context around the FTC field.
    /// </summary>
    public static void CreateGymMapleTextures(string albedoPath, string normalPath, out Texture2D albedoTex, out Texture2D normalTex)
    {
        int size = 512;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float[,] height = new float[size, size];

        int plankH = 32; // 16 planks per texture tile
        for (int y = 0; y < size; y++)
        {
            int plankRow = y / plankH;
            int localY = y % plankH;
            int rowOffset = (int)(Hash2D(plankRow, 17) * 256f);

            for (int x = 0; x < size; x++)
            {
                int shiftedX = (x + rowOffset) % size;
                int plankCol = shiftedX / 256;
                int localX = shiftedX % 256;

                float plankTone = Hash2D(plankRow * 13 + plankCol, 41);
                float woodFiber = Mathf.Sin((y * 1.4f + Mathf.Sin(x * 0.03f + plankRow) * 2.5f)) * 0.5f + 0.5f;
                float fineNoise = Hash2D(x, y) - 0.5f;

                bool seam = (localY == 0 || localY == plankH - 1 || localX == 0);
                float seamFactor = seam ? 0.72f : 1.0f;

                float tone = Mathf.Lerp(0.88f, 1.08f, plankTone) * Mathf.Lerp(0.95f, 1.04f, woodFiber) * seamFactor;
                Color maple = new Color(
                    Mathf.Clamp01(0.76f * tone + fineNoise * 0.015f),
                    Mathf.Clamp01(0.64f * tone + fineNoise * 0.012f),
                    Mathf.Clamp01(0.47f * tone + fineNoise * 0.010f),
                    1f);

                albedo.SetPixel(x, y, maple);
                height[x, y] = seam ? 0.15f : (0.5f + woodFiber * 0.05f + fineNoise * 0.02f);
            }
        }

        albedo.Apply();
        albedoTex = SaveTexture(albedo, albedoPath, false, FilterMode.Trilinear, true);

        Texture2D normal = HeightToNormalMap(height, size, size, 1.4f);
        normalTex = SaveTexture(normal, normalPath, true, FilterMode.Trilinear, true);
    }

    /// <summary>
    /// Creates brushed aluminum extrusion texture + micro-grain normal map.
    /// </summary>
    public static void CreateBrushedAluminumTextures(string albedoPath, string normalPath, out Texture2D albedoTex, out Texture2D normalTex)
    {
        int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float[,] height = new float[size, size];

        for (int y = 0; y < size; y++)
        {
            float streak = (Hash2D(11, y) - 0.5f) * 0.08f + (Hash2D(3, y / 2) - 0.5f) * 0.05f;
            for (int x = 0; x < size; x++)
            {
                float micro = (Hash2D(x / 4, y) - 0.5f) * 0.03f;
                float g = Mathf.Clamp01(0.80f + streak + micro);
                albedo.SetPixel(x, y, new Color(g * 0.98f, g, g * 1.03f, 1f));
                height[x, y] = 0.5f + streak * 0.6f + micro;
            }
        }

        albedo.Apply();
        albedoTex = SaveTexture(albedo, albedoPath, false, FilterMode.Trilinear, true);

        Texture2D normal = HeightToNormalMap(height, size, size, 1.1f);
        normalTex = SaveTexture(normal, normalPath, true, FilterMode.Trilinear, true);
    }

    /// <summary>
    /// Creates a crisp 1024x256 BIOBUZZ competition banner with honeycomb hex borders
    /// and clean bold pixel-font "FIRST TECH CHALLENGE | BIOBUZZ" lettering (Page 32).
    /// </summary>
    public static Texture2D CreateBioBuzzBannerTexture(string assetPath)
    {
        int w = 1024;
        int h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        Color yellow = new Color(0.96f, 0.85f, 0.14f);
        Color gold = new Color(0.85f, 0.65f, 0.07f);
        Color dark = new Color(0.07f, 0.08f, 0.09f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool outerFrame = (y < 10 || y >= h - 10 || x < 10 || x >= w - 10);
                bool inHex = (x < 136 || x >= w - 136);
                Color c = outerFrame ? dark : yellow;

                if (!outerFrame && inHex)
                {
                    // True hexagonal grid distance
                    float fx = x / 22f;
                    float fy = y / 22f;
                    float q = fx;
                    float r = fy * 1.1547f - (Mathf.FloorToInt(fx) % 2 == 0 ? 0f : 0.5f);
                    float lx = Mathf.Abs((q - Mathf.Floor(q)) - 0.5f);
                    float ly = Mathf.Abs((r - Mathf.Floor(r)) - 0.5f);
                    float hexEdge = Mathf.Max(lx * 1.15f + ly * 0.55f, ly);
                    if (hexEdge > 0.43f)
                    {
                        c = dark;
                    }
                    else
                    {
                        c = (((Mathf.FloorToInt(q) + Mathf.FloorToInt(r)) & 1) == 0) ? gold : yellow;
                    }
                }

                // Vertical divider line between FTC logo and BIOBUZZ title
                if (!outerFrame && x >= 348 && x <= 355 && y >= 42 && y <= h - 42)
                {
                    c = dark;
                }

                tex.SetPixel(x, y, c);
            }
        }

        // Draw crisp blocky bold text: "FTC" on left, "BIOBUZZ" large on right, "2026-2027" below
        DrawBoldString(tex, "FTC", 174, 92, 9, dark);
        DrawBoldString(tex, "BIOBUZZ", 392, 96, 12, dark);
        DrawBoldString(tex, "FIRST CANOPY", 448, 44, 4, dark);

        tex.Apply();
        return SaveTexture(tex, assetPath, false, FilterMode.Bilinear, false);
    }

    /// <summary>
    /// Creates an illuminated competition scoreboard screen texture for the overhead venue jumbotron.
    /// </summary>
    public static Texture2D CreateScoreboardTexture(string assetPath)
    {
        int w = 1024;
        int h = 384;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        Color bg = new Color(0.06f, 0.08f, 0.11f);
        Color header = new Color(0.11f, 0.14f, 0.19f);
        Color redPanel = new Color(0.82f, 0.14f, 0.17f);
        Color bluePanel = new Color(0.11f, 0.36f, 0.85f);
        Color gold = new Color(0.96f, 0.84f, 0.14f);
        Color white = new Color(0.96f, 0.97f, 0.98f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = bg;
                if (y >= h - 78) c = header;
                if (y >= h - 84 && y < h - 78) c = gold;
                if (y >= 46 && y <= 264 && x >= 44 && x <= 394) c = redPanel;
                if (y >= 46 && y <= 264 && x >= 630 && x <= 980) c = bluePanel;
                if (y >= 92 && y <= 228 && x >= 420 && x <= 604) c = new Color(0.12f, 0.15f, 0.20f);
                tex.SetPixel(x, y, c);
            }
        }

        DrawBoldString(tex, "FIRST TECH CHALLENGE  BIOBUZZ", 118, h - 54, 5, gold);
        DrawBoldString(tex, "RED", 162, 212, 7, white);
        DrawBoldString(tex, "000", 136, 94, 13, white);
        DrawBoldString(tex, "BLUE", 732, 212, 7, white);
        DrawBoldString(tex, "000", 722, 94, 13, white);
        DrawBoldString(tex, "2:00", 442, 132, 8, gold);

        tex.Apply();
        return SaveTexture(tex, assetPath, false, FilterMode.Bilinear, false);
    }

    public static Texture2D CreateAprilTagClusterTexture(string assetPath, int startTagId, Color allianceBarColor)
    {
        int w = 512;
        int h = 192;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        Color white = new Color(0.97f, 0.97f, 0.97f);
        Color black = new Color(0.05f, 0.05f, 0.06f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool inBar = (y >= 10 && y < 34 && x >= 14 && x < w - 14);
                tex.SetPixel(x, y, inBar ? allianceBarColor : white);
            }
        }

        int cellPx = 10;
        int[] tagStartX = { 16, 124, 288, 396 };
        int tagStartY = 54;

        for (int t = 0; t < 4; t++)
        {
            int idx = (startTagId + t) - 30;
            DrawAprilTag36h11(tex, tagStartX[t], tagStartY, cellPx, Tag36h11_30To45[idx], black, white);
        }

        tex.Apply();
        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static void DrawAprilTag36h11(Texture2D tex, int originX, int originY, int modulePx, ulong code, Color black, Color white)
    {
        for (int row = 0; row < 10; row++)
        {
            for (int col = 0; col < 10; col++)
            {
                bool isWhite;
                if (row == 0 || row == 9 || col == 0 || col == 9) isWhite = true;
                else if (row == 1 || row == 8 || col == 1 || col == 8) isWhite = false;
                else
                {
                    int bitPos = 35 - ((row - 2) * 6 + (col - 2));
                    isWhite = ((code >> bitPos) & 1UL) != 0UL;
                }

                Color c = isWhite ? white : black;
                int px = originX + col * modulePx;
                int py = originY + (9 - row) * modulePx;
                for (int dy = 0; dy < modulePx; dy++)
                {
                    for (int dx = 0; dx < modulePx; dx++)
                    {
                        tex.SetPixel(px + dx, py + dy, c);
                    }
                }
            }
        }
    }

    private static Texture2D HeightToNormalMap(float[,] h, int w, int ht, float strength)
    {
        Texture2D norm = new Texture2D(w, ht, TextureFormat.RGBA32, false);
        for (int y = 0; y < ht; y++)
        {
            int ym = (y - 1 + ht) % ht;
            int yp = (y + 1) % ht;
            for (int x = 0; x < w; x++)
            {
                int xm = (x - 1 + w) % w;
                int xp = (x + 1) % w;

                float dx = (h[xp, y] - h[xm, y]) * strength;
                float dy = (h[x, yp] - h[x, ym]) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                norm.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        }
        norm.Apply();
        return norm;
    }

    private static Texture2D SaveTexture(Texture2D tex, string assetPath, bool isNormalMap, FilterMode filterMode, bool wrapRepeat)
    {
        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.filterMode = filterMode;
            importer.wrapMode = wrapRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static float Hash2D(int x, int y)
    {
        uint n = (uint)(x * 374761393 + y * 668265263);
        n = (n ^ (n >> 13)) * 1274126177u;
        return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
    }

    // Minimal crisp 5x7 uppercase bitmap font for clean in-scene banners and scoreboard
    private static void DrawBoldString(Texture2D tex, string text, int startX, int startY, int scale, Color color)
    {
        int cx = startX;
        for (int i = 0; i < text.Length; i++)
        {
            string[] glyph = GetGlyph(char.ToUpperInvariant(text[i]));
            for (int r = 0; r < 7; r++)
            {
                string row = glyph[r];
                for (int c = 0; c < 5; c++)
                {
                    if (row[c] == '#')
                    {
                        int px0 = cx + c * scale;
                        int py0 = startY + (6 - r) * scale;
                        for (int dy = 0; dy < scale; dy++)
                        {
                            for (int dx = 0; dx < scale; dx++)
                            {
                                int px = px0 + dx;
                                int py = py0 + dy;
                                if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                                {
                                    tex.SetPixel(px, py, color);
                                }
                            }
                        }
                    }
                }
            }
            cx += 6 * scale;
        }
    }

    private static string[] GetGlyph(char ch)
    {
        switch (ch)
        {
            case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
            case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
            case 'C': return new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
            case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
            case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
            case 'F': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." };
            case 'G': return new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".####" };
            case 'H': return new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
            case 'I': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" };
            case 'L': return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
            case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
            case 'O': return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
            case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
            case 'R': return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
            case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
            case 'T': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
            case 'U': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
            case 'Y': return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
            case 'Z': return new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" };
            case '0': return new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." };
            case '2': return new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" };
            case ':': return new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." };
            default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
        }
    }
}
