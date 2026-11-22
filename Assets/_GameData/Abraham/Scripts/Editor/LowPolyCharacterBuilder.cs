using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class LowPolyCharacterBuilder
{
    private const string SourceFolder = "Assets/CasualCharacters/Prefabs";
    private const string OutputFolder = "Assets/CasualCharacters/LowPoly";

    private static readonly HashSet<string> FaceBones = new HashSet<string>
    {
        "head", "nose", "jaw", "chin", "jaw_l", "jaw_r", "mouth", "nosebridge", "brow_l", "brow_r",
        "cheek_l", "cheek_r", "ear_l", "ear_r", "headAnime", "eyeRoot_l", "eyeSocket_l", "IrisRoot_l",
        "IrisSize_l", "eyeRoot_r", "eyeSocket_r", "IrisRoot_r", "IrisSize_r"
    };

    private struct Quadric
    {
        public double A2, AB, AC, AD, B2, BC, BD, C2, CD, D2, W;

        public static Quadric FromPlane(Vector3 n, double d, double weight)
        {
            double a = n.x, b = n.y, c = n.z;
            return new Quadric
            {
                A2 = a * a * weight, AB = a * b * weight, AC = a * c * weight, AD = a * d * weight,
                B2 = b * b * weight, BC = b * c * weight, BD = b * d * weight,
                C2 = c * c * weight, CD = c * d * weight, D2 = d * d * weight, W = weight
            };
        }

        public void Add(in Quadric q)
        {
            A2 += q.A2; AB += q.AB; AC += q.AC; AD += q.AD; B2 += q.B2;
            BC += q.BC; BD += q.BD; C2 += q.C2; CD += q.CD; D2 += q.D2; W += q.W;
        }

        public double Eval(Vector3 p)
        {
            double x = p.x, y = p.y, z = p.z;
            return A2 * x * x + 2 * AB * x * y + 2 * AC * x * z + 2 * AD * x
                   + B2 * y * y + 2 * BC * y * z + 2 * BD * y
                   + C2 * z * z + 2 * CD * z + D2;
        }
    }

    private struct HeapItem
    {
        public double Cost;
        public int From, To, FromVersion, ToVersion;
    }

    private class MinHeap
    {
        private readonly List<HeapItem> items = new List<HeapItem>();
        public int Count => items.Count;

        public void Push(HeapItem item)
        {
            items.Add(item);
            int i = items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (items[parent].Cost <= items[i].Cost) break;
                (items[parent], items[i]) = (items[i], items[parent]);
                i = parent;
            }
        }

        public HeapItem Pop()
        {
            HeapItem top = items[0];
            int last = items.Count - 1;
            items[0] = items[last];
            items.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, best = i;
                if (l < items.Count && items[l].Cost < items[best].Cost) best = l;
                if (r < items.Count && items[r].Cost < items[best].Cost) best = r;
                if (best == i) break;
                (items[best], items[i]) = (items[i], items[best]);
                i = best;
            }
            return top;
        }
    }

    private class Simplifier
    {
        private readonly Vector3[] positions;
        private readonly Vector2[] uvs;
        private readonly BoneWeight[] weights;
        private readonly int[] tris;
        private readonly bool[] triAlive;
        private readonly int[] groupOf;
        private readonly Vector3[] groupPos;
        private readonly int[] groupWedge;
        private readonly List<int>[] groupTris;
        private readonly Quadric[] quadrics;
        private readonly double[] importance;
        private readonly bool[] boundary;
        private readonly bool[] groupAlive;
        private readonly int[] versions;
        private readonly MinHeap heap = new MinHeap();
        private int aliveCount;

        public Simplifier(Vector3[] p, Vector2[] uv, BoneWeight[] w, int[] triangles, double[] vertexImportance)
        {
            positions = p;
            uvs = uv;
            weights = w;
            tris = (int[])triangles.Clone();
            triAlive = new bool[tris.Length / 3];
            groupOf = new int[p.Length];

            var weld = new Dictionary<Vector3Int, int>();
            var firstWedge = new List<int>();
            for (int v = 0; v < p.Length; v++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(p[v].x * 100000f), Mathf.RoundToInt(p[v].y * 100000f), Mathf.RoundToInt(p[v].z * 100000f));
                if (!weld.TryGetValue(key, out int g))
                {
                    g = firstWedge.Count;
                    weld[key] = g;
                    firstWedge.Add(v);
                }
                groupOf[v] = g;
            }

            int groups = firstWedge.Count;
            groupWedge = firstWedge.ToArray();
            groupPos = new Vector3[groups];
            groupTris = new List<int>[groups];
            quadrics = new Quadric[groups];
            importance = new double[groups];
            boundary = new bool[groups];
            groupAlive = new bool[groups];
            versions = new int[groups];

            for (int g = 0; g < groups; g++)
            {
                groupPos[g] = p[groupWedge[g]];
                groupTris[g] = new List<int>();
                groupAlive[g] = true;
            }
            for (int v = 0; v < p.Length; v++)
                importance[groupOf[v]] = System.Math.Max(importance[groupOf[v]], vertexImportance[v]);

            var edgeUse = new Dictionary<long, int>();
            var edgeTri = new Dictionary<long, int>();

            for (int t = 0; t < triAlive.Length; t++)
            {
                int a = groupOf[tris[t * 3]], b = groupOf[tris[t * 3 + 1]], c = groupOf[tris[t * 3 + 2]];
                if (a == b || b == c || a == c) continue;

                triAlive[t] = true;
                aliveCount++;
                groupTris[a].Add(t);
                groupTris[b].Add(t);
                groupTris[c].Add(t);

                Vector3 cross = Vector3.Cross(groupPos[b] - groupPos[a], groupPos[c] - groupPos[a]);
                double area = cross.magnitude * 0.5;
                if (area > 1e-12)
                {
                    Vector3 n = cross.normalized;
                    var q = Quadric.FromPlane(n, -Vector3.Dot(n, groupPos[a]), area);
                    quadrics[a].Add(q);
                    quadrics[b].Add(q);
                    quadrics[c].Add(q);
                }

                foreach (long key in new[] { EdgeKey(a, b), EdgeKey(b, c), EdgeKey(c, a) })
                {
                    edgeUse.TryGetValue(key, out int used);
                    edgeUse[key] = used + 1;
                    edgeTri[key] = t;
                }
            }

            foreach (var pair in edgeUse)
            {
                int a = (int)(pair.Key >> 32), b = (int)(pair.Key & 0xffffffffL);
                if (pair.Value == 1)
                {
                    boundary[a] = true;
                    boundary[b] = true;
                    AddBoundaryPlane(a, b, edgeTri[pair.Key]);
                }
                Push(a, b);
                Push(b, a);
            }
        }

        private static long EdgeKey(int a, int b) =>
            a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        private void AddBoundaryPlane(int a, int b, int t)
        {
            Vector3 p0 = groupPos[groupOf[tris[t * 3]]];
            Vector3 p1 = groupPos[groupOf[tris[t * 3 + 1]]];
            Vector3 p2 = groupPos[groupOf[tris[t * 3 + 2]]];
            Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            Vector3 edge = groupPos[b] - groupPos[a];
            Vector3 side = Vector3.Cross(edge, normal).normalized;
            if (side.sqrMagnitude < 0.5f) return;

            var q = Quadric.FromPlane(side, -Vector3.Dot(side, groupPos[a]), edge.sqrMagnitude * 8.0);
            quadrics[a].Add(q);
            quadrics[b].Add(q);
        }

        private double SkinDifference(int va, int vb)
        {
            BoneWeight x = weights[va], y = weights[vb];
            double diff = 0;
            diff += System.Math.Abs(x.weight0 - WeightFor(y, x.boneIndex0));
            if (x.weight1 > 0f) diff += System.Math.Abs(x.weight1 - WeightFor(y, x.boneIndex1));
            if (x.weight2 > 0f) diff += System.Math.Abs(x.weight2 - WeightFor(y, x.boneIndex2));
            if (x.weight3 > 0f) diff += System.Math.Abs(x.weight3 - WeightFor(y, x.boneIndex3));
            return diff;
        }

        private static float WeightFor(BoneWeight w, int bone)
        {
            float total = 0f;
            if (w.boneIndex0 == bone) total += w.weight0;
            if (w.weight1 > 0f && w.boneIndex1 == bone) total += w.weight1;
            if (w.weight2 > 0f && w.boneIndex2 == bone) total += w.weight2;
            if (w.weight3 > 0f && w.boneIndex3 == bone) total += w.weight3;
            return total;
        }

        private void Push(int from, int to)
        {
            Quadric q = quadrics[from];
            q.Add(quadrics[to]);

            double error = q.W > 1e-14 ? System.Math.Max(0.0, q.Eval(groupPos[to])) / q.W : 0.0;
            double length = (groupPos[from] - groupPos[to]).sqrMagnitude;
            double skin = SkinDifference(groupWedge[from], groupWedge[to]);
            double scale = System.Math.Max(importance[from], importance[to]);

            heap.Push(new HeapItem
            {
                Cost = (error + length * 0.002 + skin * skin * length * 0.15) * scale,
                From = from,
                To = to,
                FromVersion = versions[from],
                ToVersion = versions[to]
            });
        }

        private void Compact(int g)
        {
            groupTris[g].RemoveAll(t => !triAlive[t]);
        }

        private void CollectNeighbours(int g, int skip, HashSet<int> result)
        {
            result.Clear();
            foreach (int t in groupTris[g])
            {
                for (int c = 0; c < 3; c++)
                {
                    int other = groupOf[tris[t * 3 + c]];
                    if (other != g && other != skip) result.Add(other);
                }
            }
        }

        private readonly HashSet<int> neighboursA = new HashSet<int>();
        private readonly HashSet<int> neighboursB = new HashSet<int>();
        private readonly Dictionary<int, int> wedgeMap = new Dictionary<int, int>();

        private bool TryCollapse(int a, int b)
        {
            Compact(a);
            Compact(b);

            wedgeMap.Clear();
            int shared = 0;
            foreach (int t in groupTris[a])
            {
                int wa = -1, wb = -1;
                for (int c = 0; c < 3; c++)
                {
                    int w = tris[t * 3 + c];
                    if (groupOf[w] == a) wa = w;
                    else if (groupOf[w] == b) wb = w;
                }
                if (wb < 0) continue;

                shared++;
                if (wedgeMap.TryGetValue(wa, out int mapped) && mapped != wb) return false;
                wedgeMap[wa] = wb;
            }

            if (shared == 0) return false;
            if (boundary[a] && (!boundary[b] || shared != 1)) return false;

            CollectNeighbours(a, b, neighboursA);
            CollectNeighbours(b, a, neighboursB);
            int common = 0;
            foreach (int n in neighboursA)
                if (neighboursB.Contains(n)) common++;
            if (common != shared) return false;

            foreach (int t in groupTris[a])
            {
                bool hasB = false;
                for (int c = 0; c < 3; c++)
                    if (groupOf[tris[t * 3 + c]] == b) hasB = true;
                if (hasB) continue;

                int v0 = tris[t * 3], v1 = tris[t * 3 + 1], v2 = tris[t * 3 + 2];
                int n0 = v0, n1 = v1, n2 = v2;
                if (groupOf[v0] == a && !wedgeMap.TryGetValue(v0, out n0)) return false;
                if (groupOf[v1] == a && !wedgeMap.TryGetValue(v1, out n1)) return false;
                if (groupOf[v2] == a && !wedgeMap.TryGetValue(v2, out n2)) return false;

                Vector3 oldNormal = Vector3.Cross(positions[v1] - positions[v0], positions[v2] - positions[v0]);
                Vector3 e1 = positions[n1] - positions[n0], e2 = positions[n2] - positions[n0], e3 = positions[n2] - positions[n1];
                Vector3 newNormal = Vector3.Cross(e1, e2);
                float area2 = newNormal.magnitude;
                float longest = Mathf.Max(e1.sqrMagnitude, e2.sqrMagnitude, e3.sqrMagnitude);
                if (area2 < 1e-9f || area2 / longest < 0.04f) return false;
                if (Vector3.Dot(oldNormal.normalized, newNormal / area2) < 0.5f) return false;

                float oldUv = UvArea(v0, v1, v2), newUv = UvArea(n0, n1, n2);
                if (Mathf.Abs(oldUv) > 1e-9f && oldUv * newUv <= 0f) return false;
            }

            foreach (int t in groupTris[a])
            {
                bool hasB = false;
                for (int c = 0; c < 3; c++)
                    if (groupOf[tris[t * 3 + c]] == b) hasB = true;

                if (hasB)
                {
                    triAlive[t] = false;
                    aliveCount--;
                    continue;
                }

                for (int c = 0; c < 3; c++)
                {
                    int w = tris[t * 3 + c];
                    if (groupOf[w] == a) tris[t * 3 + c] = wedgeMap[w];
                }
                groupTris[b].Add(t);
            }

            groupAlive[a] = false;
            groupTris[a].Clear();
            quadrics[b].Add(quadrics[a]);
            importance[b] = System.Math.Max(importance[a], importance[b]);
            versions[b]++;
            Compact(b);

            CollectNeighbours(b, -1, neighboursB);
            foreach (int n in neighboursB)
            {
                Push(b, n);
                Push(n, b);
            }
            return true;
        }

        private float UvArea(int a, int b, int c)
        {
            Vector2 e1 = uvs[b] - uvs[a], e2 = uvs[c] - uvs[a];
            return e1.x * e2.y - e1.y * e2.x;
        }

        public int[] Run(int target)
        {
            while (aliveCount > target && heap.Count > 0)
            {
                HeapItem item = heap.Pop();
                if (!groupAlive[item.From] || !groupAlive[item.To]) continue;
                if (versions[item.From] != item.FromVersion || versions[item.To] != item.ToVersion) continue;
                TryCollapse(item.From, item.To);
            }

            var output = new List<int>(aliveCount * 3);
            for (int t = 0; t < triAlive.Length; t++)
            {
                if (!triAlive[t]) continue;
                output.Add(tris[t * 3]);
                output.Add(tris[t * 3 + 1]);
                output.Add(tris[t * 3 + 2]);
            }
            return output.ToArray();
        }
    }

    public static string Build(int targetTriangles)
    {
        EnsureFolder(OutputFolder);
        EnsureFolder(OutputFolder + "/Meshes");
        EnsureFolder(OutputFolder + "/Prefabs");

        var report = new StringBuilder();
        var guids = AssetDatabase.FindAssets("t:Prefab", new[] { SourceFolder });
        var paths = new List<string>();
        foreach (string guid in guids) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.RemoveAll(p => p.StartsWith(OutputFolder));
        paths.Sort();

        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                EditorUtility.DisplayProgressBar("Low Poly Characters", source.name, i / (float)paths.Count);

                var renderer = source.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Mesh low = Simplify(renderer, targetTriangles);
                low.name = source.name + "_LowPoly";

                string meshPath = $"{OutputFolder}/Meshes/{source.name}_LowPoly.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                    AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(low, meshPath);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                var instanceRenderer = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                instanceRenderer.sharedMesh = low;
                var so = new SerializedObject(instanceRenderer);
                so.FindProperty("m_BlendShapeWeights").ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(instance, $"{OutputFolder}/Prefabs/{source.name}_LowPoly.prefab");
                Object.DestroyImmediate(instance);

                report.AppendLine($"{source.name}: {renderer.sharedMesh.triangles.Length / 3} -> {low.triangles.Length / 3} tris, {renderer.sharedMesh.vertexCount} -> {low.vertexCount} verts");
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    private static Mesh Simplify(SkinnedMeshRenderer renderer, int target)
    {
        Mesh src = renderer.sharedMesh;
        int count = src.vertexCount;

        Vector3[] positions = src.vertices;
        Vector3[] normals = src.normals;
        Vector4[] tangents = src.tangents;
        Vector2[] uvs = src.uv;
        Color32[] colors = src.colors32;
        BoneWeight[] weights = src.boneWeights;

        var dv = new Vector3[count];
        var dn = new Vector3[count];
        var dt = new Vector3[count];
        for (int s = 0; s < src.blendShapeCount; s++)
        {
            float weight = renderer.GetBlendShapeWeight(s);
            if (Mathf.Abs(weight) < 0.001f) continue;

            int frame = src.GetBlendShapeFrameCount(s) - 1;
            float factor = weight / src.GetBlendShapeFrameWeight(s, frame);
            src.GetBlendShapeFrameVertices(s, frame, dv, dn, dt);
            for (int v = 0; v < count; v++)
            {
                positions[v] += dv[v] * factor;
                normals[v] += dn[v] * factor;
                Vector3 tangent = (Vector3)tangents[v] + dt[v] * factor;
                tangents[v] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[v].w);
            }
        }
        for (int v = 0; v < count; v++)
        {
            normals[v] = normals[v].normalized;
            Vector3 tangent = ((Vector3)tangents[v]).normalized;
            tangents[v] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[v].w);
        }

        var importance = BuildImportance(renderer, weights, out double[] face, out double[] hair);

        var submeshes = new int[src.subMeshCount][];
        int total = src.triangles.Length / 3;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            int subTarget = Mathf.Max(4, Mathf.RoundToInt(target * (tris.Length / 3f) / total));
            int[] visible = RemoveCoveredBody(positions, normals, face, tris);
            submeshes[s] = SimplifyShells(positions, uvs, weights, importance, face, hair, visible, subTarget);
        }

        var remap = new int[count];
        for (int v = 0; v < count; v++) remap[v] = -1;
        var used = new List<int>();
        foreach (int[] tris in submeshes)
        {
            for (int i = 0; i < tris.Length; i++)
            {
                int v = tris[i];
                if (remap[v] < 0)
                {
                    remap[v] = used.Count;
                    used.Add(v);
                }
                tris[i] = remap[v];
            }
        }

        var outPositions = new Vector3[used.Count];
        var outNormals = new Vector3[used.Count];
        var outTangents = new Vector4[used.Count];
        var outUvs = new Vector2[used.Count];
        var outColors = new Color32[used.Count];
        var outWeights = new BoneWeight[used.Count];
        for (int i = 0; i < used.Count; i++)
        {
            int v = used[i];
            outPositions[i] = positions[v];
            outNormals[i] = normals[v];
            outTangents[i] = tangents[v];
            outUvs[i] = uvs[v];
            outColors[i] = colors[v];
            outWeights[i] = weights[v];
        }

        var mesh = new Mesh
        {
            indexFormat = used.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
            vertices = outPositions,
            normals = outNormals,
            tangents = outTangents,
            uv = outUvs,
            colors32 = outColors,
            subMeshCount = submeshes.Length
        };
        for (int s = 0; s < submeshes.Length; s++) mesh.SetTriangles(submeshes[s], s);
        mesh.boneWeights = outWeights;
        mesh.bindposes = src.bindposes;
        mesh.RecalculateBounds();
        mesh.Optimize();
        return mesh;
    }

    private static int[] WeldPositions(Vector3[] positions)
    {
        var weld = new Dictionary<Vector3Int, int>();
        var result = new int[positions.Length];
        for (int v = 0; v < positions.Length; v++)
        {
            Vector3 p = positions[v];
            var key = new Vector3Int(Mathf.RoundToInt(p.x * 100000f), Mathf.RoundToInt(p.y * 100000f), Mathf.RoundToInt(p.z * 100000f));
            if (!weld.TryGetValue(key, out int id))
            {
                id = weld.Count;
                weld[key] = id;
            }
            result[v] = id;
        }
        return result;
    }

    private static int Find(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }
        return x;
    }

    private static int[] FindShells(int[] welded, int[] tris, out int shellCount)
    {
        int max = 0;
        foreach (int w in welded) max = Mathf.Max(max, w + 1);
        var parent = new int[max];
        for (int i = 0; i < max; i++) parent[i] = i;

        for (int i = 0; i < tris.Length; i += 3)
        {
            int a = Find(parent, welded[tris[i]]);
            int b = Find(parent, welded[tris[i + 1]]);
            parent[b] = a;
            int c = Find(parent, welded[tris[i + 2]]);
            parent[c] = Find(parent, a);
        }

        var ids = new Dictionary<int, int>();
        var result = new int[tris.Length / 3];
        for (int t = 0; t < result.Length; t++)
        {
            int root = Find(parent, welded[tris[t * 3]]);
            if (!ids.TryGetValue(root, out int id))
            {
                id = ids.Count;
                ids[root] = id;
            }
            result[t] = id;
        }
        shellCount = ids.Count;
        return result;
    }

    private static int[] RemoveCoveredBody(Vector3[] positions, Vector3[] normals, double[] face, int[] tris)
    {
        int[] welded = WeldPositions(positions);
        int[] shells = FindShells(welded, tris, out int shellCount);

        var faceTris = new int[shellCount];
        for (int t = 0; t < shells.Length; t++)
            if (face[tris[t * 3]] > 0.5) faceTris[shells[t]]++;

        int body = 0;
        for (int i = 1; i < shellCount; i++)
            if (faceTris[i] > faceTris[body]) body = i;

        var cover = new List<int>();
        var bodyVertices = new HashSet<int>();
        for (int t = 0; t < shells.Length; t++)
        {
            if (shells[t] == body)
            {
                bodyVertices.Add(tris[t * 3]);
                bodyVertices.Add(tris[t * 3 + 1]);
                bodyVertices.Add(tris[t * 3 + 2]);
                continue;
            }
            cover.Add(tris[t * 3]);
            cover.Add(tris[t * 3 + 1]);
            cover.Add(tris[t * 3 + 2]);
        }
        if (cover.Count == 0) return tris;

        var coverMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = positions };
        coverMesh.SetTriangles(cover, 0);
        var coverObject = new GameObject("LowPolyCover") { hideFlags = HideFlags.HideAndDontSave };
        var collider = coverObject.AddComponent<MeshCollider>();
        collider.sharedMesh = coverMesh;

        bool previousBackfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        Physics.SyncTransforms();

        var uncovered = new HashSet<int>();
        try
        {
            foreach (int v in bodyVertices)
            {
                if (face[v] > 0.05 || !IsCovered(collider, positions[v], normals[v]))
                    uncovered.Add(welded[v]);
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = previousBackfaces;
            Object.DestroyImmediate(coverObject);
            Object.DestroyImmediate(coverMesh);
        }

        for (int ring = 0; ring < 2; ring++)
        {
            var grown = new HashSet<int>(uncovered);
            for (int t = 0; t < shells.Length; t++)
            {
                if (shells[t] != body) continue;
                int a = welded[tris[t * 3]], b = welded[tris[t * 3 + 1]], c = welded[tris[t * 3 + 2]];
                if (uncovered.Contains(a) || uncovered.Contains(b) || uncovered.Contains(c))
                {
                    grown.Add(a);
                    grown.Add(b);
                    grown.Add(c);
                }
            }
            uncovered = grown;
        }

        var result = new List<int>(tris.Length);
        for (int t = 0; t < shells.Length; t++)
        {
            int a = welded[tris[t * 3]], b = welded[tris[t * 3 + 1]], c = welded[tris[t * 3 + 2]];
            if (shells[t] == body && !uncovered.Contains(a) && !uncovered.Contains(b) && !uncovered.Contains(c)) continue;
            result.Add(tris[t * 3]);
            result.Add(tris[t * 3 + 1]);
            result.Add(tris[t * 3 + 2]);
        }
        return result.ToArray();
    }

    private static bool IsCovered(Collider collider, Vector3 position, Vector3 normal)
    {
        Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 other = Vector3.Cross(normal, side);
        Vector3 origin = position + normal * 0.001f;

        return HitsCover(collider, origin, normal)
               && HitsCover(collider, origin, normal + side * 0.35f)
               && HitsCover(collider, origin, normal - side * 0.35f)
               && HitsCover(collider, origin, normal + other * 0.35f)
               && HitsCover(collider, origin, normal - other * 0.35f);
    }

    private static bool HitsCover(Collider collider, Vector3 origin, Vector3 direction)
    {
        return collider.Raycast(new Ray(origin, direction.normalized), out _, 0.09f);
    }

    private static int[] SimplifyShells(Vector3[] positions, Vector2[] uvs, BoneWeight[] weights, double[] importance,
        double[] face, double[] hair, int[] tris, int target)
    {
        int[] welded = WeldPositions(positions);
        int[] shells = FindShells(welded, tris, out int shellCount);

        var shellTris = new List<int>[shellCount];
        var boost = new double[shellCount];
        for (int i = 0; i < shellCount; i++) shellTris[i] = new List<int>();

        for (int t = 0; t < shells.Length; t++)
        {
            int v = tris[t * 3];
            shellTris[shells[t]].Add(v);
            shellTris[shells[t]].Add(tris[t * 3 + 1]);
            shellTris[shells[t]].Add(tris[t * 3 + 2]);
            boost[shells[t]] += 1.0 + face[v] * 1.2 + hair[v] * 0.8;
        }

        double sum = 0;
        foreach (double value in boost) sum += value;
        double scale = sum > 0 ? target / sum : 1;

        var output = new List<int>(target * 3);
        for (int i = 0; i < shellCount; i++)
        {
            int count = shellTris[i].Count / 3;
            int shellTarget = Mathf.Min(count, Mathf.Max(16, Mathf.RoundToInt((float)(boost[i] * scale))));
            output.AddRange(SimplifyPart(positions, uvs, weights, importance, shellTris[i], shellTarget));
        }
        return output.ToArray();
    }

    private static int[] SimplifyPart(Vector3[] positions, Vector2[] uvs, BoneWeight[] weights, double[] importance,
        List<int> tris, int target)
    {
        var toLocal = new Dictionary<int, int>();
        var toGlobal = new List<int>();
        var local = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++)
        {
            if (!toLocal.TryGetValue(tris[i], out int id))
            {
                id = toGlobal.Count;
                toLocal[tris[i]] = id;
                toGlobal.Add(tris[i]);
            }
            local[i] = id;
        }

        int n = toGlobal.Count;
        var p = new Vector3[n];
        var uv = new Vector2[n];
        var w = new BoneWeight[n];
        var imp = new double[n];
        for (int i = 0; i < n; i++)
        {
            int v = toGlobal[i];
            p[i] = positions[v];
            uv[i] = uvs[v];
            w[i] = weights[v];
            imp[i] = importance[v];
        }

        int[] result = new Simplifier(p, uv, w, local, imp).Run(target);
        for (int i = 0; i < result.Length; i++) result[i] = toGlobal[result[i]];
        return result;
    }

    private static double[] BuildImportance(SkinnedMeshRenderer renderer, BoneWeight[] weights, out double[] faceWeights, out double[] hairWeights)
    {
        Transform[] bones = renderer.bones;
        var kind = new byte[bones.Length];
        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] == null) continue;
            string name = bones[b].name;
            if (FaceBones.Contains(name)) kind[b] = 1;
            else if (name.StartsWith("Hair")) kind[b] = 3;
            else if (name.StartsWith("hand_") || name.StartsWith("thumb_") || name.StartsWith("index_") ||
                     name.StartsWith("middle_") || name.StartsWith("ring_") || name.StartsWith("pinky_")) kind[b] = 2;
        }

        var result = new double[weights.Length];
        faceWeights = new double[weights.Length];
        hairWeights = new double[weights.Length];
        for (int v = 0; v < weights.Length; v++)
        {
            BoneWeight w = weights[v];
            double face = 0, hand = 0, hair = 0;
            Accumulate(kind, w.boneIndex0, w.weight0, ref face, ref hand, ref hair);
            Accumulate(kind, w.boneIndex1, w.weight1, ref face, ref hand, ref hair);
            Accumulate(kind, w.boneIndex2, w.weight2, ref face, ref hand, ref hair);
            Accumulate(kind, w.boneIndex3, w.weight3, ref face, ref hand, ref hair);
            faceWeights[v] = face;
            hairWeights[v] = hair;
            result[v] = 1.0 + face * 7.0 + hand * 2.0 + hair * 3.0;
        }
        return result;
    }

    private static void Accumulate(byte[] kind, int bone, float weight, ref double face, ref double hand, ref double hair)
    {
        if (weight <= 0f || bone < 0 || bone >= kind.Length) return;
        if (kind[bone] == 1) face += weight;
        else if (kind[bone] == 2) hand += weight;
        else if (kind[bone] == 3) hair += weight;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
