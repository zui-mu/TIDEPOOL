using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

internal static class SpiralBathhouseGeometry
{
    internal const float Radius = 7.2f;
    internal const float WallThickness = .28f;
    internal const float InnerStairRadius = 5.1f;
    internal const float OuterStairRadius = 7.24f;
    internal const int StepsPerTurn = 40;
    internal const int StepCount = 140;
    internal const float Rise = .16f;
    internal const float TopY = StepCount * Rise;
    internal const float FinaleInnerRadius = 1.85f;
    internal const float LandingAngleWidth = .52f;
    internal const float CeilingY = TopY + 2.72f;
    internal const float EntryAngle = 0f;
    internal const float StartAngle = .43f;

    private const float Turn = 2f * Mathf.PI;
    private const float EntryHalfAngle = .182f;
    private const float EntryHeight = 3.2f;
    private const float LandingDepth = .085f;
    private const float TreadSeam = .005f;
    private const float TreadDepth = .085f;
    private const int WallSegments = 160;

    internal static Vector3 Polar(float radius, float angle, float y)
    {
        return new Vector3(radius * Mathf.Sin(angle), y, -radius * Mathf.Cos(angle));
    }

    internal static float StepAngle(int step)
    {
        return StartAngle + step * Turn / StepsPerTurn;
    }

    internal static void Build(Transform parent, Material wall, Material floor, Material step, string meshAssetFolder)
    {
        var shaft = new Surface();
        ShaftArc(shaft, EntryHalfAngle, Turn - EntryHalfAngle, 0f, TopY, WallSegments);
        ShaftArc(shaft, -EntryHalfAngle, EntryHalfAngle, EntryHeight, TopY, 10);
        shaft.RadialFace(Radius, Radius + WallThickness, -EntryHalfAngle, 0f, EntryHeight, false);
        shaft.RadialFace(Radius, Radius + WallThickness, EntryHalfAngle, 0f, EntryHeight, true);
        for (int segment = 0; segment < 10; segment++)
        {
            float a = Mathf.Lerp(-EntryHalfAngle, EntryHalfAngle, segment / 10f);
            float b = Mathf.Lerp(-EntryHalfAngle, EntryHalfAngle, (segment + 1) / 10f);
            shaft.TopSector(Radius, Radius + WallThickness, a, b, EntryHeight, EntryHeight, true);
        }

        Save(parent, meshAssetFolder, "Shaft Wall", shaft, wall, true);

        var baseSlab = new Surface();
        float floorRadius = Radius + WallThickness;
        for (int segment = 0; segment < WallSegments; segment++)
        {
            float a = segment * Turn / WallSegments;
            float b = (segment + 1) * Turn / WallSegments;
            baseSlab.FlatTriangle(Vector3.zero, Polar(floorRadius, b, 0f), Polar(floorRadius, a, 0f));
            baseSlab.CurveFace(floorRadius, a, b, -.24f, 0f, -.24f, 0f, true);
        }
        Save(parent, meshAssetFolder, "Shaft Floor", baseSlab, floor, true);

        var staircase = new Surface();
        var collisionRamp = new Surface();
        float innerAtStart = InnerStairRadius;
        for (int rise = 0; rise < StepCount; rise++)
        {
            float a = StepAngle(rise);
            float b = StepAngle(rise + 1);
            float bottom = rise * Rise;
            float next = bottom + Rise;
            float tread = bottom + Rise * .5f;
            float innerAtEnd = TreadInnerRadius(rise + 1);
            float seam = TreadSeam / (b - a);
            float innerA = Mathf.Lerp(innerAtStart, innerAtEnd, seam);
            float innerB = Mathf.Lerp(innerAtStart, innerAtEnd, 1f - seam);
            float start = rise == 0 ? a : a + TreadSeam;
            float end = rise == StepCount - 1 ? b : b - TreadSeam;
            staircase.Slab(rise == 0 ? innerAtStart : innerA, rise == StepCount - 1 ? innerAtEnd : innerB,
                OuterStairRadius, start, end, tread, tread, TreadDepth);
            collisionRamp.TopSector(innerAtStart, innerAtEnd, OuterStairRadius, a, b, bottom, next);
            innerAtStart = innerAtEnd;
        }
        // Match the last tread to the exposed slab edge, which begins exactly at StepAngle(StepCount).
        staircase.RadialFace(InnerStairRadius, OuterStairRadius, StepAngle(StepCount),
            TopY - Rise * .5f, TopY, true);
        Save(parent, meshAssetFolder, "Spiral Stair Treads", staircase, step, false);
        Save(parent, meshAssetFolder, "Spiral Stair Walk Surface", collisionRamp, null, true);
    }

    internal static void CloseTop(Transform parent, Material wall, Material stair, Material ceilingFinish, string folder)
    {
        var upperWall = new Surface();
        ShaftArc(upperWall, 0f, Turn, TopY, CeilingY, WallSegments);
        Save(parent, folder, "Ceiling wall collar", upperWall, wall, true);

        var ceiling = new Surface();
        for (int segment = 0; segment < WallSegments; segment++)
        {
            float a = segment * Turn / WallSegments;
            float b = (segment + 1) * Turn / WallSegments;
            ceiling.FlatTriangle(Vector3.up * CeilingY, Polar(Radius, a, CeilingY), Polar(Radius, b, CeilingY));
        }
        Save(parent, folder, "Closed tiled ceiling", ceiling, ceilingFinish, true);

        ExtendLanding(parent, stair, folder);
    }

    internal static void ExtendLanding(Transform parent, Material stair, string folder)
    {
        // Keep the original join and extend the tiled slab radially toward the shaft.
        var landing = new Surface();
        int last = StepCount;
        float section = LandingAngleWidth / 4f;
        for (int part = 0; part < 4; part++)
        {
            float a = StepAngle(last) + part * section;
            landing.Slab(FinaleInnerRadius, OuterStairRadius, a, a + section, TopY, TopY, LandingDepth);
        }
        Save(parent, folder, "Indoor stair landing", landing, stair, true, parent.Find("Indoor stair landing"));
    }

    private static void ShaftArc(Surface mesh, float from, float to, float bottom, float top, int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)segments);
            float b = Mathf.Lerp(from, to, (i + 1) / (float)segments);
            mesh.CurveFace(Radius, a, b, bottom, top, bottom, top);
            mesh.CurveFace(Radius + WallThickness, a, b, bottom, top, bottom, top, true);
        }
    }

    private static float TreadInnerRadius(int step)
    {
        // Taper into the regular landing edges at both ends of the ascent.
        float taper = Mathf.Clamp01(Mathf.Min(step, StepCount - step) / 8f);
        float reach = .36f + .28f * Mathf.Sin(StepAngle(step) * 1.42f);
        return InnerStairRadius - taper * reach;
    }

    private static void Save(Transform parent, string folder, string name, Surface surface, Material material,
        bool collide, Transform existing = null)
    {
        string path = $"{folder}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = !mesh;
        if (create)
            mesh = new Mesh { name = name };
        else
            mesh.Clear();
        mesh.SetVertices(surface.Vertices);
        mesh.SetUVs(0, surface.Uv);
        mesh.SetTriangles(surface.Indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (create)
            AssetDatabase.CreateAsset(mesh, path);
        else
            EditorUtility.SetDirty(mesh);

        var obj = existing ? existing.gameObject : new GameObject(name);
        if (!existing) obj.transform.SetParent(parent, false);
        if (material)
        {
            var filter = existing ? obj.GetComponent<MeshFilter>() : obj.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = existing ? obj.GetComponent<MeshRenderer>() : obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }
        if (collide)
        {
            var collider = existing ? obj.GetComponent<MeshCollider>() : obj.AddComponent<MeshCollider>();
            collider.sharedMesh = null;
            collider.sharedMesh = mesh;
        }
    }

    private sealed class Surface
    {
        internal readonly List<Vector3> Vertices = new List<Vector3>();
        internal readonly List<Vector2> Uv = new List<Vector2>();
        internal readonly List<int> Indices = new List<int>();

        internal void FlatTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int index = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Uv.Add(Planar(a));
            Uv.Add(Planar(b));
            Uv.Add(Planar(c));
            Indices.Add(index);
            Indices.Add(index + 1);
            Indices.Add(index + 2);
        }

        internal void TopSector(float inner, float outer, float a, float b, float yA, float yB, bool reverse = false)
        {
            TopSector(inner, inner, outer, a, b, yA, yB, reverse);
        }

        internal void TopSector(float innerA, float innerB, float outer, float a, float b,
            float yA, float yB, bool reverse = false)
        {
            Vector3 iA = Polar(innerA, a, yA);
            Vector3 iB = Polar(innerB, b, yB);
            Vector3 oB = Polar(outer, b, yB);
            Vector3 oA = Polar(outer, a, yA);
            Quad(iA, iB, oB, oA, Planar(iA), Planar(iB), Planar(oB), Planar(oA), reverse);
        }

        internal void CurveFace(float radius, float a, float b, float lowA, float highA, float lowB, float highB,
            bool reverse = false)
        {
            Quad(Polar(radius, a, lowA), Polar(radius, b, lowB), Polar(radius, b, highB), Polar(radius, a, highA),
                new Vector2(a * radius, lowA), new Vector2(b * radius, lowB),
                new Vector2(b * radius, highB), new Vector2(a * radius, highA), reverse);
        }

        internal void RadialFace(float inner, float outer, float angle, float bottom, float top, bool reverse)
        {
            Quad(Polar(inner, angle, bottom), Polar(outer, angle, bottom), Polar(outer, angle, top),
                Polar(inner, angle, top), new Vector2(inner, bottom), new Vector2(outer, bottom),
                new Vector2(outer, top), new Vector2(inner, top), reverse);
        }

        internal void Slab(float inner, float outer, float a, float b, float yA, float yB, float depth)
        {
            Slab(inner, inner, outer, a, b, yA, yB, depth);
        }

        internal void Slab(float innerA, float innerB, float outer, float a, float b,
            float yA, float yB, float depth)
        {
            TopSector(innerA, innerB, outer, a, b, yA, yB);
            TopSector(innerA, innerB, outer, a, b, yA - depth, yB - depth, true);
            Quad(Polar(innerA, a, yA - depth), Polar(innerB, b, yB - depth),
                Polar(innerB, b, yB), Polar(innerA, a, yA), new Vector2(a * innerA, yA - depth),
                new Vector2(b * innerB, yB - depth), new Vector2(b * innerB, yB), new Vector2(a * innerA, yA), false);
            CurveFace(outer, a, b, yA - depth, yA, yB - depth, yB, true);
            RadialFace(innerA, outer, a, yA - depth, yA, true);
            RadialFace(innerB, outer, b, yB - depth, yB, false);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvB,
            Vector2 uvC, Vector2 uvD, bool reverse)
        {
            int index = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(d);
            Uv.Add(uvA);
            Uv.Add(uvB);
            Uv.Add(uvC);
            Uv.Add(uvD);
            Indices.Add(index);
            Indices.Add(index + (reverse ? 2 : 1));
            Indices.Add(index + (reverse ? 1 : 2));
            Indices.Add(index);
            Indices.Add(index + (reverse ? 3 : 2));
            Indices.Add(index + (reverse ? 2 : 3));
        }

        private static Vector2 Planar(Vector3 point)
        {
            return new Vector2(point.x, point.z);
        }
    }
}
