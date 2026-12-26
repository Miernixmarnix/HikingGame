using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Draws hundreds of still plants as a few big models, which is much faster than one by one. The big models are
// made when the scene opens, from the small list in the field, so they are never saved.
[ExecuteAlways]
public class ScatteredPlants : MonoBehaviour
{
    public PlantField field;
    public Material material;

    private readonly List<Object> made = new List<Object>();

    private void OnEnable() => Build();
    private void OnDisable() => Clear();

    public void Build()
    {
        Clear();
        if (field == null || field.pieces == null) return;

        foreach (PlantField.Piece piece in field.pieces)
        {
            CombineInstance[] parts = new CombineInstance[piece.plants.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                PlantField.Plant plant = piece.plants[i];
                parts[i] = new CombineInstance { mesh = field.meshes[plant.mesh], transform = Matrix4x4.TRS(plant.position, plant.rotation, Vector3.one * plant.size) };
            }
            Mesh mesh = new Mesh { name = "Plants (generated)", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, true, true, false);
            mesh.UploadMeshData(true);

            GameObject shown = new GameObject("Plants (generated)") { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            shown.transform.SetParent(transform, false);
            shown.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = shown.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            made.Add(shown);
            made.Add(mesh);
        }
    }

    private void Clear()
    {
        foreach (Object one in made)
        {
            if (Application.isPlaying) Destroy(one);
            else DestroyImmediate(one);
        }
        made.Clear();
    }
}
