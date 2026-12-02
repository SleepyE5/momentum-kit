using System.Collections.Generic;
using UnityEngine;

/// <summary>Coloured boxes and materials for the sample scenes. Delete it once you have real art.</summary>
public static class BareLevel
{
    public enum ColliderKind
    {
        None,

        Box2D,

        Box3D
    }

    static readonly Dictionary<int, Material> Materials = new Dictionary<int, Material>(8);
    static Shader flatShader;

    /// <summary>
    /// A box placed by its centre and world size. CreatePrimitive would add a 3D collider, which 2D
    /// builds strip.
    /// </summary>
    public static GameObject Box(string name, Vector3 centre, Vector3 size, Color colour, ColliderKind kind)
    {
        GameObject go = new GameObject(name);
        MeshFilter filter = go.AddComponent<MeshFilter>();
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        go.transform.position = centre;
        go.transform.localScale = size;
        renderer.sharedMaterial = Flat(colour);

        switch (kind)
        {
            case ColliderKind.Box2D:
                go.AddComponent<BoxCollider2D>().size = Vector2.one;
                break;

            case ColliderKind.Box3D:
                go.AddComponent<BoxCollider>().size = Vector3.one;
                break;
        }

        return go;
    }

    /// <summary>
    /// One unlit material per colour. Shader names differ between render pipelines, so try a
    /// few.
    /// </summary>
    public static Material Flat(Color colour)
    {
        if (flatShader == null)
        {
            string[] candidates =
            {
                "Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default", "Standard"
            };

            for (int i = 0; i < candidates.Length && flatShader == null; i++)
            {
                flatShader = Shader.Find(candidates[i]);
            }
        }

        int key = (Mathf.RoundToInt(colour.r * 255f) * 397 + Mathf.RoundToInt(colour.g * 255f)) * 397
                  + Mathf.RoundToInt(colour.b * 255f);

        if (Materials.TryGetValue(key, out Material cached) && cached != null)
        {
            return cached;
        }

        Material material = flatShader != null
            ? new Material(flatShader)
            : new Material(Shader.Find("Standard"));

        material.hideFlags = HideFlags.DontSave;

        if (material.HasProperty("_Color"))
        {
            material.color = colour;
        }

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", colour);
        }

        Materials[key] = material;
        return material;
    }
}
