using UnityEngine;

/// <summary>
/// A single double-sided page. The mesh is created at runtime/editor preview and
/// its vertices are continuously bent, not replaced by a rigid page-turn animation.
/// A page uses two materials (front and back) and a spine at local X = 0.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class UBCOJournalDeformablePage : MonoBehaviour
{
    [Header("Page dimensions (metres)")]
    public float pageWidth = 0.185f;
    public float pageHeight = 0.238f;
    [Range(8, 64)] public int across = 32;
    [Range(4, 32)] public int along = 12;

    [Header("Preview (0 = right, 1 = left)")]
    [Range(0f, 1f)] public float turnProgress = 0f;
    [Range(0f, 0.10f)] public float extraCurl = 0f;

    private Mesh _mesh;
    private MeshFilter _filter;
    private float _previousProgress = -10f;
    private float _previousCurl = -10f;
    private int _lastAcross, _lastAlong;
    private float _lastWidth, _lastHeight;
    private Vector3[] _vertices;

    private void OnEnable() { EnsureMesh(); Refresh(); }
    private void OnValidate() { across = Mathf.Clamp(across, 8, 64); along = Mathf.Clamp(along, 4, 32); }

    private void Update()
    {
        if (_mesh == null || _lastAcross != across || _lastAlong != along ||
            !Mathf.Approximately(_lastWidth, pageWidth) || !Mathf.Approximately(_lastHeight, pageHeight))
            EnsureMesh();
        if (Mathf.Abs(_previousProgress - turnProgress) > 0.0001f ||
            Mathf.Abs(_previousCurl - extraCurl) > 0.0001f)
            Refresh();
    }

    public void SetTurn(float t, float curl = 0f)
    {
        turnProgress = Mathf.Clamp01(t);
        extraCurl = Mathf.Clamp(curl, 0f, 0.1f);
        EnsureMesh();
        Refresh();
    }

    private void EnsureMesh()
    {
        if (_filter == null) _filter = GetComponent<MeshFilter>();
        if (_mesh != null && _lastAcross == across && _lastAlong == along &&
            Mathf.Approximately(_lastWidth, pageWidth) && Mathf.Approximately(_lastHeight, pageHeight)) return;

        ClearMesh();
        _lastAcross = across;
        _lastAlong = along;
        _lastWidth = pageWidth;
        _lastHeight = pageHeight;
        _mesh = new Mesh { name = name + "_LiveBendingMesh", hideFlags = HideFlags.HideAndDontSave };
        _mesh.MarkDynamic();
        _filter.sharedMesh = _mesh;

        int sideCount = (across + 1) * (along + 1);
        _vertices = new Vector3[sideCount * 2];
        var uv = new Vector2[_vertices.Length];
        int[] top = new int[across * along * 6];
        int[] bottom = new int[top.Length];

        for (int i = 0; i <= across; i++)
        for (int j = 0; j <= along; j++)
        {
            int k = i * (along + 1) + j;
            uv[k] = new Vector2(i / (float)across, j / (float)along);
            uv[k + sideCount] = uv[k];
        }

        int n = 0;
        for (int i = 0; i < across; i++)
        for (int j = 0; j < along; j++)
        {
            int a = i * (along + 1) + j;
            int b = a + 1;
            int c = a + along + 1;
            int d = c + 1;
            // Looking down on the unturned book, this face points upwards.
            top[n] = a; top[n + 1] = b; top[n + 2] = c;
            top[n + 3] = b; top[n + 4] = d; top[n + 5] = c;
            bottom[n] = a + sideCount; bottom[n + 1] = c + sideCount; bottom[n + 2] = b + sideCount;
            bottom[n + 3] = b + sideCount; bottom[n + 4] = c + sideCount; bottom[n + 5] = d + sideCount;
            n += 6;
        }
        _mesh.vertices = _vertices;
        _mesh.uv = uv;
        _mesh.subMeshCount = 2;
        _mesh.SetTriangles(top, 0);
        _mesh.SetTriangles(bottom, 1);
        _previousProgress = -10f;
    }

    private void Refresh()
    {
        if (_mesh == null) return;
        float angle = turnProgress * Mathf.PI;
        float s = Mathf.Sin(angle);
        float c = Mathf.Cos(angle);
        // While closed, pages keep their original right-side Y positions.
        // When flipped left, the front cover must be BELOW page 01, which
        // in turn must be BELOW page 02. Apply the layer correction inside
        // the deformable mesh so neither the prefab transforms nor Grip
        // hit-testing are changed.
        float flippedWeight = turnProgress * turnProgress * (3f - 2f * turnProgress);
        float turnedSideRaise = GetLeftStackRaise() * flippedWeight;
        int sideCount = (across + 1) * (along + 1);
        for (int i = 0; i <= across; i++)
        {
            float u = i / (float)across;
            float arch = Mathf.Sin(u * Mathf.PI);
            float x = pageWidth * u * c + arch * 0.018f * s;
            float y = pageWidth * u * s * 0.82f + arch * (0.025f * s + extraCurl)
                      + turnedSideRaise;
            // A slight twist along the free edge makes the curl less mechanical.
            for (int j = 0; j <= along; j++)
            {
                float v = j / (float)along;
                float twist = Mathf.Sin(v * Mathf.PI) * u * (1f-u) * 0.006f * s;
                int k = i * (along + 1) + j;
                Vector3 vertex = new Vector3(x, y + twist, (v - 0.5f) * pageHeight);
                _vertices[k] = vertex;
                _vertices[k + sideCount] = vertex;
            }
        }
        _mesh.vertices = _vertices;
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
        _previousProgress = turnProgress;
        _previousCurl = extraCurl;
    }

    // Determine the correct left-side stacking from the EXISTING sibling
    // order in the prefab (cover, page 01, page 02). This is calculated
    // without a new serialized setting, prefab edits, or controller changes.
    private float GetLeftStackRaise()
    {
        Transform parent = transform.parent;
        if (parent == null) return 0f;

        int lowerPageCount = 0;
        float highestOriginalY = float.NegativeInfinity;
        int myIndex = transform.GetSiblingIndex();
        for (int i = 0; i < myIndex; i++)
        {
            UBCOJournalDeformablePage lowerPage = parent.GetChild(i)
                .GetComponent<UBCOJournalDeformablePage>();
            if (lowerPage == null) continue;
            lowerPageCount++;
            highestOriginalY = Mathf.Max(highestOriginalY,
                                         lowerPage.transform.localPosition.y);
        }

        if (lowerPageCount == 0) return 0f; // cover remains at its old height
        // 2 mm of separation for each successive left-side page.
        float requiredY = highestOriginalY + lowerPageCount * 0.002f;
        return Mathf.Max(0f, requiredY - transform.localPosition.y);
    }

    private void OnDisable() { ClearMesh(); }
    private void OnDestroy() { ClearMesh(); }
    private void ClearMesh()
    {
        if (_mesh == null) return;
        if (_filter != null && _filter.sharedMesh == _mesh) _filter.sharedMesh = null;
        if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
        _mesh = null;
    }
}
