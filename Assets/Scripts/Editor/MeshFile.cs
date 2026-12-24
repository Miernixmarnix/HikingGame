using UnityEngine;

// Holds a big generated mesh. Unity writes a mesh by itself as text, which is five times as large;
// together with this object the file is binary.
[PreferBinarySerialization]
public class MeshFile : ScriptableObject
{
    public Mesh mesh;
}
