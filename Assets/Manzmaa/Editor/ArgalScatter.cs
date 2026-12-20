using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Scatter Argal (safe to re-run: replaces what it made before).
    /// Argal is dried livestock dung, the steppe's fuel. Spreads it over the meadow under
    /// Environment/Argal_Steppe:
    ///   * flat argal cakes: thickest where the herd grazes round the corral and lamb pen, thinning
    ///     out across the open steppe
    ///   * a few gathered argal piles near the gers and the corral, drying for the stove
    /// Each copies the camp's SM_Argal_Cakes_2 (felt dung material, tap-for-info card). Nothing lands
    /// on a path, in or by the river, in a pen, in a ger, on a sheep no-go area or on another prop.
    /// </summary>
    public static class ArgalScatter
    {
        const string GroupName = "Argal_Steppe";
        const string PilePath = "Assets/Models/env/Environment/SM_Argal_Pile.fbx";
        const int Seed = 4117;

        const int NearHerd = 30;       // cakes within ~4-18 m of the pens
        const int Steppe = 45;         // cakes over the open steppe, 12-60 m from camp
        const int Piles = 5;

        [MenuItem("Tools/Manzmaa/Scatter Argal")]
        public static void Menu()
        {
            Debug.Log("[ArgalScatter] " + Scatter());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static string Scatter()
        {
            var env = GameObject.Find("Environment");
            var source = env != null ? env.transform.Find("SM_Argal_Cakes_2") : null;
            if (source == null) return "Environment/SM_Argal_Cakes_2 not found: it's the template.";

            var old = env.transform.Find(GroupName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var group = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(group, "Scatter argal");
            group.transform.SetParent(env.transform, false);

            var ctx = FeltGroundPaint.Context();
            var river = FeltRiver.EdgeDistance();
            var camp = GameObject.Find("Ger_Workshop");
            Vector2 campC = camp != null ? new Vector2(camp.transform.position.x, camp.transform.position.z) : Vector2.zero;
            var rng = new System.Random(Seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var placed = new List<Vector2>();
            bool Free(Vector2 p, float radius)
            {
                foreach (var q in placed) if ((q - p).sqrMagnitude < 2.2f * 2.2f) return false;   // no two touching
                if (river != null && river(p.x, p.y) < 3.5f) return false;                          // dry ground only
                foreach (var g in ctx.gers) if ((p - g.c).magnitude < g.r + 2f) return false;
                foreach (var b in ctx.pens) if (InBox(p, b, 1.2f)) return false;
                foreach (var b in ctx.straw) if (InBox(p, b, 0.8f)) return false;
                foreach (var b in ctx.bareOnly) if (InBox(p, b, 1.5f)) return false;
                foreach (var path in ctx.paths)
                    for (int i = 0; i < path.Length - 1; i++)
                        if (SegDist(p, path[i], path[i + 1]) < 1.8f) return false;
                if (SheepNoGoZone.IsBlocked(new Vector3(p.x, 0f, p.y))) return false;
                // no other prop there (colliders on anything but the ground)
                var centre = new Vector3(p.x, GroundY(p) + 0.6f, p.y);
                foreach (var c in Physics.OverlapBox(centre, new Vector3(radius, 0.55f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                    if (!(c is TerrainCollider) && !c.transform.IsChildOf(group.transform)) return false;
                return true;
            }

            int cakes = 0, piles = 0;

            // 1. round the herd: dung piles up where the sheep spend the night and graze
            foreach (var pen in ctx.pens)
            {
                int want = NearHerd * (pen.hx * pen.hz > 10f ? 2 : 1) / 3;
                for (int tries = 0; tries < want * 30 && want > 0; tries++)
                {
                    float ang = R(0f, Mathf.PI * 2f), dist = Mathf.Max(pen.hx, pen.hz) + R(1.5f, 13f) * Mathf.Sqrt(R(0.15f, 1f));
                    var p = pen.c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                    if (!Free(p, 0.6f)) continue;
                    Cake(source, group.transform, p, R(0.75f, 1.15f), R(0f, 360f), cakes++);
                    placed.Add(p);
                    want--;
                }
            }

            // 2. the open steppe: sparser, further out (but within the grass draw range of somewhere)
            for (int tries = 0, n = 0; tries < Steppe * 40 && n < Steppe; tries++)
            {
                float ang = R(0f, Mathf.PI * 2f), dist = Mathf.Lerp(12f, 60f, Mathf.Sqrt(R(0f, 1f)));
                var p = campC + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                if (!Free(p, 0.6f)) continue;
                Cake(source, group.transform, p, R(0.6f, 1.05f), R(0f, 360f), cakes++);
                placed.Add(p);
                n++;
            }

            // 3. a few gathered piles by the gers and the corral, ready for the stove
            var pileAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PilePath);
            if (pileAsset != null)
            {
                var spots = new List<Vector2>();
                foreach (var g in ctx.gers) spots.Add(g.c);
                foreach (var b in ctx.pens) spots.Add(b.c);
                for (int tries = 0; tries < 400 && piles < Piles && spots.Count > 0; tries++)
                {
                    var c = spots[piles % spots.Count];
                    float ang = R(0f, Mathf.PI * 2f);
                    var p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * R(6f, 11f);
                    if (!Free(p, 1.0f)) continue;
                    Pile(pileAsset, source, group.transform, p, R(0.7f, 0.95f), R(0f, 360f), piles++);
                    placed.Add(p);
                }
            }
            return $"{cakes} argal cake clusters and {piles} piles under Environment/{GroupName}.";
        }

        static void Cake(Transform source, Transform parent, Vector2 p, float scale, float yaw, int i)
        {
            var go = Object.Instantiate(source.gameObject, parent);
            go.name = $"SM_Argal_Cakes_{i + 10:000}";
            Place(go.transform, p, scale, yaw);
            Lighting(go);
        }

        static void Pile(GameObject asset, Transform source, Transform parent, Vector2 p, float scale, float yaw, int i)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = $"SM_Argal_Pile_{i + 1:00}";
            go.layer = source.gameObject.layer;
            var srcRenderer = source.GetComponent<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) mats[k] = srcRenderer.sharedMaterial;   // the same felt dung
                r.sharedMaterials = mats;
                r.gameObject.layer = go.layer;
            }
            Place(go.transform, p, scale, yaw);

            // solid (you can't walk through a knee-high heap) + the info card trigger, like other props
            var b = RenderBounds(go);
            var solid = go.AddComponent<BoxCollider>();
            solid.center = go.transform.InverseTransformPoint(b.center);
            solid.size = Vector3.Scale(b.size, new Vector3(0.8f / go.transform.lossyScale.x, 1f / go.transform.lossyScale.y, 0.8f / go.transform.lossyScale.z));
            var trig = go.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = solid.center;
            trig.size = solid.size * 1.15f;
            EditorUtility.CopySerialized(source.GetComponent<FurnitureInfo>(), go.AddComponent<FurnitureInfo>());
            var info = new SerializedObject(go.GetComponent<FurnitureInfo>());
            var title = info.FindProperty("title");
            if (title != null) { title.stringValue = "Argal pile"; info.ApplyModifiedPropertiesWithoutUndo(); }
            Lighting(go);
        }

        static void Place(Transform t, Vector2 p, float scale, float yaw)
        {
            float y = GroundY(p);
            // sit on the slope
            Vector3 n = Vector3.up;
            var terrain = TerrainAt(p);
            if (terrain != null)
            {
                var td = terrain.terrainData; var o = terrain.GetPosition();
                n = td.GetInterpolatedNormal((p.x - o.x) / td.size.x, (p.y - o.z) / td.size.z);
            }
            t.SetPositionAndRotation(new Vector3(p.x, y - 0.005f, p.y),
                Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f));
            t.localScale = Vector3.one * scale;
        }

        /// <summary>Not baked into the lightmaps (that needs a re-bake): lit by the light probes instead.</summary>
        static void Lighting(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~StaticEditorFlags.ContributeGI);
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            }
        }

        static float GroundY(Vector2 p)
        {
            var t = TerrainAt(p);
            return t != null ? t.SampleHeight(new Vector3(p.x, 0f, p.y)) + t.GetPosition().y : 0f;
        }

        static Terrain TerrainAt(Vector2 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var o = t.GetPosition(); var s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.y >= o.z && p.y <= o.z + s.z) return t;
            }
            return null;
        }

        static Bounds RenderBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static bool InBox(Vector2 p, FeltGroundPaint.Box b, float pad)
        {
            var d = p - b.c;
            return Mathf.Abs(Vector2.Dot(d, b.ax)) < b.hx + pad && Mathf.Abs(Vector2.Dot(d, b.az)) < b.hz + pad;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (a + ab * t - p).magnitude;
        }
    }
}
