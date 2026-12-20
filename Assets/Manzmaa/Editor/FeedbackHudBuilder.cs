using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Feedback HUD (safe to re-run; it replaces its own FeedbackHUD object):
    /// the head-locked parts ManzmaaFeedback shows, in the same felt look as the nav HUD panel.
    ///   - InstructionStrip: a cream felt strip low in the view with the instruction text on it
    ///   - Sticker_Persistent: the small "fighting" sticker, bottom left
    ///   - Sticker_Transient: the big "good" sticker that pops up left of centre
    ///   - EndRestart: a large copy of the nav HUD's Restart button, shown once everything is done
    ///   - HudLookDown on the root: keeps the strip and the button above the felting table when looking down
    /// It then fills in ManzmaaFeedback's references. Move or resize the objects afterwards as you like;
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
        static readonly Vector2 PersistentSize = new Vector2(120f, 130f);
        static readonly Vector2 PersistentPos = new Vector2(-405f, -255f);
        static readonly Vector2 TransientSize = new Vector2(250f, 300f);
        static readonly Vector2 TransientPos = new Vector2(-235f, 40f);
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

            // ---- stickers
            var fighting = StickerSprite("Assets/Manzmaa/Fighting.png", log);
            var good = StickerSprite("Assets/Manzmaa/Good.png", log);
            Image persistent = NewSticker("Sticker_Persistent", rootRect, PersistentPos, PersistentSize);
            Image transient = NewSticker("Sticker_Transient", rootRect, TransientPos, TransientSize);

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

            AddLookDown(root, backing.gameObject, end.gameObject);

            // ---- wire it up
            var so = new SerializedObject(feedback);
            so.FindProperty("subtitleText").objectReferenceValue = text;
            so.FindProperty("subtitleBacking").objectReferenceValue = backing.gameObject;
            so.FindProperty("persistentStickerImage").objectReferenceValue = persistent;
            so.FindProperty("transientStickerImage").objectReferenceValue = transient;
            if (fighting != null) so.FindProperty("fightingSticker").objectReferenceValue = fighting;
            if (good != null) so.FindProperty("goodSticker").objectReferenceValue = good;
            so.FindProperty("restartButton").objectReferenceValue = end;
            so.FindProperty("endRestartCenteredPos").vector2Value = Vector2.zero;
            so.FindProperty("endRestartScale").floatValue = EndScale;
            so.FindProperty("nextStepButton").objectReferenceValue = next;
            so.FindProperty("navPanel").objectReferenceValue = nav;
            so.FindProperty("showBeat3Subtitle").boolValue = false;
            so.ApplyModifiedProperties();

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

        static Image NewSticker(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            RectTransform rt = NewRect(name, parent, pos, size);
            TiltToEyes(rt);
            var img = rt.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        /// <summary>Turn a piece that sits off-centre so it faces the eyes.</summary>
        static void TiltToEyes(RectTransform rt)
        {
            Vector3 fromEye = new Vector3(rt.anchoredPosition.x, rt.anchoredPosition.y, ViewDistance * 1000f);
            rt.localRotation = Quaternion.LookRotation(fromEye, Vector3.up);
        }

        /// <summary>The cut-out copy of a sticker (made here if it's missing). The original pictures have a
        /// solid white background, which would show as a white box in the headset; they're left untouched.
        /// Mipmaps on and 1024 px at most, because it's shown small and would shimmer otherwise.</summary>
        static Sprite StickerSprite(string sourcePath, StringBuilder log)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(sourcePath);
            EnsureArtFolder();
            string path = ArtFolder + "/" + name + "_Cutout.png";
            if (!System.IO.File.Exists(path))
            {
                if (!System.IO.File.Exists(sourcePath)) { log.AppendLine("  Missing sticker " + sourcePath); return null; }
                System.IO.File.WriteAllBytes(path, CutOut(System.IO.File.ReadAllBytes(sourcePath)));
                AssetDatabase.ImportAsset(path);
                log.AppendLine("  Made " + path);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled || importer.maxTextureSize != 1024)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Make the white background that touches the picture's border transparent (whites inside
        /// the figure, like the eyes, stay), then pull the edge in a little and soften it.</summary>
        static byte[] CutOut(byte[] png)
        {
            const int pullIn = 3, soften = 2;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(png);
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            var background = new bool[px.Length];
            var queue = new Queue<int>();

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int i = y * w + x;
                if (background[i] || Mathf.Min(px[i].r, Mathf.Min(px[i].g, px[i].b)) < 238) return;
                background[i] = true;
                queue.Enqueue(i);
            }

            for (int x = 0; x < w; x++) { Visit(x, 0); Visit(x, h - 1); }
            for (int y = 0; y < h; y++) { Visit(0, y); Visit(w - 1, y); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % w, y = i / w;
                Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
            }

            for (int step = 0; step < pullIn; step++)
            {
                var grown = (bool[])background.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (!background[y * w + x]) continue;
                        if (x > 0) grown[y * w + x - 1] = true;
                        if (x < w - 1) grown[y * w + x + 1] = true;
                        if (y > 0) grown[(y - 1) * w + x] = true;
                        if (y < h - 1) grown[(y + 1) * w + x] = true;
                    }
                background = grown;
            }

            var result = new Color32[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int solid = 0, total = 0;
                    for (int dy = -soften; dy <= soften; dy++)
                        for (int dx = -soften; dx <= soften; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            total++;
                            if (nx >= 0 && ny >= 0 && nx < w && ny < h && !background[ny * w + nx]) solid++;
                        }
                    Color32 c = px[y * w + x];
                    c.a = (byte)(255 * solid / total);
                    result[y * w + x] = c;
                }
            tex.SetPixels32(result);
            tex.Apply();
            byte[] output = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return output;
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
