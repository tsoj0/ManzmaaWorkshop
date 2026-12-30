using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Raise Felting Area (safe to re-run): puts the felting work area on a wooden table
    /// the player can stand at.
    ///   - FeltingTable: an object whose origin is on the table's surface, under the middle of the quilt.
    ///     Its Height value moves everything on it. Holds the plank table, the basket stand, the quilt,
    ///     the placed wool, the basket, the roll rod and the spots where the rope handle rests
    ///   - shrinks the quilt, rod and basket to a size that can be reached from one side
    ///   - Drag: the spots on the ground for the dragging step (the roll's path and the player's place)
    /// It then fills in FeltingSequence's references. To use your own table model, put it under
    /// FeltingTable with its surface at the same height as "Table"'s and switch "Table" off; keep "Colliders".
    /// All positions are in FeltingGroup's space: +Z is away from the player, +X is to their right.
    /// </summary>
    public static class FeltingTableBuilder
    {
        const string ArtFolder = "Assets/Manzmaa/Art/FeltingTable";
        const string WoodPath = "Assets/Manzmaa/Materials/Felt/Felt_Env_Wood.mat";
        const string TuftPath = "Assets/Prefabs/WetWoolTuft.prefab";
        const string WorkLayer = "Wool";       // not in the locomotion layers, so nothing on the table blocks the player

        // Meters.
        static readonly Vector2 Quilt = new Vector2(1.8f, 1.35f);   // 1.5x the first size (1.2 x 0.9)
        static readonly Vector2 Top = new Vector2(2.0f, 1.55f);
        const float QuiltToNearEdge = 0.05f;   // the quilt lies close to the player's edge
        const float LegLength = 1.2f;          // longer than the highest table; the rest is in the ground
        const float StandDistance = 0.17f;     // from the table's edge to the player's head
        const float CarryWidth = 0.36f;        // a tuft in the basket and in the hand
        const float RodLength = 1.95f;

        static float NearEdge => -(Quilt.y * 0.5f + QuiltToNearEdge);
        static float TopCentre => NearEdge + Top.y * 0.5f;

        [MenuItem("Tools/Manzmaa/Raise Felting Area")]
        public static void Run()
        {
            var log = new StringBuilder("[FeltingTableBuilder]\n");
            var sequence = Object.FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include);
            if (sequence == null) { Debug.LogError("FeltingTableBuilder: no FeltingSequence in the open scene."); return; }

            var so = new SerializedObject(sequence);
            var grid = so.FindProperty("grid").objectReferenceValue as WoolGrid;
            var supply = so.FindProperty("supply").objectReferenceValue as WoolSupply;
            var rod = so.FindProperty("rollHandle").objectReferenceValue as QuiltRollHandle;
            var pull = so.FindProperty("pullHandle").objectReferenceValue as PullHandle;
            var start = so.FindProperty("playerStart").objectReferenceValue as Transform;
            if (grid == null || supply == null || rod == null || pull == null || start == null)
            {
                Debug.LogError("FeltingTableBuilder: FeltingSequence is missing its grid, supply, roll handle, pull handle or player start.");
                return;
            }

            Transform root = sequence.transform;
            Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Raise Felting Area");
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);
            int layer = LayerMask.NameToLayer(WorkLayer);

            // ---- the raised object
            Transform raised = Child(root, "FeltingTable");
            var table = raised.GetComponent<FeltingTable>();
            if (table == null) table = raised.gameObject.AddComponent<FeltingTable>();
            raised.localRotation = Quaternion.identity;
            table.Height = table.Height;       // applies it

            // ---- table and basket stand
            Clear(raised, "Table");
            Clear(raised, "BasketStand");
            Clear(raised, "Colliders");
            Model(raised, "Table", new Vector3(0f, 0f, TopCentre), TableMesh(Top, 5, 0.05f, 11), "FeltingTable", wood);
            // Right beside the player and a little higher than the table, so the arm barely reaches down.
            Vector3 basketPos = new Vector3(0.74f, 0.12f, NearEdge - 0.4f);
            Model(raised, "BasketStand", basketPos, TableMesh(new Vector2(0.78f, 0.74f), 4, 0.036f, 5), "BasketStand", wood);

            Transform colliders = Child(raised, "Colliders");
            // What water lands on. It doesn't stop the player, who may stand right at the edge.
            Box(colliders, "TableTop", new Vector3(0f, -0.025f, TopCentre), new Vector3(Top.x, 0.05f, Top.y), layer);
            // What does stop the player: smaller than the top, so leaning a little over it is fine.
            Box(colliders, "TableBlocker", new Vector3(0f, -0.6f, TopCentre), new Vector3(Top.x - 0.4f, 1.1f, Top.y - 0.5f), 0);
            Box(colliders, "StandBlocker", basketPos + Vector3.down * 0.65f, new Vector3(0.45f, 1.2f, 0.45f), 0);

            // ---- quilt
            Transform quilt = grid.transform;
            quilt.SetParent(raised, false);
            quilt.localPosition = new Vector3(0f, 0.002f, 0f);
            quilt.localRotation = Quaternion.identity;
            quilt.localScale = new Vector3(Quilt.x / grid.quiltSize.x, Quilt.y / grid.quiltSize.y, Quilt.y / grid.quiltSize.y);
            Set(grid, p => { p.FindProperty("lineWidth").floatValue = 0.008f; p.FindProperty("dropMargin").floatValue = 0.15f; });
            if (grid.woolParent != null)
            {
                grid.woolParent.SetParent(raised, false);
                Reset(grid.woolParent);
            }

            // ---- basket
            PlaceBasket(supply, raised, basketPos, log);

            // ---- roll rod
            rod.transform.SetParent(raised, false);
            Reset(rod.transform);
            rod.gameObject.layer = layer;
            Transform rodModel = rod.transform.Find("Rod");
            if (rodModel != null) rodModel.localScale = new Vector3(0.045f, RodLength * 0.5f, 0.045f);
            var rodBox = rod.GetComponent<BoxCollider>();
            // Reaches up and back towards the player, so the rod can be pushed on from wherever it is.
            rodBox.center = new Vector3(0f, 0.05f, -0.11f);
            rodBox.size = new Vector3(RodLength, 0.28f, 0.44f);
            Set(rod, p =>
            {
                p.FindProperty("restHeight").floatValue = 0.06f;
                p.FindProperty("model").objectReferenceValue = rodModel;
                p.FindProperty("pushGain").floatValue = 2f;
                p.FindProperty("finishAt").floatValue = 0.55f;
                p.FindProperty("finishTime").floatValue = 1f;
            });

            // ---- rope handle and where it rests
            pull.transform.SetParent(root, false);
            pull.gameObject.layer = layer;
            Transform pullModel = pull.transform.Find("Rod");
            if (pullModel != null) pullModel.localScale = new Vector3(0.05f, 0.17f, 0.05f);
            pull.GetComponent<BoxCollider>().size = new Vector3(0.46f, 0.24f, 0.24f);
            Set(pull, p => p.FindProperty("ropeWidth").floatValue = 0.018f);

            Transform spots = Child(raised, "HandleSpots");
            Reset(spots);
            // Measured from the quilt's near edge, so they stay as close to the player whatever the quilt's size.
            Transform wrap = Spot(spots, "Wrap", new Vector3(0f, 0.22f, NearEdge + 0.22f));
            Transform unroll = Spot(spots, "Unroll", new Vector3(0f, 0.22f, NearEdge + 0.22f));
            Transform fold1 = Spot(spots, "Fold1", new Vector3(0.54f, 0.18f, NearEdge + 0.22f));   // towards the right edge of the felt
            Transform fold2 = Spot(spots, "Fold2", new Vector3(-0.2f, 0.2f, NearEdge + 0.26f));
            Transform bar = Spot(raised, "BarSpot", new Vector3(0f, 0.36f, TopCentre + Top.y * 0.5f));

            // ---- player and drag lane
            start.localPosition = new Vector3(0f, start.localPosition.y, NearEdge - StandDistance);
            start.localRotation = Quaternion.identity;

            Transform drag = Child(root, "Drag");
            Reset(drag);
            const float laneZ = -1.5f;         // clear of the table and the basket stand
            Transform stand = Spot(drag, "PlayerStand", new Vector3(0f, start.localPosition.y, laneZ));
            stand.localRotation = Quaternion.Euler(0f, -90f, 0f);   // facing left, towards the roll
            Transform dragHandle = Spot(stand, "HandleSpot", new Vector3(0f, 0.96f, 0.42f));
            Transform from = Spot(drag, "DragStart", new Vector3(-3.2f, 0f, laneZ));   // the long roll clears the table
            var to = so.FindProperty("dragEnd").objectReferenceValue as Transform;
            if (to == null) to = new GameObject("DragEnd").transform;
            to.SetParent(drag, false);
            to.localPosition = new Vector3(-1.5f, 0f, laneZ);
            to.localRotation = Quaternion.identity;

            // ---- wiring
            void Ref(string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
            void Num(string name, float value) => so.FindProperty(name).floatValue = value;
            Ref("table", table);
            Ref("wrapHandleSpot", wrap);
            Ref("unrollHandleSpot", unroll);
            Ref("fold1HandleSpot", fold1);
            Ref("fold2HandleSpot", fold2);
            Ref("dragHandleSpot", dragHandle);
            Ref("tableBarSpot", bar);
            Ref("dragStart", from);
            Ref("dragEnd", to);
            Ref("dragStand", stand);
            Num("wrapPullDistance", 0.6f);
            Num("dragPullDistance", 1.5f);
            Num("unrollPullDistance", 0.6f);
            Num("foldPullDistance", 0.6f);
            Num("foldFinishAt", 0.5f);
            Num("rollSlide", 0.3f);
            Num("soakMargin", 0.15f);
            Num("rollWaterRadius", 0.35f);
            Num("feltThickness", 0.012f);
            Num("barMargin", 0.5f);
            so.ApplyModifiedProperties();

            // Wool in the hand or on the table must not block the player's body.
            var tuft = AssetDatabase.LoadAssetAtPath<GameObject>(TuftPath);
            if (tuft != null && tuft.layer != layer)
            {
                tuft.layer = layer;
                EditorUtility.SetDirty(tuft);
                AssetDatabase.SaveAssetIfDirty(tuft);
                log.AppendLine("WetWoolTuft prefab moved to the Wool layer.");
            }

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            log.AppendLine($"Table {Top.x} x {Top.y} m at {table.Height} m, quilt {Quilt.x} x {Quilt.y} m. Save the scene to keep it.");
            Debug.Log(log.ToString());
        }

        /// <summary>The basket with its three tufts, resized to hand-sized wool, on the stand.</summary>
        static void PlaceBasket(WoolSupply supply, Transform raised, Vector3 position, StringBuilder log)
        {
            Transform basket = supply.transform;
            basket.SetParent(raised, false);
            basket.localPosition = position;
            basket.localRotation = Quaternion.identity;
            basket.localScale = Vector3.one;

            const float ring = CarryWidth * 0.48f;                  // the tufts' centres lie on this circle
            const float width = 2f * ring + CarryWidth + 0.04f;
            const float height = 0.15f;
            const float modelWidth = 0.236f, modelHeight = 0.088f;  // Basket.fbx at scale 1
            Transform model = basket.Find("Basket");
            if (model != null) model.localScale = new Vector3(width / modelWidth, height / modelHeight, width / modelWidth);
            else log.AppendLine("WARNING: WoolBasket has no child called Basket to resize.");

            Set(supply, p =>
            {
                p.FindProperty("carryWidth").floatValue = CarryWidth;
                var slots = p.FindProperty("slots");
                for (int i = 0; i < slots.arraySize; i++)
                {
                    var slot = slots.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                    if (slot == null) continue;
                    float a = (90f + i * 360f / slots.arraySize) * Mathf.Deg2Rad;
                    slot.localPosition = new Vector3(Mathf.Cos(a) * ring, 0.03f + i * 0.012f, Mathf.Sin(a) * ring);
                    slot.localRotation = Quaternion.Euler(0f, 40f + i * 75f, 0f);
                }
            });
        }

        // ---- Meshes -------------------------------------------------------------

        /// <summary>Planks on four log legs with two rails. The origin is the middle of the surface.</summary>
        static Mesh TableMesh(Vector2 top, int planks, float leg, int seed)
        {
            var random = new System.Random(seed);
            float R(float range) => ((float)random.NextDouble() * 2f - 1f) * range;
            var v = new List<Vector3>();
            var t = new List<int>();

            // Planks run left to right, each a little different in length and depth of cut.
            float plank = top.y / planks;
            for (int i = 0; i < planks; i++)
            {
                float z = -top.y * 0.5f + plank * (i + 0.5f);
                float drop = Mathf.Abs(R(0.0025f));
                Beam(v, t, new Vector3(R(0.006f), -0.0225f - drop, z), new Vector3(top.x * 0.5f - 0.008f + R(0.006f), 0.0225f, plank * 0.5f - 0.003f), 0.009f);
            }

            float x = top.x * 0.5f - leg * 2.2f, zLeg = top.y * 0.5f - leg * 2.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                // A batten under the planks, and a rail between the legs lower down.
                Beam(v, t, new Vector3(side * x, -0.07f, 0f), new Vector3(leg * 0.8f, 0.026f, top.y * 0.5f - 0.04f), 0.008f);
                Log(v, t, new Vector3(side * x, -0.5f, -zLeg), new Vector3(side * x, -0.5f, zLeg), leg * 0.55f, leg * 0.5f, random);
                for (int end = -1; end <= 1; end += 2)
                    Log(v, t, new Vector3(side * x, -0.05f, end * zLeg), new Vector3(side * (x + 0.02f), -LegLength, end * (zLeg + 0.02f)), leg * 0.92f, leg * 1.08f, random);
            }

            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A box with bevelled edges: each face inset by the bevel, joined by strips and corners.</summary>
        static void Beam(List<Vector3> v, List<int> t, Vector3 centre, Vector3 half, float bevel)
        {
            Vector3 inner = half - Vector3.one * bevel;
            Vector3 P(int sx, int sy, int sz, int axis)
            {
                var p = new Vector3(sx * inner.x, sy * inner.y, sz * inner.z);
                p[axis] = (axis == 0 ? sx : axis == 1 ? sy : sz) * half[axis];
                return centre + p;
            }

            for (int axis = 0; axis < 3; axis++)
            {
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                int[] s = new int[3];
                Vector3 At(int sAxis, int sa, int sb, int face)
                {
                    s[axis] = sAxis; s[a] = sa; s[b] = sb;
                    return P(s[0], s[1], s[2], face);
                }
                for (int d = -1; d <= 1; d += 2)
                {
                    var outward = Vector3.zero; outward[axis] = d;
                    Quad(v, t, At(d, -1, -1, axis), At(d, 1, -1, axis), At(d, 1, 1, axis), At(d, -1, 1, axis), outward);
                    // The bevel between this face and the next axis' faces.
                    for (int e = -1; e <= 1; e += 2)
                    {
                        var diagonal = outward; diagonal[a] = e;
                        Quad(v, t, At(d, e, -1, axis), At(d, e, 1, axis), At(d, e, 1, a), At(d, e, -1, a), diagonal);
                    }
                }
            }
            for (int c = 0; c < 8; c++)
            {
                int sx = (c & 1) * 2 - 1, sy = (c >> 1 & 1) * 2 - 1, sz = (c >> 2 & 1) * 2 - 1;
                Triangle(v, t, P(sx, sy, sz, 0), P(sx, sy, sz, 1), P(sx, sy, sz, 2), new Vector3(sx, sy, sz));
            }
        }

        /// <summary>A round log between two points, slightly uneven, with smooth sides and flat ends.</summary>
        static void Log(List<Vector3> v, List<int> t, Vector3 from, Vector3 to, float r0, float r1, System.Random random)
        {
            const int sides = 12, rings = 5;
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            var points = new Vector3[rings + 1, sides];
            int first = v.Count;
            for (int r = 0; r <= rings; r++)
            {
                float k = r / (float)rings;
                float radius = Mathf.Lerp(r0, r1, k) * (1f + ((float)random.NextDouble() - 0.5f) * 0.08f);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    points[r, i] = Vector3.Lerp(from, to, k) + (u * Mathf.Cos(angle) + w * Mathf.Sin(angle)) * radius;
                    v.Add(points[r, i]);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    int a = first + r * sides + i, b = first + r * sides + j, c = a + sides, d = b + sides;
                    t.AddRange(new[] { a, b, c, b, d, c });
                }
            // Ends.
            for (int i = 1; i < sides - 1; i++)
            {
                Triangle(v, t, points[0, 0], points[0, i], points[0, i + 1], -axis);
                Triangle(v, t, points[rings, 0], points[rings, i], points[rings, i + 1], axis);
            }
        }

        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Triangle(v, t, a, b, c, outward);
            Triangle(v, t, a, c, d, outward);
        }

        static void Triangle(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) (b, c) = (c, b);
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        // ---- Helpers ------------------------------------------------------------

        static void Model(Transform parent, string name, Vector3 position, Mesh mesh, string asset, Material material)
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(ArtFolder).Replace('\\', '/'), Path.GetFileName(ArtFolder));
            string path = $"{ArtFolder}/{asset}.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
            else
            {
                string keep = saved.name;
                EditorUtility.CopySerialized(mesh, saved);
                saved.name = keep;
                EditorUtility.SetDirty(saved);
                Object.DestroyImmediate(mesh);
            }
            AssetDatabase.SaveAssetIfDirty(saved);

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(go, "Raise Felting Area");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.GetComponent<MeshFilter>().sharedMesh = saved;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void Box(Transform parent, string name, Vector3 centre, Vector3 size, int layer)
        {
            Transform t = Child(parent, name);
            t.localPosition = centre;
            t.gameObject.layer = layer;
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        static Transform Spot(Transform parent, string name, Vector3 position)
        {
            Transform t = Child(parent, name);
            t.localPosition = position;
            return t;
        }

        static Transform Child(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null) return t;
            t = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(t.gameObject, "Raise Felting Area");
            t.SetParent(parent, false);
            return t;
        }

        static void Clear(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }

        static void Reset(Transform t)
        {
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
        }

        static void Set(Object target, System.Action<SerializedObject> edit)
        {
            var p = new SerializedObject(target);
            edit(p);
            p.ApplyModifiedProperties();
        }
    }
}
