using UnityEngine;

// The eyebrows are a separate mesh. This copies the body's brow shapes to them,
// so you only need to animate browSad and browUp on Manzmaa_Body.
[ExecuteAlways]
public class ManzmaaBrows : MonoBehaviour
{
    public SkinnedMeshRenderer body;
    public SkinnedMeshRenderer brows;

    static readonly string[] Shapes = { "browSad", "browUp" };

    void LateUpdate()
    {
        if (body == null || brows == null || body.sharedMesh == null || brows.sharedMesh == null) return;

        foreach (string shape in Shapes)
        {
            int from = FindShape(body.sharedMesh, shape);
            int to = FindShape(brows.sharedMesh, shape);
            if (from < 0 || to < 0) continue;

            float weight = body.GetBlendShapeWeight(from);
            if (!Mathf.Approximately(brows.GetBlendShapeWeight(to), weight))
                brows.SetBlendShapeWeight(to, weight);
        }
    }

    // Unity can add a prefix to blend shape names, so compare only the end.
    public static int FindShape(Mesh mesh, string shape)
    {
        for (int i = 0; i < mesh.blendShapeCount; i++)
            if (mesh.GetBlendShapeName(i).EndsWith(shape, System.StringComparison.Ordinal)) return i;
        return -1;
    }
}
