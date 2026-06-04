using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Editor helper that assigns the felt materials to scene objects by tag or name keyword.
    /// Run via the menu: Manzmaa > Apply Felt Materials. Fully undoable (Edit > Undo).
    /// </summary>
    public static class FeltMaterialApplier
    {
        private const string MaterialFolder = "Assets/Manzmaa/Materials/";

        // Keyword (also matched against the GameObject tag, case-insensitive) -> material name.
        // Order matters: the first matching rule wins for a given object.
        private static readonly (string key, string material)[] Rules =
        {
            ("manzmaa", "FeltMaterial_Manzmaa"),
            ("ger",     "FeltMaterial_Ger"),
            ("sheep",   "FeltMaterial_Sheep"),
            ("wool",    "FeltMaterial_Wool"),
            ("grass",   "FeltMaterial_Grass"),
        };

        [MenuItem("Manzmaa/Apply Felt Materials")]
        public static void ApplyFeltMaterials()
        {
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply Felt Materials");

            var cache = new Dictionary<string, Material>();
            int applied = 0;

            foreach (var r in renderers)
            {
                string lowerName = r.gameObject.name.ToLowerInvariant();
                string tag = r.gameObject.tag;

                foreach (var rule in Rules)
                {
                    bool tagMatch = string.Equals(tag, rule.key, StringComparison.OrdinalIgnoreCase);
                    bool nameMatch = lowerName.Contains(rule.key);
                    if (!tagMatch && !nameMatch)
                        continue;

                    Material mat = LoadMaterial(cache, rule.material);
                    if (mat == null)
                    {
                        Debug.LogWarning($"[FeltMaterialApplier] Material '{rule.material}' not found at {MaterialFolder} " +
                                         $"(needed for '{r.gameObject.name}').");
                        break;
                    }

                    Undo.RecordObject(r, "Apply Felt Material");
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = mat;
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);

                    Debug.Log($"[FeltMaterialApplier] {rule.material}  ->  '{GetHierarchyPath(r.transform)}' " +
                              $"(matched by {(tagMatch ? "tag" : "name")} '{rule.key}').");
                    applied++;
                    break; // first matching rule only
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log($"[FeltMaterialApplier] Done - applied felt materials to {applied} renderer(s). " +
                      $"Press Ctrl+Z (Edit > Undo) to revert.");
        }

        private static Material LoadMaterial(Dictionary<string, Material> cache, string name)
        {
            if (cache.TryGetValue(name, out var cached))
                return cached;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + name + ".mat");
            cache[name] = mat;
            return mat;
        }

        private static string GetHierarchyPath(Transform t)
        {
            var path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
