using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Manzmaa Stand-In (safe to re-run): makes the stand-in for Manzmaa out of
    /// "Assets/Models/Manzmaa (2).fbx", which stays as it is.
    ///   - joins its 21 parts into one mesh with one felt material (the colours are in a small palette)
    ///   - takes out most of the triangles
    ///   - adds three faces as blend shapes: Worried, Hopeful and Happy
    /// The result is Assets/Manzmaa/Art/Manzmaa/ManzmaaStandIn.prefab, with its feet on the pivot.
    ///
    /// Tools/Manzmaa/Place Manzmaa (safe to re-run): adds whatever is missing of the "Manzmaa" object
    /// (ManzmaaCharacter, ManzmaaStoryHooks, a collider) and of its places under "ManzmaaSpots". Moods and
    /// spots that are already there stay as they are.
    /// </summary>
    public static class ManzmaaStandInBuilder
    {
        const string Source = "Assets/Models/Manzmaa (2).fbx";
        const string Folder = "Assets/Manzmaa/Art/Manzmaa";
        public const string PrefabPath = Folder + "/ManzmaaStandIn.prefab";
        const string MeshPath = Folder + "/ManzmaaStandIn.asset";
        const string PalettePath = Folder + "/T_ManzmaaStandIn_Palette.png";
        const string MaterialPath = Folder + "/M_ManzmaaStandIn.mat";
        const string FeltDetail = "Assets/LivingGer/Textures/T_Felt_Detail.png";
        const int PaletteCell = 8;

        /// <summary>The share of its triangles a part may keep. The small face parts keep more.</summary>
        static float Keep(string part)
        {
            if (part.Contains("Eyes") || part.Contains("Mouth")) return 0.6f;
            if (part.Contains("Brows") || part.Contains("Sash")) return 0.5f;
            if (part.Contains("Head") || part.Contains("Robe") || part.Contains("Sleeve") || part.Contains("Hand")) return 0.3f;
            return 0.2f;
        }

        class Part
        {
            public string Name;
            public Vector3[] V, N;
            public BoneWeight[] W;
            public int[] T;
            public int Colour;
        }

        [MenuItem("Tools/Manzmaa/Build Manzmaa Stand-In")]
        public static void Run()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (model == null) { Debug.LogError("ManzmaaStandInBuilder: " + Source + " not found."); return; }
            Directory.CreateDirectory(Folder);

            var root = new GameObject("ManzmaaStandIn");
            try
            {
                var rig = UnityEngine.Object.Instantiate(model, root.transform);
                rig.name = "Rig";
                var skins = rig.GetComponentsInChildren<SkinnedMeshRenderer>();
                var bones = skins.SelectMany(s => s.bones).Distinct().ToList();

                int before = 0;
                var colours = new List<Color>();
                var parts = new List<Part>();
                foreach (var skin in skins)
                {
                    before += skin.sharedMesh.triangles.Length / 3;
                    parts.Add(Read(skin, bones, colours));
                }

                // Feet on the pivot.
                float ground = parts.Min(p => p.V.Min(v => v.y));
                rig.transform.localPosition -= Vector3.up * ground;
                foreach (var p in parts)
                    for (int i = 0; i < p.V.Length; i++) p.V[i].y -= ground;

                Mesh mesh = Join(parts, bones, colours.Count);
                foreach (var skin in skins)
                    if (skin.transform.childCount == 0 && !bones.Contains(skin.transform)) UnityEngine.Object.DestroyImmediate(skin.gameObject);
                    else UnityEngine.Object.DestroyImmediate(skin);

                var body = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
                body.transform.SetParent(root.transform, false);
                body.sharedMesh = Save(mesh);
                body.bones = bones.ToArray();
                body.rootBone = bones.FirstOrDefault(b => b.name == "hips") ?? bones[0];
                // Room for the poses, in the root bone's space.
                var bounds = new Bounds();
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mesh.bounds.center + Vector3.Scale(mesh.bounds.extents * 1.15f, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                    Vector3 local = body.rootBone.InverseTransformPoint(corner);
                    if (i == 0) bounds = new Bounds(local, Vector3.zero); else bounds.Encapsulate(local);
                }
                body.localBounds = bounds;
                body.sharedMaterial = FeltMaterial(colours);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[ManzmaaStandInBuilder] {skins.Length} parts, {before} triangles -> 1 mesh, {mesh.triangles.Length / 3} triangles, {mesh.vertexCount} vertices, {mesh.bounds.size.y:F2} m tall.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // ---- In the scene ------------------------------------------------------------

        // Feet (x, z; the height is found by looking down) and the direction they face, in degrees.
        static readonly (ManzmaaCharacter.Spot spot, float x, float z, float yaw)[] Spots =
        {
            (ManzmaaCharacter.Spot.Arrival, 3.7f, 5.55f, 120f),
            (ManzmaaCharacter.Spot.Sheep, -16f, 10.6f, 180f),
            (ManzmaaCharacter.Spot.Beating, -1.9f, 9.2f, -60f),
            (ManzmaaCharacter.Spot.Felting, -5.33f, 3.53f, 25f),   // 1.25 m clear of the bigger felting table
            (ManzmaaCharacter.Spot.Inside, 7.6f, 7.3f, -125f),
        };

        struct Look
        {
            public string Face; public float LooksAtPlayer; public (string bone, float x, float y, float z)[] Pose;
        }

        // For the stand-in. Its arms are straight out in its own pose, so every mood brings them down.
        static readonly Dictionary<ManzmaaCharacter.Mood, Look> Looks = new Dictionary<ManzmaaCharacter.Mood, Look>
        {
            [ManzmaaCharacter.Mood.Worried] = new Look
            {
                Face = "Worried", LooksAtPlayer = 0f, Pose = new[]
                {
                    ("spine", 7f, 0f, 0f), ("head", 12f, 0f, 6f),
                    ("upper_arm.L", -40f, 0f, 62f), ("forearm.L", -42f, 66f, 0f),
                    ("upper_arm.R", -40f, 0f, -62f), ("forearm.R", -42f, -66f, 0f),
                }
            },
            [ManzmaaCharacter.Mood.Hopeful] = new Look
            {
                Face = "Hopeful", LooksAtPlayer = 1f, Pose = new[]
                {
                    ("spine", -2f, 0f, 0f), ("head", -3f, 0f, -3f),
                    ("upper_arm.L", 0f, 0f, 62f), ("forearm.L", -22f, 10f, 0f),
                    ("upper_arm.R", 0f, 0f, -62f), ("forearm.R", -22f, -10f, 0f),
                }
            },
            [ManzmaaCharacter.Mood.Happy] = new Look
            {
                Face = "Happy", LooksAtPlayer = 1f, Pose = new[]
                {
                    ("spine", -4f, 0f, 0f), ("head", -5f, 0f, 4f),
                    ("upper_arm.L", -20f, 0f, 34f), ("forearm.L", -30f, 0f, -10f),
                    ("upper_arm.R", -20f, 0f, -34f), ("forearm.R", -30f, 0f, 10f),
                }
            },
        };

        [MenuItem("Tools/Manzmaa/Place Manzmaa")]
        public static void Place()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Run(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath); }

            var character = UnityEngine.Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
            if (character == null)
            {
                var made = new GameObject("Manzmaa");
                Undo.RegisterCreatedObjectUndo(made, "Place Manzmaa");
                character = made.AddComponent<ManzmaaCharacter>();
            }
            GameObject manzmaa = character.gameObject;
            if (manzmaa.GetComponent<CapsuleCollider>() == null)
                Undo.AddComponent<CapsuleCollider>(manzmaa).radius = 0.3f;      // keeps the player from walking through

            var so = new SerializedObject(character);
            if (so.FindProperty("modelPrefab").objectReferenceValue == null) so.FindProperty("modelPrefab").objectReferenceValue = prefab;
            FillMoods(so.FindProperty("moods"));
            FillSpots(so.FindProperty("spots"));
            so.ApplyModifiedProperties();
            var first = Spots[0];
            Transform arrival = GameObject.Find("ManzmaaSpots/" + first.spot)?.transform;
            if (arrival != null) manzmaa.transform.SetPositionAndRotation(arrival.position, arrival.rotation);

            var hooks = manzmaa.GetComponent<ManzmaaStoryHooks>();
            if (hooks == null) hooks = Undo.AddComponent<ManzmaaStoryHooks>(manzmaa);
            so = new SerializedObject(hooks);
            SerializedProperty list = so.FindProperty("hooks");
            if (list.arraySize == 0)
            {
                list.arraySize = Enum.GetValues(typeof(ManzmaaStoryHooks.Moment)).Length;
                for (int i = 0; i < list.arraySize; i++) list.GetArrayElementAtIndex(i).FindPropertyRelative("moment").enumValueIndex = i;
                so.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(manzmaa.scene);
            Debug.Log("[ManzmaaStandInBuilder] Manzmaa is in the scene.");
        }

        static void FillMoods(SerializedProperty list)
        {
            if (list.arraySize > 0) return;
            foreach (var look in Looks)
            {
                list.arraySize++;
                SerializedProperty item = list.GetArrayElementAtIndex(list.arraySize - 1);
                item.FindPropertyRelative("mood").enumValueIndex = (int)look.Key;
                item.FindPropertyRelative("face").stringValue = look.Value.Face;
                item.FindPropertyRelative("looksAtPlayer").floatValue = look.Value.LooksAtPlayer;
                SerializedProperty pose = item.FindPropertyRelative("pose");
                pose.arraySize = look.Value.Pose.Length;
                for (int i = 0; i < pose.arraySize; i++)
                {
                    var (bone, x, y, z) = look.Value.Pose[i];
                    pose.GetArrayElementAtIndex(i).FindPropertyRelative("bone").stringValue = bone;
                    pose.GetArrayElementAtIndex(i).FindPropertyRelative("turn").vector3Value = new Vector3(x, y, z);
                }
            }
        }

        static void FillSpots(SerializedProperty list)
        {
            var parent = GameObject.Find("ManzmaaSpots");
            if (parent == null)
            {
                parent = new GameObject("ManzmaaSpots");
                Undo.RegisterCreatedObjectUndo(parent, "Place Manzmaa");
            }
            Physics.SyncTransforms();
            foreach (var (spot, x, z, yaw) in Spots)
            {
                int index = -1;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).FindPropertyRelative("spot").enumValueIndex == (int)spot) index = i;
                if (index < 0) { index = list.arraySize++; list.GetArrayElementAtIndex(index).FindPropertyRelative("spot").enumValueIndex = (int)spot; list.GetArrayElementAtIndex(index).FindPropertyRelative("at").objectReferenceValue = null; }
                SerializedProperty at = list.GetArrayElementAtIndex(index).FindPropertyRelative("at");
                if (at.objectReferenceValue != null) continue;

                var place = parent.transform.Find(spot.ToString());
                if (place == null)
                {
                    place = new GameObject(spot.ToString()).transform;
                    Undo.RegisterCreatedObjectUndo(place.gameObject, "Place Manzmaa");
                    place.SetParent(parent.transform, false);
                    float ground = Physics.Raycast(new Vector3(x, 1.5f, z), Vector3.down, out RaycastHit hit, 5f, 1, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
                    place.SetPositionAndRotation(new Vector3(x, ground, z), Quaternion.Euler(0f, yaw, 0f));
                }
                at.objectReferenceValue = place;
            }
        }

        // ---- Reading and reducing ------------------------------------------------

        /// <summary>One part in the model's own space, as it stands now, with fewer triangles.</summary>
        static Part Read(SkinnedMeshRenderer skin, List<Transform> bones, List<Color> colours)
        {
            Mesh mesh = skin.sharedMesh;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            BoneWeight[] w = mesh.boneWeights;
            Matrix4x4[] toModel = skin.bones.Select((b, i) => b.localToWorldMatrix * mesh.bindposes[i]).ToArray();
            int[] map = skin.bones.Select(b => bones.IndexOf(b)).ToArray();
            for (int i = 0; i < v.Length; i++)
            {
                Matrix4x4 m = toModel[w[i].boneIndex0];
                v[i] = m.MultiplyPoint3x4(v[i]);
                n[i] = m.MultiplyVector(n[i]).normalized;
                w[i].boneIndex0 = map[w[i].boneIndex0]; w[i].boneIndex1 = map[w[i].boneIndex1];
                w[i].boneIndex2 = map[w[i].boneIndex2]; w[i].boneIndex3 = map[w[i].boneIndex3];
            }

            int[] t = Reduce(v, n, mesh.triangles, Keep(skin.name));

            // Only the vertices that are still in use.
            var index = new Dictionary<int, int>();
            for (int i = 0; i < t.Length; i++)
            {
                if (!index.TryGetValue(t[i], out int k)) index[t[i]] = k = index.Count;
                t[i] = k;
            }
            int[] used = index.OrderBy(p => p.Value).Select(p => p.Key).ToArray();

            Color colour = skin.sharedMaterial != null ? skin.sharedMaterial.color : Color.white;
            if (!colours.Contains(colour)) colours.Add(colour);
            return new Part
            {
                Name = skin.name, T = t, Colour = colours.IndexOf(colour),
                V = used.Select(i => v[i]).ToArray(), N = used.Select(i => n[i]).ToArray(), W = used.Select(i => w[i]).ToArray()
            };
        }

        /// <summary>Unity's own mesh reduction: the first level that's within the wanted share.</summary>
        static int[] Reduce(Vector3[] v, Vector3[] n, int[] t, float keep)
        {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, normals = n, triangles = t };
            MeshLodUtility.GenerateMeshLods(mesh, 6);
            int[] best = t;
            for (int lod = 1; lod < mesh.lodCount; lod++)
            {
                int[] fewer = mesh.GetTriangles(0, lod, true);
                if (fewer.Length < t.Length * keep * 0.6f) break;      // too coarse: the level before stays
                best = fewer;
                if (best.Length <= t.Length * keep * 1.2f) break;
            }
            best = (int[])best.Clone();
            UnityEngine.Object.DestroyImmediate(mesh);
            return best;
        }

        // ---- Joining ---------------------------------------------------------------

        static Mesh Join(List<Part> parts, List<Transform> bones, int colours)
        {
            var face = new Face(parts.First(p => p.Name.EndsWith("Head")));
            parts.Add(OpenEyes(parts.First(p => p.Name.EndsWith("Eyes")), face, out Vector3[] open));

            var mesh = new Mesh { name = "ManzmaaStandIn" };
            mesh.vertices = parts.SelectMany(p => p.V).ToArray();
            mesh.normals = parts.SelectMany(p => p.N).ToArray();
            mesh.uv = parts.SelectMany(p => Enumerable.Repeat(new Vector2((p.Colour + 0.5f) / colours, 0.5f), p.V.Length)).ToArray();
            mesh.boneWeights = parts.SelectMany(p => p.W).ToArray();
            var triangles = new List<int>();
            int start = 0;
            foreach (var p in parts) { foreach (int i in p.T) triangles.Add(i + start); start += p.V.Length; }
            mesh.triangles = triangles.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix).ToArray();   // the joined mesh sits on the root, at the origin

            AddFace(mesh, parts, face, open, "Worried", eyes: true, mouth: -0.6f, mouthWidth: 0.66f, mouthUp: -0.042f, brows: 0.42f, browsUp: 0.012f);
            AddFace(mesh, parts, face, open, "Hopeful", eyes: true, mouth: 0.6f, mouthWidth: 0.8f, mouthUp: 0f, brows: 0.12f, browsUp: 0.014f);
            AddFace(mesh, parts, face, open, "Happy", eyes: false, mouth: 1.25f, mouthWidth: 1.12f, mouthUp: 0f, brows: 0f, browsUp: 0.01f);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Faces -----------------------------------------------------------------

        /// <summary>The front of the head, to keep the eyes, brows and mouth lying on it when they move.</summary>
        class Face
        {
            readonly Vector3[] _v; readonly int[] _t;
            public Face(Part head) { _v = head.V; _t = head.T; }

            /// <summary>How far forward (+Z) the face is at this place. False beside it.</summary>
            public bool Front(float x, float y, out float z)
            {
                z = float.MinValue;
                for (int i = 0; i < _t.Length; i += 3)
                {
                    Vector3 a = _v[_t[i]], b = _v[_t[i + 1]], c = _v[_t[i + 2]];
                    if (x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) || x > Mathf.Max(a.x, Mathf.Max(b.x, c.x))) continue;
                    if (y < Mathf.Min(a.y, Mathf.Min(b.y, c.y)) || y > Mathf.Max(a.y, Mathf.Max(b.y, c.y))) continue;
                    float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                    if (Mathf.Abs(d) < 1e-12f) continue;
                    float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d;
                    float v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    z = Mathf.Max(z, u * a.z + v * b.z + (1f - u - v) * c.z);
                }
                return z > float.MinValue;
            }
        }

        /// <param name="eyes">Open round eyes instead of the smiling arcs.</param>
        /// <param name="mouth">1 = the smile as modelled, 0 = straight, below 0 = turned down.</param>
        /// <param name="brows">How much the inner ends go up (worried).</param>
        static void AddFace(Mesh mesh, List<Part> parts, Face face, Vector3[] open, string name, bool eyes, float mouth, float mouthWidth, float mouthUp, float brows, float browsUp)
        {
            var dv = new Vector3[mesh.vertexCount];
            var dn = new Vector3[mesh.vertexCount];
            int start = 0;
            foreach (var p in parts)
            {
                Vector3[] to = null;
                if (eyes && p.Name == "OpenEyes")
                {
                    for (int i = 0; i < open.Length; i++) dv[start + i] = open[i] - p.V[i];
                }
                else if (eyes && p.Name.EndsWith("Eyes"))
                {
                    // Gone into the head.
                    Vector3 l = Middle(p, true), q = Middle(p, false);
                    for (int i = 0; i < p.V.Length; i++) dv[start + i] = (p.V[i].x < 0f ? l : q) + Vector3.back * 0.03f - p.V[i];
                }
                else if (p.Name.EndsWith("Brows")) to = BothSides(p, v => Brow(v, brows, browsUp));
                else if (p.Name.EndsWith("Mouth")) to = Mouth(p.V, mouth, mouthWidth, mouthUp);
                if (to != null)
                {
                    for (int i = 0; i < to.Length; i++)
                        if (face.Front(p.V[i].x, p.V[i].y, out float z0) && face.Front(to[i].x, to[i].y, out float z1)) to[i].z += z1 - z0;
                    Vector3[] n0 = Normals(p.V, p.T), n1 = Normals(to, p.T);
                    for (int i = 0; i < to.Length; i++)
                    {
                        dv[start + i] = to[i] - p.V[i];
                        dn[start + i] = n1[i] - n0[i];
                    }
                }
                start += p.V.Length;
            }
            mesh.AddBlendShapeFrame(name, 100f, dv, dn, null);
        }

        static Vector3[] Normals(Vector3[] v, int[] t)
        {
            var mesh = new Mesh { vertices = v, triangles = t };
            mesh.RecalculateNormals();
            Vector3[] n = mesh.normals;
            UnityEngine.Object.DestroyImmediate(mesh);
            return n;
        }

        static Vector3[] BothSides(Part p, Func<Vector3[], Vector3[]> change)
        {
            var result = (Vector3[])p.V.Clone();
            foreach (bool left in new[] { true, false })
            {
                int[] side = Enumerable.Range(0, p.V.Length).Where(i => p.V[i].x < 0f == left).ToArray();
                Vector3[] changed = change(side.Select(i => p.V[i]).ToArray());
                for (int i = 0; i < side.Length; i++) result[side[i]] = changed[i];
            }
            return result;
        }

        /// <summary>An arc-shaped tube: y = low + bend * (x - middle)^2, fitted through its vertices.</summary>
        struct Arc
        {
            public float Middle, Half, Low, Bend;
            public Arc(Vector3[] v)
            {
                float min = v.Min(p => p.x), max = v.Max(p => p.x), middle = (min + max) * 0.5f;
                Middle = middle; Half = (max - min) * 0.5f;
                double n = v.Length, s2 = 0, s4 = 0, sy = 0, s2y = 0;
                foreach (var p in v) { double q = (p.x - middle) * (p.x - middle); s2 += q; s4 += q * q; sy += p.y; s2y += q * p.y; }
                double d = n * s4 - s2 * s2;
                Bend = (float)((n * s2y - s2 * sy) / d);
                Low = (float)((sy - Bend * s2) / n);
            }
            public float At(float x) => Low + Bend * (x - Middle) * (x - Middle);
            public float Centre => Low + Bend * Half * Half * 0.5f;
        }

        static Vector3[] Mouth(Vector3[] v, float bend, float width, float up)
        {
            var arc = new Arc(v);
            return v.Select(p =>
            {
                float curve = arc.At(p.x) - arc.Centre;
                return new Vector3(arc.Middle + (p.x - arc.Middle) * width, p.y - arc.At(p.x) + arc.Centre + curve * bend + up, p.z);
            }).ToArray();
        }

        /// <summary>Two ovals lying on the face, where the smiling eyes are. Only the Worried and Hopeful
        /// faces show them: without those, all their points are in one place inside the head.</summary>
        static Part OpenEyes(Part smiling, Face face, out Vector3[] open)
        {
            const float HalfWidth = 0.019f, HalfHeight = 0.027f, Depth = 0.008f;
            const int Around = 14, Rings = 5;
            var v = new List<Vector3>(); var hidden = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            foreach (bool left in new[] { true, false })
            {
                Vector3 eye = Middle(smiling, left);
                face.Front(eye.x, eye.y, out float front);
                int start = v.Count;
                for (int ring = 0; ring <= Rings; ring++)          // from the front (0) to the rim
                    for (int k = 0; k < Around; k++)
                    {
                        float out_ = ring * 0.5f * Mathf.PI / Rings, turn = k * 2f * Mathf.PI / Around;
                        var d = new Vector3(Mathf.Sin(out_) * Mathf.Cos(turn), Mathf.Sin(out_) * Mathf.Sin(turn), Mathf.Cos(out_));
                        var p = new Vector3(eye.x + d.x * HalfWidth, eye.y + d.y * HalfHeight, 0f);
                        p.z = (face.Front(p.x, p.y, out float z) ? z : front) + d.z * Depth + 0.002f;
                        v.Add(p); hidden.Add(new Vector3(eye.x, eye.y, front - 0.03f)); n.Add(d);
                        if (ring == Rings) continue;
                        int a = start + ring * Around + k, b = start + ring * Around + (k + 1) % Around;
                        t.AddRange(new[] { a, a + Around, b + Around, a, b + Around, b });
                    }
            }
            open = v.ToArray();
            return new Part
            {
                Name = "OpenEyes", V = hidden.ToArray(), N = n.ToArray(), T = t.ToArray(), Colour = smiling.Colour,
                W = Enumerable.Repeat(smiling.W[0], v.Count).ToArray()      // the eyes only follow the head
            };
        }

        static Vector3 Middle(Part p, bool left)
        {
            var side = p.V.Where(v => v.x < 0f == left).ToArray();
            return new Vector3((side.Min(v => v.x) + side.Max(v => v.x)) * 0.5f, (side.Min(v => v.y) + side.Max(v => v.y)) * 0.5f, side.Average(v => v.z));
        }

        static Vector3[] Brow(Vector3[] v, float slant, float up)
        {
            float middle = (v.Min(p => Mathf.Abs(p.x)) + v.Max(p => Mathf.Abs(p.x))) * 0.5f;
            return v.Select(p => new Vector3(p.x, p.y + (middle - Mathf.Abs(p.x)) * slant + up, p.z)).ToArray();
        }

        // ---- Assets ----------------------------------------------------------------

        static Mesh Save(Mesh mesh)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (old == null) { AssetDatabase.CreateAsset(mesh, MeshPath); return mesh; }
            // Refilled, so that the references to it stay. (CopySerialized leaves the old blend shapes on screen.)
            old.Clear();
            old.ClearBlendShapes();
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.uv = mesh.uv;
            old.boneWeights = mesh.boneWeights;
            old.bindposes = mesh.bindposes;
            old.triangles = mesh.triangles;
            Vector3[] dv = new Vector3[mesh.vertexCount], dn = new Vector3[mesh.vertexCount], dt = new Vector3[mesh.vertexCount];
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                mesh.GetBlendShapeFrameVertices(i, 0, dv, dn, dt);
                old.AddBlendShapeFrame(mesh.GetBlendShapeName(i), 100f, dv, dn, null);
            }
            old.RecalculateBounds();
            EditorUtility.SetDirty(old);
            return old;
        }

        static Material FeltMaterial(List<Color> colours)
        {
            var palette = new Texture2D(colours.Count * PaletteCell, PaletteCell, TextureFormat.RGBA32, false);
            for (int x = 0; x < palette.width; x++)
                for (int y = 0; y < palette.height; y++) palette.SetPixel(x, y, colours[x / PaletteCell]);
            File.WriteAllBytes(PalettePath, palette.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(palette);
            AssetDatabase.ImportAsset(PalettePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(PalettePath);
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("LivingGer/Felt"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath));
            material.SetFloat("_FibreContrast", 0.16f);   // calmer than the furniture: it looks like freckles on skin
            material.SetTexture("_FeltDetail", AssetDatabase.LoadAssetAtPath<Texture2D>(FeltDetail));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
