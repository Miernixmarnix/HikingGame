using System;
using UnityEngine;

// The shapes insects can walk on: the paths, rocks, logs, stumps and the lower part of tree trunks.
// Written by Trailhead > Setup Insects. The real colliders are no use for this, because they are
// rounder than what you see, so an ant would float next to the bark.
[PreferBinarySerialization]
public class InsectSpots : ScriptableObject
{
    public enum Kind { Path, Rock, Log, Trunk, Other }

    [Serializable]
    public struct Shape
    {
        public Vector3[] corners;   // three per triangle
    }

    [Serializable]
    public struct Prop
    {
        public Kind kind;
        public int shape;
        public Matrix4x4 place;
        public Bounds bounds;
        public float top;           // trunks only: height in the world where the bare part ends
    }

    public Shape[] shapes = new Shape[0];
    public Prop[] props = new Prop[0];

    // Finds the front of the first triangle on the line from 'origin' to 'origin + way'.
    public bool Cast(int prop, Vector3 origin, Vector3 way, ref float nearest, ref Vector3 normal)
    {
        Matrix4x4 toLocal = props[prop].place.inverse;
        Vector3 o = toLocal.MultiplyPoint3x4(origin), d = toLocal.MultiplyVector(way);
        Vector3[] corners = shapes[props[prop].shape].corners;
        bool found = false;
        Vector3 facing = default;
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = corners[i], ab = corners[i + 1] - a, ac = corners[i + 2] - a, n = Vector3.Cross(ab, ac);
            float into = -Vector3.Dot(n, d);
            if (into < 1e-9f) continue;
            Vector3 ao = o - a;
            float t = Vector3.Dot(ao, n) / into;
            if (t < 0f || t > nearest) continue;
            Vector3 e = Vector3.Cross(ao, d);
            float u = Vector3.Dot(ac, e) / into, v = -Vector3.Dot(ab, e) / into;
            if (u < 0f || v < 0f || u + v > 1f) continue;
            nearest = t;
            facing = n;
            found = true;
        }
        if (found) normal = toLocal.transpose.MultiplyVector(facing).normalized;
        return found;
    }

    public void RandomPoint(int prop, out Vector3 point, out Vector3 normal)
    {
        Vector3[] corners = shapes[props[prop].shape].corners;
        int i = UnityEngine.Random.Range(0, corners.Length / 3) * 3;
        float u = UnityEngine.Random.value, v = UnityEngine.Random.value;
        if (u + v > 1f) { u = 1f - u; v = 1f - v; }
        Vector3 ab = corners[i + 1] - corners[i], ac = corners[i + 2] - corners[i];
        Matrix4x4 place = props[prop].place;
        point = place.MultiplyPoint3x4(corners[i] + ab * u + ac * v);
        normal = place.inverse.transpose.MultiplyVector(Vector3.Cross(ab, ac)).normalized;
    }
}
