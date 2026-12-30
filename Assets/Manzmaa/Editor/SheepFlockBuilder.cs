using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Manzmaa > Wool Patches On All Sheep. Replaces every sheep without wool patches by a copy of a sheep that
/// has them, in the same place, and gives the whole flock what <see cref="SheepFleece"/> needs: the loose tufts as a
/// prefab, and the same patches joined into one light mesh per bone. Can be run again. Save the scene afterwards.
/// </summary>
static class SheepFlockBuilder
{
    const string Art = "Assets/Manzmaa/Art/MilkTea";
    const string CoatPath = Art + "/SheepCoat.prefab";
    const string PatchesName = "WoolPatches";
    const int Wool = 8;                // the layer of the tufts
    const int FullCoat = 180;
    const int CornersPerTuft = 38;     // of 114, in the joined patches

    [MenuItem("Tools/Manzmaa/Wool Patches On All Sheep")]
    static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Leave Play mode first."); return; }
        SheepWanderer[] flock = Object.FindObjectsByType<SheepWanderer>(FindObjectsInactive.Include);
        SheepWanderer model = flock.FirstOrDefault(s => Tufts(s).Count >= FullCoat);
        if (model == null) { Debug.LogError("Wool Patches On All Sheep: no sheep in the scene has all its wool patches."); return; }
        Directory.CreateDirectory(Art);

        GameObject coat = SaveCoat(model);
        Dictionary<string, Mesh> joined = JoinPatches(model);

        // The bare sheep go, and copies of the woolly one take their places.
        int swapped = 0;
        foreach (SheepWanderer s in flock)
        {
            if (Tufts(s).Count > 0 || s.transform.GetComponentsInChildren<Transform>(true).Any(t => t.name == PatchesName)) continue;
            Transform old = s.transform, parent = old.parent;
            string name = old.name;
            Vector3 at = old.localPosition, size = old.localScale;
            Quaternion facing = old.localRotation;
            int place = old.GetSiblingIndex();
            bool active = old.gameObject.activeSelf;

            Selection.activeGameObject = model.gameObject;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            GameObject copy = Selection.activeGameObject;
            if (copy == null || copy == model.gameObject) { Debug.LogError("Wool Patches On All Sheep: copying a sheep failed."); return; }
            foreach (Transform tuft in Tufts(copy.GetComponent<SheepWanderer>())) Object.DestroyImmediate(tuft.gameObject);
            Object.DestroyImmediate(old.gameObject);
            copy.name = name;
            copy.transform.SetParent(parent, false);
            copy.transform.SetLocalPositionAndRotation(at, facing);
            copy.transform.localScale = size;
            copy.transform.SetSiblingIndex(place);
            copy.SetActive(active);
            swapped++;
        }
        Selection.activeGameObject = null;

        flock = Object.FindObjectsByType<SheepWanderer>(FindObjectsInactive.Include);
        foreach (SheepWanderer s in flock)
        {
            if (!s.TryGetComponent(out SheepFleece fleece)) fleece = s.gameObject.AddComponent<SheepFleece>();
            var renderers = new List<Renderer>();
            foreach (Transform old in s.GetComponentsInChildren<Transform>(true).Where(t => t.name == PatchesName).ToArray()) Object.DestroyImmediate(old.gameObject);
            bool loose = Tufts(s).Count > 0;
            MeshRenderer like = Tufts(model)[0].GetComponent<MeshRenderer>();
            foreach (var pair in joined)
            {
                Transform bone = s.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == pair.Key);
                if (bone == null) { Debug.LogError($"{s.name} has no bone {pair.Key}.", s); continue; }
                var go = new GameObject(PatchesName, typeof(MeshFilter), typeof(MeshRenderer));      // not on the Wool layer: it can't be cut
                go.transform.SetParent(bone, false);
                go.GetComponent<MeshFilter>().sharedMesh = pair.Value;
                var r = go.GetComponent<MeshRenderer>();
                EditorUtility.CopySerialized(like, r);
                r.enabled = !loose;                                                                  // the loose tufts are there already
                renderers.Add(r);
            }
            var so = new SerializedObject(fleece);
            so.FindProperty("coat").objectReferenceValue = coat;
            var list = so.FindProperty("patches");
            list.arraySize = renderers.Count;
            for (int i = 0; i < renderers.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fleece);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(model.gameObject.scene);
        Debug.Log($"Wool Patches On All Sheep: {flock.Length} sheep, {swapped} replaced, " +
                  $"{joined.Values.Sum(m => m.vertexCount)} corners in the joined patches. Save the scene.");
    }

    static List<Transform> Tufts(SheepWanderer sheep) =>
        sheep.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.gameObject.layer == Wool).Select(r => r.transform).ToList();

    /// <summary>The loose tufts of this sheep, in one group per bone, switched off.</summary>
    static GameObject SaveCoat(SheepWanderer model)
    {
        var coat = new GameObject("SheepCoat");
        foreach (Transform t in Tufts(model))
        {
            Transform group = coat.transform.Find(t.parent.name);
            if (group == null) { group = new GameObject(t.parent.name).transform; group.SetParent(coat.transform, false); }
            GameObject tuft = Object.Instantiate(t.gameObject, group, false);
            tuft.name = t.name;
            tuft.SetActive(false);
        }
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(coat, CoatPath);
        Object.DestroyImmediate(coat);
        return prefab;
    }

    /// <summary>The patches of this sheep, simpler and joined: one mesh per bone, in that bone's space.</summary>
    static Dictionary<string, Mesh> JoinPatches(SheepWanderer model)
    {
        var result = new Dictionary<string, Mesh>();
        foreach (var bone in Tufts(model).GroupBy(t => t.parent))
        {
            var corners = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Transform t in bone)
            {
                Mesh tuft = t.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 toBone = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                Simplify(tuft.vertices.Select(v => toBone.MultiplyPoint3x4(v)).ToList(), tuft.triangles.ToList(), CornersPerTuft, corners, triangles);
            }
            string path = $"{Art}/SheepPatches_{bone.Key.name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = Path.GetFileNameWithoutExtension(path);
            mesh.SetVertices(corners);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            result[bone.Key.name] = mesh;
        }
        return result;
    }

    /// <summary>Joins the two corners nearest each other until only this many are left, and adds the result to the lists.</summary>
    static void Simplify(List<Vector3> v, List<int> tris, int keep, List<Vector3> corners, List<int> triangles)
    {
        Vector3 middle = v.Aggregate(Vector3.zero, (sum, p) => sum + p) / v.Count;
        float before = Mathf.Sqrt(v.Average(p => (p - middle).sqrMagnitude));
        int left = v.Count;
        var refused = new HashSet<(int, int)>();
        while (left > keep)
        {
            (int a, int b) best = (-1, -1);
            float shortest = float.MaxValue;
            for (int i = 0; i < tris.Count; i++)
            {
                int a = tris[i], b = tris[i % 3 == 2 ? i - 2 : i + 1];
                if (a > b) continue;                                 // each edge once: its other triangle runs the other way
                float d = (v[a] - v[b]).sqrMagnitude;
                if (d < shortest && !refused.Contains((a, b))) { shortest = d; best = (a, b); }
            }
            if (best.a < 0) break;
            if (!CanJoin(v, tris, best.a, best.b)) { refused.Add(best); continue; }
            v[best.a] = (v[best.a] + v[best.b]) * 0.5f;
            for (int i = 0; i < tris.Count; i++) if (tris[i] == best.b) tris[i] = best.a;
            for (int i = tris.Count - 3; i >= 0; i -= 3)
                if (tris[i] == tris[i + 1] || tris[i + 1] == tris[i + 2] || tris[i] == tris[i + 2]) tris.RemoveRange(i, 3);
            refused.Clear();
            left--;
        }
        int[] used = tris.Distinct().ToArray();
        float after = Mathf.Sqrt(used.Average(i => (v[i] - middle).sqrMagnitude));
        float grow = Mathf.Clamp(before / after, 1f, 1.12f);         // joining corners makes it a little smaller
        var index = new Dictionary<int, int>();
        foreach (int i in used) { index[i] = corners.Count; corners.Add(middle + (v[i] - middle) * grow); }
        foreach (int i in tris) triangles.Add(index[i]);
    }

    /// <summary>False if joining these corners would fold the surface over or pinch it.</summary>
    static bool CanJoin(List<Vector3> v, List<int> tris, int a, int b)
    {
        var nearA = new HashSet<int>();
        var nearB = new HashSet<int>();
        Vector3 joined = (v[a] + v[b]) * 0.5f;
        for (int i = 0; i < tris.Count; i += 3)
        {
            int p = tris[i], q = tris[i + 1], r = tris[i + 2];
            bool hasA = p == a || q == a || r == a, hasB = p == b || q == b || r == b;
            if (hasA) { nearA.Add(p); nearA.Add(q); nearA.Add(r); }
            if (hasB) { nearB.Add(p); nearB.Add(q); nearB.Add(r); }
            if (hasA == hasB) continue;
            Vector3 P = p == a || p == b ? joined : v[p], Q = q == a || q == b ? joined : v[q], R = r == a || r == b ? joined : v[r];
            Vector3 was = Vector3.Cross(v[q] - v[p], v[r] - v[p]), now = Vector3.Cross(Q - P, R - P);
            if (Vector3.Dot(was, now) < 0.2f * was.magnitude * now.magnitude) return false;
        }
        nearA.IntersectWith(nearB);
        nearA.Remove(a);
        nearA.Remove(b);
        return nearA.Count == 2;
    }
}
