using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class BioBuzzMeshFactory
{
    public const string MeshesDir = "Assets/Meshes";

    /// <summary>
    /// Generates and saves a watertight, double-walled, hollow perforated sphere mesh
    /// (like Gopher ResisDent Pollen & Nectar balls) with 32 symmetrical circular holes
    /// (12 icosahedron vertices + 20 face centers), snapped razor-sharp round hole rims,
    /// inner hollow shell, and solid cylindrical hole-bore walls.
    /// Unit diameter = 1.0 (radius = 0.5).
    /// </summary>
    public static Mesh CreateOrLoadPerforatedBallMesh(string assetPath, float holeRadiusDegrees, float wallThicknessRatio, int subdivisions = 4)
    {
        Mesh mesh = BuildPerforatedBallMesh(holeRadiusDegrees, wallThicknessRatio, subdivisions);
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        return SaveOrUpdateMeshAsset(mesh, assetPath);
    }

    /// <summary>
    /// Generates a seamless, beveled pentagonal house-shaped Goal Rib mesh matching PDF Pages 20-26.
    /// Centered around local origin in the XY plane, extruded along Z by ribDepth.
    /// </summary>
    public static Mesh CreateOrLoadPentagonalRibMesh(string assetPath, float halfW, float floorY, float eaveY, float peakY, float frameWidth, float ribDepth)
    {
        Mesh mesh = BuildPentagonalRibMesh(halfW, floorY, eaveY, peakY, frameWidth, ribDepth);
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        return SaveOrUpdateMeshAsset(mesh, assetPath);
    }

    /// <summary>
    /// Generates a watertight convex pentagonal plate mesh matching the interior of PentagonalGoalRib
    /// so the transparent Cell BackSkin fits flush with zero protruding rectangular corners.
    /// </summary>
    public static Mesh CreateOrLoadPentagonalBackMesh(string assetPath, float halfW, float floorY, float eaveY, float peakY, float thickness)
    {
        Mesh mesh = BuildPentagonalBackMesh(halfW, floorY, eaveY, peakY, thickness);
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        return SaveOrUpdateMeshAsset(mesh, assetPath);
    }

    /// <summary>
    /// Generates a smooth 24-sided chamfered hollow ring mesh for Flower Bottom/Middle/Top Rings.
    /// </summary>
    public static Mesh CreateOrLoadFlowerRingMesh(string assetPath, float innerRadius, float outerRadius, float height, int segments = 24)
    {
        Mesh mesh = BuildChamferedRingMesh(innerRadius, outerRadius, height, segments);
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        return SaveOrUpdateMeshAsset(mesh, assetPath);
    }

    private static Mesh SaveOrUpdateMeshAsset(Mesh mesh, string assetPath)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, assetPath);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh BuildPerforatedBallMesh(float holeRadiusDeg, float wallThicknessRatio, int subdivisions)
    {
        // 1. Build base icosahedron to extract exact 32 hole axes (12 vertices + 20 face centers)
        BuildIcosphere(0, out List<Vector3> baseVerts, out List<int> baseTris);
        var holeAxes = new List<Vector3>(32);
        for (int i = 0; i < baseVerts.Count; i++)
        {
            holeAxes.Add(baseVerts[i].normalized);
        }
        for (int i = 0; i < baseTris.Count; i += 3)
        {
            Vector3 c = (baseVerts[baseTris[i]] + baseVerts[baseTris[i + 1]] + baseVerts[baseTris[i + 2]]).normalized;
            holeAxes.Add(c);
        }

        // 2. Build subdivided icosphere (subdivisions=4 => 2562 verts, 5120 tris)
        BuildIcosphere(subdivisions, out List<Vector3> unitVerts, out List<int> allTris);

        // Ensure outward winding on every triangle
        for (int i = 0; i < allTris.Count; i += 3)
        {
            int a = allTris[i];
            int b = allTris[i + 1];
            int c = allTris[i + 2];
            Vector3 n = Vector3.Cross(unitVerts[b] - unitVerts[a], unitVerts[c] - unitVerts[a]);
            Vector3 avg = unitVerts[a] + unitVerts[b] + unitVerts[c];
            if (Vector3.Dot(n, avg) < 0f)
            {
                allTris[i + 1] = c;
                allTris[i + 2] = b;
            }
        }

        float holeRad = holeRadiusDeg * Mathf.Deg2Rad;
        float cosHole = Mathf.Cos(holeRad);
        float sinHole = Mathf.Sin(holeRad);

        // 3. Filter triangles outside all 32 circular holes
        var keptTris = new List<int>(allTris.Count);
        for (int i = 0; i < allTris.Count; i += 3)
        {
            int a = allTris[i];
            int b = allTris[i + 1];
            int c = allTris[i + 2];
            Vector3 centroid = (unitVerts[a] + unitVerts[b] + unitVerts[c]).normalized;
            float maxDot = -2f;
            for (int h = 0; h < holeAxes.Count; h++)
            {
                float d = Vector3.Dot(centroid, holeAxes[h]);
                if (d > maxDot) maxDot = d;
            }

            if (maxDot < cosHole)
            {
                keptTris.Add(a);
                keptTris.Add(b);
                keptTris.Add(c);
            }
        }

        // 4. Identify directed boundary edges (edges whose reverse edge does not exist in keptTris)
        var edgeSet = new HashSet<long>();
        for (int i = 0; i < keptTris.Count; i += 3)
        {
            int a = keptTris[i];
            int b = keptTris[i + 1];
            int c = keptTris[i + 2];
            edgeSet.Add(EdgeKey(a, b));
            edgeSet.Add(EdgeKey(b, c));
            edgeSet.Add(EdgeKey(c, a));
        }

        var boundaryEdges = new List<(int u, int v)>();
        var isBoundary = new bool[unitVerts.Count];
        for (int i = 0; i < keptTris.Count; i += 3)
        {
            int[] tri = { keptTris[i], keptTris[i + 1], keptTris[i + 2] };
            for (int e = 0; e < 3; e++)
            {
                int u = tri[e];
                int v = tri[(e + 1) % 3];
                if (!edgeSet.Contains(EdgeKey(v, u)))
                {
                    boundaryEdges.Add((u, v));
                    isBoundary[u] = true;
                    isBoundary[v] = true;
                }
            }
        }

        // 5. Snap every boundary vertex precisely onto its hole's circular rim
        var vertHoleIdx = new int[unitVerts.Count];
        for (int i = 0; i < unitVerts.Count; i++)
        {
            int bestH = 0;
            float bestD = -2f;
            for (int h = 0; h < holeAxes.Count; h++)
            {
                float d = Vector3.Dot(unitVerts[i], holeAxes[h]);
                if (d > bestD)
                {
                    bestD = d;
                    bestH = h;
                }
            }
            vertHoleIdx[i] = bestH;

            if (isBoundary[i])
            {
                Vector3 axis = holeAxes[bestH];
                Vector3 tangent = unitVerts[i] - Vector3.Dot(unitVerts[i], axis) * axis;
                if (tangent.sqrMagnitude > 1e-8f)
                {
                    unitVerts[i] = (axis * cosHole + tangent.normalized * sinHole).normalized;
                }
            }
        }

        // 6. Gentle 1-ring relaxation on non-boundary neighbors so triangles around rims stay smooth
        var neighbors = new List<int>[unitVerts.Count];
        for (int i = 0; i < unitVerts.Count; i++) neighbors[i] = new List<int>(8);
        for (int i = 0; i < keptTris.Count; i += 3)
        {
            int a = keptTris[i], b = keptTris[i + 1], c = keptTris[i + 2];
            AddUnique(neighbors[a], b); AddUnique(neighbors[a], c);
            AddUnique(neighbors[b], a); AddUnique(neighbors[b], c);
            AddUnique(neighbors[c], a); AddUnique(neighbors[c], b);
        }

        Vector3[] relaxed = new Vector3[unitVerts.Count];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < unitVerts.Count; i++)
            {
                if (isBoundary[i] || neighbors[i].Count == 0)
                {
                    relaxed[i] = unitVerts[i];
                    continue;
                }

                bool touchesBoundary = false;
                Vector3 sum = Vector3.zero;
                for (int n = 0; n < neighbors[i].Count; n++)
                {
                    int nb = neighbors[i][n];
                    if (isBoundary[nb]) touchesBoundary = true;
                    sum += unitVerts[nb];
                }

                if (touchesBoundary)
                {
                    Vector3 avg = (sum / neighbors[i].Count).normalized;
                    relaxed[i] = Vector3.Slerp(unitVerts[i], avg, 0.45f).normalized;
                }
                else
                {
                    relaxed[i] = unitVerts[i];
                }
            }
            for (int i = 0; i < unitVerts.Count; i++) unitVerts[i] = relaxed[i];
        }

        // 7. Assemble double-walled watertight mesh: Outer Shell + Inner Shell + Cylindrical Hole Bore Walls
        float rOuter = 0.5f;
        float rInner = rOuter * (1f - Mathf.Clamp(wallThicknessRatio, 0.04f, 0.22f));

        // Remap only used vertices to keep vertex buffers compact
        var usedMap = new int[unitVerts.Count];
        for (int i = 0; i < usedMap.Length; i++) usedMap[i] = -1;
        var usedUnit = new List<Vector3>();
        for (int i = 0; i < keptTris.Count; i++)
        {
            int orig = keptTris[i];
            if (usedMap[orig] < 0)
            {
                usedMap[orig] = usedUnit.Count;
                usedUnit.Add(unitVerts[orig]);
            }
        }

        int shellCount = usedUnit.Count;
        var finalVerts = new List<Vector3>(shellCount * 2 + boundaryEdges.Count * 4);
        var finalNormals = new List<Vector3>(shellCount * 2 + boundaryEdges.Count * 4);
        var finalUVs = new List<Vector2>(shellCount * 2 + boundaryEdges.Count * 4);
        var finalTris = new List<int>(keptTris.Count * 2 + boundaryEdges.Count * 6);

        // Outer shell [0 .. shellCount - 1]
        for (int i = 0; i < shellCount; i++)
        {
            Vector3 d = usedUnit[i];
            finalVerts.Add(d * rOuter);
            finalNormals.Add(d);
            finalUVs.Add(SphereUV(d));
        }

        // Inner shell [shellCount .. 2*shellCount - 1]
        for (int i = 0; i < shellCount; i++)
        {
            Vector3 d = usedUnit[i];
            finalVerts.Add(d * rInner);
            finalNormals.Add(-d);
            finalUVs.Add(SphereUV(d));
        }

        // Outer triangles + reversed Inner triangles
        for (int i = 0; i < keptTris.Count; i += 3)
        {
            int a = usedMap[keptTris[i]];
            int b = usedMap[keptTris[i + 1]];
            int c = usedMap[keptTris[i + 2]];

            finalTris.Add(a);
            finalTris.Add(b);
            finalTris.Add(c);

            finalTris.Add(shellCount + a);
            finalTris.Add(shellCount + c);
            finalTris.Add(shellCount + b);
        }

        // Hole bore walls with crisp split normals pointing radially into each hole center
        for (int e = 0; e < boundaryEdges.Count; e++)
        {
            int u = boundaryEdges[e].u;
            int v = boundaryEdges[e].v;

            Vector3 du = unitVerts[u];
            Vector3 dv = unitVerts[v];
            Vector3 axis = holeAxes[vertHoleIdx[u]];

            Vector3 uo = du * rOuter;
            Vector3 vo = dv * rOuter;
            Vector3 ui = du * rInner;
            Vector3 vi = dv * rInner;

            // Radial inward normal pointing toward hole axis (perpendicular to sphere radial)
            Vector3 nu = (axis - du * Vector3.Dot(axis, du)).normalized;
            Vector3 nv = (axis - dv * Vector3.Dot(axis, dv)).normalized;
            Vector3 targetNormal = (nu + nv).normalized;

            int baseIdx = finalVerts.Count;
            finalVerts.Add(uo); finalNormals.Add(nu); finalUVs.Add(new Vector2(0f, 1f));
            finalVerts.Add(vo); finalNormals.Add(nv); finalUVs.Add(new Vector2(1f, 1f));
            finalVerts.Add(vi); finalNormals.Add(nv); finalUVs.Add(new Vector2(1f, 0f));
            finalVerts.Add(ui); finalNormals.Add(nu); finalUVs.Add(new Vector2(0f, 0f));

            // Self-verifying winding so bore quad ALWAYS faces into the circular hole
            Vector3 testCross = Vector3.Cross(ui - uo, vi - uo);
            if (Vector3.Dot(testCross, targetNormal) >= 0f)
            {
                finalTris.Add(baseIdx + 0); finalTris.Add(baseIdx + 3); finalTris.Add(baseIdx + 2);
                finalTris.Add(baseIdx + 0); finalTris.Add(baseIdx + 2); finalTris.Add(baseIdx + 1);
            }
            else
            {
                finalTris.Add(baseIdx + 0); finalTris.Add(baseIdx + 1); finalTris.Add(baseIdx + 2);
                finalTris.Add(baseIdx + 0); finalTris.Add(baseIdx + 2); finalTris.Add(baseIdx + 3);
            }
        }

        Mesh mesh = new Mesh();
        mesh.indexFormat = finalVerts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(finalVerts);
        mesh.SetNormals(finalNormals);
        mesh.SetUVs(0, finalUVs);
        mesh.SetTriangles(finalTris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static Mesh BuildPentagonalRibMesh(float halfW, float floorY, float eaveY, float peakY, float frameWidth, float ribDepth)
    {
        // Outer and inner pentagon loops in XY plane
        Vector2[] outer =
        {
            new Vector2(-halfW - frameWidth * 0.5f, floorY - frameWidth * 0.5f),
            new Vector2(+halfW + frameWidth * 0.5f, floorY - frameWidth * 0.5f),
            new Vector2(+halfW + frameWidth * 0.5f, eaveY + frameWidth * 0.25f),
            new Vector2(0f, peakY + frameWidth * 0.65f),
            new Vector2(-halfW - frameWidth * 0.5f, eaveY + frameWidth * 0.25f)
        };

        Vector2[] inner =
        {
            new Vector2(-halfW + frameWidth * 0.5f, floorY + frameWidth * 0.5f),
            new Vector2(+halfW - frameWidth * 0.5f, floorY + frameWidth * 0.5f),
            new Vector2(+halfW - frameWidth * 0.5f, eaveY - frameWidth * 0.25f),
            new Vector2(0f, peakY - frameWidth * 0.55f),
            new Vector2(-halfW + frameWidth * 0.5f, eaveY - frameWidth * 0.25f)
        };

        var verts = new List<Vector3>();
        var tris = new List<int>();
        float hz = ribDepth * 0.5f;

        for (int i = 0; i < 5; i++)
        {
            int next = (i + 1) % 5;

            Vector3 o0f = new Vector3(outer[i].x, outer[i].y, +hz);
            Vector3 o1f = new Vector3(outer[next].x, outer[next].y, +hz);
            Vector3 i0f = new Vector3(inner[i].x, inner[i].y, +hz);
            Vector3 i1f = new Vector3(inner[next].x, inner[next].y, +hz);

            Vector3 o0b = new Vector3(outer[i].x, outer[i].y, -hz);
            Vector3 o1b = new Vector3(outer[next].x, outer[next].y, -hz);
            Vector3 i0b = new Vector3(inner[i].x, inner[i].y, -hz);
            Vector3 i1b = new Vector3(inner[next].x, inner[next].y, -hz);

            // Front face (+Z)
            AddQuad(verts, tris, o0f, o1f, i1f, i0f, Vector3.forward);
            // Back face (-Z)
            AddQuad(verts, tris, o1b, o0b, i0b, i1b, Vector3.back);
            // Outer rim
            Vector2 outEdge = outer[next] - outer[i];
            Vector3 outNorm = new Vector3(outEdge.y, -outEdge.x, 0f).normalized;
            AddQuad(verts, tris, o0b, o1b, o1f, o0f, outNorm);
            // Inner rim
            Vector2 inEdge = inner[next] - inner[i];
            Vector3 inNorm = new Vector3(-inEdge.y, inEdge.x, 0f).normalized;
            AddQuad(verts, tris, i1b, i0b, i0f, i1f, inNorm);
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildPentagonalBackMesh(float halfW, float floorY, float eaveY, float peakY, float thickness)
    {
        Vector2[] pts =
        {
            new Vector2(-halfW, floorY),
            new Vector2(+halfW, floorY),
            new Vector2(+halfW, eaveY),
            new Vector2(0f, peakY),
            new Vector2(-halfW, eaveY)
        };

        var verts = new List<Vector3>(38);
        var tris = new List<int>(48);
        float hz = thickness * 0.5f;

        Vector3[] f = new Vector3[5];
        Vector3[] b = new Vector3[5];
        for (int i = 0; i < 5; i++)
        {
            f[i] = new Vector3(pts[i].x, pts[i].y, +hz);
            b[i] = new Vector3(pts[i].x, pts[i].y, -hz);
        }

        // Front (+Z) and back (-Z) flat pentagonal caps
        AddTri(verts, tris, f[0], f[1], f[2], Vector3.forward);
        AddTri(verts, tris, f[0], f[2], f[3], Vector3.forward);
        AddTri(verts, tris, f[0], f[3], f[4], Vector3.forward);

        AddTri(verts, tris, b[0], b[2], b[1], Vector3.back);
        AddTri(verts, tris, b[0], b[3], b[2], Vector3.back);
        AddTri(verts, tris, b[0], b[4], b[3], Vector3.back);

        // 5 perimeter rim quads
        for (int i = 0; i < 5; i++)
        {
            int next = (i + 1) % 5;
            Vector2 edge = pts[next] - pts[i];
            Vector3 outNorm = new Vector3(edge.y, -edge.x, 0f).normalized;
            AddQuad(verts, tris, b[i], b[next], f[next], f[i], outNorm);
        }

        var uvs = new List<Vector2>(verts.Count);
        float width = Mathf.Max(0.001f, halfW * 2f);
        float height = Mathf.Max(0.001f, peakY - floorY);
        for (int i = 0; i < verts.Count; i++)
        {
            uvs.Add(new Vector2((verts[i].x + halfW) / width, (verts[i].y - floorY) / height));
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static Mesh BuildChamferedRingMesh(float innerR, float outerR, float height, int segments)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        float hh = height * 0.5f;
        float bevel = Mathf.Min(height * 0.2f, (outerR - innerR) * 0.22f);

        // 8-point chamfered cross-section profile in (radius, y)
        Vector2[] prof =
        {
            new Vector2(innerR + bevel, +hh),
            new Vector2(outerR - bevel, +hh),
            new Vector2(outerR, +hh - bevel),
            new Vector2(outerR, -hh + bevel),
            new Vector2(outerR - bevel, -hh),
            new Vector2(innerR + bevel, -hh),
            new Vector2(innerR, -hh + bevel),
            new Vector2(innerR, +hh - bevel)
        };

        int pCount = prof.Length;
        for (int s = 0; s < segments; s++)
        {
            float a0 = (s / (float)segments) * Mathf.PI * 2f;
            float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

            for (int p = 0; p < pCount; p++)
            {
                int pn = (p + 1) % pCount;
                Vector3 v00 = new Vector3(c0 * prof[p].x, prof[p].y, s0 * prof[p].x);
                Vector3 v10 = new Vector3(c1 * prof[p].x, prof[p].y, s1 * prof[p].x);
                Vector3 v11 = new Vector3(c1 * prof[pn].x, prof[pn].y, s1 * prof[pn].x);
                Vector3 v01 = new Vector3(c0 * prof[pn].x, prof[pn].y, s0 * prof[pn].x);

                // Compute desired outward normal from profile tangent
                Vector2 dp = prof[pn] - prof[p];
                Vector2 n2 = new Vector2(-dp.y, dp.x).normalized;
                float midA = (a0 + a1) * 0.5f;
                Vector3 desiredNorm = new Vector3(Mathf.Cos(midA) * n2.x, n2.y, Mathf.Sin(midA) * n2.x).normalized;
                AddQuad(verts, tris, v00, v10, v11, v01, desiredNorm);
            }
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 desiredNormal)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);

        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, desiredNormal) >= 0f)
        {
            tris.Add(i + 0); tris.Add(i + 1); tris.Add(i + 2);
        }
        else
        {
            tris.Add(i + 0); tris.Add(i + 2); tris.Add(i + 1);
        }
    }

    private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 desiredNormal)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);

        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, desiredNormal) >= 0f)
        {
            tris.Add(i + 0); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i + 0); tris.Add(i + 2); tris.Add(i + 3);
        }
        else
        {
            tris.Add(i + 0); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i + 0); tris.Add(i + 3); tris.Add(i + 2);
        }
    }

    private static void BuildIcosphere(int subdivisions, out List<Vector3> verts, out List<int> tris)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        verts = new List<Vector3>
        {
            new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
            new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
            new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
            new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
            new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
            new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
        };

        tris = new List<int>
        {
            0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
            1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
            3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
            4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
        };

        var midpointCache = new Dictionary<long, int>();
        for (int s = 0; s < subdivisions; s++)
        {
            var nextTris = new List<int>(tris.Count * 4);
            midpointCache.Clear();

            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];

                int ab = GetMidpoint(a, b, verts, midpointCache);
                int bc = GetMidpoint(b, c, verts, midpointCache);
                int ca = GetMidpoint(c, a, verts, midpointCache);

                nextTris.Add(a);  nextTris.Add(ab); nextTris.Add(ca);
                nextTris.Add(b);  nextTris.Add(bc); nextTris.Add(ab);
                nextTris.Add(c);  nextTris.Add(ca); nextTris.Add(bc);
                nextTris.Add(ab); nextTris.Add(bc); nextTris.Add(ca);
            }

            tris = nextTris;
        }
    }

    private static int GetMidpoint(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
    {
        long key = i1 < i2 ? (((long)i1 << 32) | (uint)i2) : (((long)i2 << 32) | (uint)i1);
        if (cache.TryGetValue(key, out int existing))
        {
            return existing;
        }

        Vector3 mid = ((verts[i1] + verts[i2]) * 0.5f).normalized;
        int idx = verts.Count;
        verts.Add(mid);
        cache[key] = idx;
        return idx;
    }

    private static long EdgeKey(int a, int b) => ((long)a << 32) | (uint)b;

    private static void AddUnique(List<int> list, int val)
    {
        if (!list.Contains(val)) list.Add(val);
    }

    private static Vector2 SphereUV(Vector3 d)
    {
        float u = 0.5f + Mathf.Atan2(d.z, d.x) / (2f * Mathf.PI);
        float v = 0.5f + Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI;
        return new Vector2(u, v);
    }
}
