using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Draws hundreds of plants as a few big models, which is much faster than one by one. The big models are
// made when the scene opens, from the small list in the field, so they are never saved.
[ExecuteAlways]
public class ScatteredPlants : MonoBehaviour
{
    public PlantField field;
    [Tooltip("For what stands still, for trees and shrubs in the wind, and for a cactus, which only shakes when it is hit.")]
    public Material material, trees, shrubs, stiff;
    [Tooltip("Draws one square of the field. Below 0 = all of them.")]
    public int only = -1;

    private readonly List<Object> made = new List<Object>();

    private void OnEnable() => Build();
    private void OnDisable() => Clear();

    public void Build()
    {
        Clear();
        if (field == null || field.pieces == null) return;

        for (int index = 0; index < field.pieces.Length; index++)
        {
            if (only >= 0 && index != only) continue;
            PlantField.Piece piece = field.pieces[index];
            CombineInstance[] parts = new CombineInstance[piece.plants.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                PlantField.Plant plant = piece.plants[i];
                parts[i] = new CombineInstance { mesh = field.meshes[plant.mesh], transform = Matrix4x4.TRS(plant.position, plant.rotation, Vector3.one * plant.size) };
            }
            Mesh mesh = new Mesh { name = "Plants (generated)", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, true, true, false);
            if (piece.look != PlantField.Look.Still)
            {
                // Every corner knows where its own plant stands, so each still sways by itself.
                List<Vector3> feet = new List<Vector3>(mesh.vertexCount);
                foreach (PlantField.Plant plant in piece.plants)
                {
                    for (int i = field.meshes[plant.mesh].vertexCount; i > 0; i--) feet.Add(plant.position);
                }
                mesh.SetUVs(3, feet);
                Bounds bounds = mesh.bounds;
                bounds.Expand(1f);
                mesh.bounds = bounds;
            }
            mesh.UploadMeshData(true);

            GameObject shown = new GameObject("Plants (generated)") { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            shown.transform.SetParent(transform, false);
            shown.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = shown.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = piece.look == PlantField.Look.Tree ? trees : piece.look == PlantField.Look.Shrub ? shrubs : piece.look == PlantField.Look.Stiff ? stiff : material;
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
