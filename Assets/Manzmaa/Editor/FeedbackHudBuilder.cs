using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Feedback HUD (safe to re-run; it replaces its own FeedbackHUD object):
    /// the head-locked parts ManzmaaFeedback shows, in the same felt look as the nav HUD panel.
    ///   - InstructionStrip: a cream felt strip low in the view with the instruction text on it. Only for
    ///     when there's no speech bubble next to Manzmaa (see ManzmaaFeedback)
    ///   - Start: the "Let's help Manzmaa" button that begins the game (ArrivalSequence shows it)
    ///   - EndRestart: a large copy of the nav HUD's Restart button, shown once everything is done
    ///   - HudLookDown on the root: keeps the strip and the button above the felting table when looking down
    /// It then fills in ManzmaaFeedback's and ArrivalSequence's references. Move or resize the objects afterwards as you like;
    /// the canvas is in millimetres (1 unit = 1 mm), at ViewDistance in front of the eyes.
    /// </summary>
    public static class FeedbackHudBuilder
    {
        const string RootName = "FeedbackHUD";
        const string ArtFolder = "Assets/Manzmaa/Art/Hud";
        const string MatFolder = "Assets/Materials/UIPanels/";
        const float ViewDistance = 0.9f;

        // Millimetres on the canvas.
        static readonly Vector2 StripSize = new Vector2(640f, 124f);
        static readonly Vector2 StripPos = new Vector2(0f, -262f);
        const string StartText = "Let's help Manzmaa";
        static readonly Vector2 StartSize = new Vector2(400f, 112f);
        static readonly Vector2 StartPos = new Vector2(0f, -190f);
        const float EndButtonWidth = 260f;
        const float EndScale = 2.5f;            // ManzmaaFeedback.endRestartScale
        const float PanelUnit = 280f;           // the nav panel's model scale (0.28), so the felt fibres match

        [MenuItem("Tools/Manzmaa/Build Feedback HUD")]
        public static void Run()
        {
            var log = new StringBuilder("[FeedbackHudBuilder]\n");
            var rig = Object.FindAnyObjectByType<OVRCameraRig>();
            var feedback = Object.FindAnyObjectByType<ManzmaaFeedback>(FindObjectsInactive.Include);
            var nav = Object.FindAnyObjectByType<LazyFollowPanel>(FindObjectsInactive.Include);
            if (rig == null || feedback == null || nav == null)
            {
                Debug.LogError("FeedbackHudBuilder: needs the camera rig, ManzmaaFeedback and the NavHUD in the scene.");
                return;
            }

            Transform eye = rig.centerEyeAnchor != null ? rig.centerEyeAnchor : rig.transform.Find("TrackingSpace/CenterEyeAnchor");
            Transform old = eye.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            // ---- canvas
            var root = new GameObject(RootName, typeof(RectTransform), typeof(Canvas));
            Undo.RegisterCreatedObjectUndo(root, "Build Feedback HUD");
            root.transform.SetParent(eye, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eye.GetComponent<Camera>();
            var rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = new Vector2(1000f, 700f);
            rootRect.localPosition = new Vector3(0f, 0f, ViewDistance);
            rootRect.localRotation = Quaternion.identity;
            rootRect.localScale = Vector3.one * 0.001f;

            // ---- instruction strip
            RectTransform strip = NewRect("InstructionStrip", rootRect, StripPos, StripSize);
            TiltToEyes(strip);

            var backing = new GameObject("Backing").transform;
            backing.SetParent(strip, false);
            Vector2 s = StripSize / PanelUnit;
            AddMesh(backing, "Border", "Hud_Strip_Border", Slab(s + Vector2.one * 0.05f, 0.11f, 0.018f, 0.008f), "M_Felt_Brown", 0f);
            AddMesh(backing, "Sheet", "Hud_Strip_Sheet", Slab(s, 0.09f, 0.030f, 0.012f), "M_Felt_Cream", 0f);
            AddMesh(backing, "Stitching", "Hud_Strip_Stitching", Stitches(s - Vector2.one * 0.055f, 0.065f, 0.032f), "M_Felt_Brown", 0f);

            RectTransform textRect = NewRect("InstructionText", strip, Vector2.zero, StripSize - new Vector2(64f, 34f));
            textRect.localPosition = new Vector3(0f, 0f, -0.036f * PanelUnit);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = 25f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 18f;
            text.fontSizeMax = 25f;
            text.color = new Color(0.12f, 0.06f, 0.03f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = string.Empty;
            text.enabled = false;
            backing.gameObject.SetActive(false);

            // ---- end Restart button: a copy of the nav HUD's, so it looks and works the same
            RectTransform end = NewRect("EndRestart", rootRect, Vector2.zero, new Vector2(100f, 66f));
            FeltButton source = null;
            GameObject next = null;
            foreach (var b in nav.GetComponentsInChildren<FeltButton>(true))
            {
                if (b.name == "Btn_Restart") source = b;
                if (b.name == "Btn_Next") next = b.gameObject;
            }
            if (source != null)
            {
                var copy = Object.Instantiate(source.gameObject, end, false);
                copy.name = "Btn_EndRestart";
                float width = source.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = Vector3.one * (EndButtonWidth / width / EndScale);
            }
            else log.AppendLine("  Btn_Restart not found on the NavHUD: the end button is empty.");
            end.gameObject.SetActive(false);

            FeltButton start = StartButton(rootRect, text.font);

            AddLookDown(root, backing.gameObject, end.gameObject);

            // ---- wire it up
            var so = new SerializedObject(feedback);
            so.FindProperty("subtitleText").objectReferenceValue = text;
            so.FindProperty("subtitleBacking").objectReferenceValue = backing.gameObject;
            so.FindProperty("restartButton").objectReferenceValue = end;
            so.FindProperty("endRestartCenteredPos").vector2Value = Vector2.zero;
            so.FindProperty("endRestartScale").floatValue = EndScale;
            so.FindProperty("nextStepButton").objectReferenceValue = next;
            so.FindProperty("navPanel").objectReferenceValue = nav;
            so.FindProperty("showBeat3Subtitle").boolValue = false;
            so.ApplyModifiedProperties();

            var arrival = Object.FindAnyObjectByType<ArrivalSequence>(FindObjectsInactive.Include);
            if (arrival != null)
            {
                var a = new SerializedObject(arrival);
                a.FindProperty("startButton").objectReferenceValue = start;
                a.ApplyModifiedProperties();
            }
            else log.AppendLine("  No ArrivalSequence in the scene: the start button isn't used.");

            EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
            log.AppendLine("Done. Save the scene (Ctrl+S).");
            Debug.Log(log.ToString());
        }

        static void AddLookDown(GameObject root, params GameObject[] whileShowing)
        {
            var so = new SerializedObject(Undo.AddComponent<HudLookDown>(root));
            var list = so.FindProperty("whileShowing");
            list.arraySize = whileShowing.Length;
            for (int i = 0; i < whileShowing.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = whileShowing[i];
            so.ApplyModifiedProperties();
        }

        // ---- UI helpers ------------------------------------------------------

        static RectTransform NewRect(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        /// <summary>The start button: like the Restart button (blue felt, cream on it), with words.</summary>
        static FeltButton StartButton(RectTransform root, TMP_FontAsset font)
        {
            RectTransform holder = NewRect("Start", root, StartPos, StartSize);
            TiltToEyes(holder);
            var button = new GameObject("Btn_LetsHelp").transform;
            button.SetParent(holder, false);
            Vector2 s = StartSize / PanelUnit;
            const float depth = 0.05f;
            AddMesh(button, "Felt", "Hud_Start_Button", Slab(s, 0.12f, depth, 0.016f), "M_Felt_Blue", 0f);
            AddMesh(button, "Stitching", "Hud_Start_Stitching", Stitches(s - Vector2.one * 0.07f, 0.09f, depth + 0.002f), "M_Felt_Cream", 0f);

            RectTransform words = NewRect("Words", (RectTransform)holder, Vector2.zero, StartSize - new Vector2(44f, 36f));
            words.SetParent(button, false);
            words.localPosition = new Vector3(0f, 0f, -(depth + 0.004f) * PanelUnit);
            var text = words.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = StartText;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = 40f;
            text.fontStyle = FontStyles.Bold;
            text.color = new Color(0.98f, 0.94f, 0.84f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            var box = button.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(StartSize.x, StartSize.y, depth * PanelUnit);
            box.center = new Vector3(0f, 0f, -depth * PanelUnit * 0.5f);
            var felt = button.gameObject.AddComponent<FeltButton>();
            var so = new SerializedObject(felt);
            so.FindProperty("pressDepth").floatValue = 7f;     // millimetres here
            so.ApplyModifiedProperties();
            holder.gameObject.SetActive(false);
            return felt;
        }

        /// <summary>Turn a piece that sits off-centre so it faces the eyes.</summary>
        static void TiltToEyes(RectTransform rt)
        {
            Vector3 fromEye = new Vector3(rt.anchoredPosition.x, rt.anchoredPosition.y, ViewDistance * 1000f);
            rt.localRotation = Quaternion.LookRotation(fromEye, Vector3.up);
        }

        static void EnsureArtFolder()
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder("Assets/Manzmaa/Art", "Hud");
        }

        // ---- felt meshes (panel units; the front faces local -Z, like the panel models) ----

        static void AddMesh(Transform parent, string name, string asset, Mesh mesh, string material, float z)
        {
            EnsureArtFolder();
            string path = ArtFolder + "/" + asset + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = asset;
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
            else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); }

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.transform.localScale = Vector3.one * PanelUnit;
            go.GetComponent<MeshFilter>().sharedMesh = saved;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + material + ".mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Points round a rounded rectangle, clockwise seen from the front (-Z).</summary>
        static List<Vector2> Outline(Vector2 size, float radius, int perCorner)
        {
            var pts = new List<Vector2>();
            Vector2 h = size * 0.5f - Vector2.one * radius;
            Vector2[] c = { new Vector2(h.x, h.y), new Vector2(h.x, -h.y), new Vector2(-h.x, -h.y), new Vector2(-h.x, h.y) };
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= perCorner; i++)
                {
                    float a = (90f - 90f * k - 90f * i / perCorner) * Mathf.Deg2Rad;
                    pts.Add(c[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            return pts;
        }

        /// <summary>A rounded slab with a soft, rounded-over front edge.</summary>
        static Mesh Slab(Vector2 size, float radius, float depth, float bevel)
        {
            const int perCorner = 8, bevelSteps = 4;
            var v = new List<Vector3>();
            var t = new List<int>();
            int n = 0, rings = 0;

            void Ring(float inset, float z)
            {
                var o = Outline(size - Vector2.one * (2f * inset), Mathf.Max(0.001f, radius - inset), perCorner);
                n = o.Count;
                foreach (var p in o) v.Add(new Vector3(p.x, p.y, z));
                rings++;
            }

            Ring(0f, 0f);
            for (int i = 0; i <= bevelSteps; i++)
            {
                float a = 90f * i / bevelSteps * Mathf.Deg2Rad;
                Ring(bevel * (1f - Mathf.Cos(a)), -(depth - bevel) - bevel * Mathf.Sin(a));
            }
            for (int r = 0; r < rings - 1; r++)
                for (int i = 0; i < n; i++)
                {
                    int a = r * n + i, b = r * n + (i + 1) % n, c = a + n, d = b + n;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(b); t.Add(d); t.Add(c);
                }
            int centre = v.Count;
            v.Add(new Vector3(0f, 0f, -depth));
            int last = (rings - 1) * n;
            for (int i = 0; i < n; i++) { t.Add(centre); t.Add(last + i); t.Add(last + (i + 1) % n); }

            return Finish(v, t);
        }

        /// <summary>A line of hand-sewn dashes round a rounded rectangle, lying at depth z.</summary>
        static Mesh Stitches(Vector2 size, float radius, float z)
        {
            const float dash = 0.028f, gap = 0.020f, width = 0.006f;
            var o = Outline(size, radius, 10);
            o.Add(o[0]);
            float total = 0f;
            for (int i = 1; i < o.Count; i++) total += Vector2.Distance(o[i - 1], o[i]);
            int count = Mathf.Max(1, Mathf.RoundToInt(total / (dash + gap)));
            float step = total / count;

            Vector2 At(float d)
            {
                for (int i = 1; i < o.Count; i++)
                {
                    float len = Vector2.Distance(o[i - 1], o[i]);
                    if (d <= len) return Vector2.Lerp(o[i - 1], o[i], len > 0f ? d / len : 0f);
                    d -= len;
                }
                return o[o.Count - 1];
            }

            var v = new List<Vector3>();
            var t = new List<int>();
            for (int k = 0; k < count; k++)
            {
                Vector2 a = At(k * step), b = At(k * step + dash);
                Vector2 side = new Vector2(-(b - a).y, (b - a).x).normalized * (width * 0.5f);
                int i = v.Count;
                v.Add(new Vector3(a.x + side.x, a.y + side.y, -z));
                v.Add(new Vector3(b.x + side.x, b.y + side.y, -z));
                v.Add(new Vector3(b.x - side.x, b.y - side.y, -z));
                v.Add(new Vector3(a.x - side.x, a.y - side.y, -z));
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            return Finish(v, t);
        }

        static Mesh Finish(List<Vector3> v, List<int> t)
        {
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            var uv = new List<Vector2>();
            foreach (var p in v) uv.Add(new Vector2(p.x, p.y));
            m.SetUVs(0, uv);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
