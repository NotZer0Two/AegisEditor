using System;
using System.Collections.Generic;
using System.Linq;
using AegisEditor.API.Enum;
using AegisEditor.API.Features;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

internal struct GlbShape
{
    public SpawnablePrimitive Type;
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;
    public Color32 Color;
}

/// <summary>
/// Covers faces with quads and triangle primitives, reading their geometry from the real meshes.
/// </summary>
internal sealed class GlbFitter
{
    private const float RightTolerance = 0.01f;

    private sealed class Template
    {
        public SpawnablePrimitive Type;
        public Vector3 Origin, U, V, Front;
    }

    private sealed class Quad
    {
        public Vector3[] Corners;
        public Color32 Color;
        public bool Removed;

        public Vector3 Normal => GlbReducer.Unit(Vector3.Cross(Corners[1] - Corners[0], Corners[3] - Corners[0]));
    }

    private readonly Template _right;
    private readonly Template _isosceles;
    private readonly Template _quad;

    public GlbFitter()
    {
        _right = Right() ?? throw new InvalidOperationException("The Triangle90 mesh needs its legs aligned with two mesh axes.");
        _isosceles = Isosceles();

        Mesh quad = MaterialCache.GetMeshFromCache(SpawnablePrimitive.Quad);
        _quad = Create(SpawnablePrimitive.Quad, quad, Vector3.zero, Vector3.right * 0.5f, Vector3.up * 0.5f);
    }

    public List<GlbShape> Fit(List<GlbFace> faces, bool doubleSided)
    {
        List<GlbShape> shapes = new();
        List<Quad> quads = new();
        bool[] used = new bool[faces.Count];

        FindQuads(faces, used, quads);
        MergeQuads(quads);

        if (!doubleSided)
            FindBoxes(quads, shapes);

        foreach (Quad quad in quads)
        {
            Vector3[] c = quad.Corners;
            Add(shapes, _quad, (c[0] + c[2]) * 0.5f, (c[1] - c[0]) * 0.5f, (c[3] - c[0]) * 0.5f,
                new GlbFace { A = c[0], B = c[1], C = c[3], Color = quad.Color }, doubleSided);
        }

        if (_isosceles != null)
            FindIsosceles(faces, used, shapes, doubleSided);

        for (int i = 0; i < faces.Count; i++)
        {
            if (!used[i])
                Fit(shapes, faces[i], doubleSided);
        }

        return shapes;
    }

    private static void FindQuads(List<GlbFace> faces, bool[] used, List<Quad> quads)
    {
        Dictionary<(Vector3, Vector3), (int Face, Vector3 Corner)> diagonals = new();

        for (int i = 0; i < faces.Count; i++)
        {
            if (!TryRight(faces[i], out Vector3 p, out Vector3 a, out Vector3 b))
                continue;

            if (diagonals.TryGetValue((b, a), out var other) && !used[other.Face] && Matches(faces[i], faces[other.Face])
                && (p + other.Corner - a - b).sqrMagnitude < (a - b).sqrMagnitude * 0.0001f)
            {
                used[i] = used[other.Face] = true;
                quads.Add(new Quad { Corners = new[] { p, a, other.Corner, b }, Color = faces[i].Color });
                diagonals.Remove((b, a));
                continue;
            }

            diagonals[(a, b)] = (i, p);
        }
    }

    private static void MergeQuads(List<Quad> quads)
    {
        bool merged = true;

        while (merged)
        {
            merged = false;
            Dictionary<(Vector3, Vector3), (Quad Quad, int Edge)> edges = new();

            foreach (Quad quad in quads)
            {
                for (int i = 0; i < 4 && !quad.Removed; i++)
                {
                    Vector3 x = quad.Corners[i], y = quad.Corners[(i + 1) % 4];

                    if (edges.TryGetValue((y, x), out var other) && !other.Quad.Removed && other.Quad != quad
                        && other.Quad.Color.Equals(quad.Color) && Vector3.Dot(other.Quad.Normal, quad.Normal) > 0.999f)
                    {
                        Quad b = other.Quad;
                        int j = other.Edge;
                        b.Corners = new[]
                        {
                            quad.Corners[(i + 2) % 4], quad.Corners[(i + 3) % 4],
                            b.Corners[(j + 2) % 4], b.Corners[(j + 3) % 4],
                        };
                        quad.Removed = true;
                        merged = true;

                        foreach ((Vector3, Vector3) key in edges.Where(e => e.Value.Quad == b).Select(e => e.Key).ToArray())
                            edges.Remove(key);
                    }
                    else
                    {
                        edges[(x, y)] = (quad, i);
                    }
                }
            }

            quads.RemoveAll(q => q.Removed);
        }
    }

    private static void FindBoxes(List<Quad> quads, List<GlbShape> shapes)
    {
        Dictionary<(Vector3, Vector3), List<Quad>> edges = new();

        foreach (Quad quad in quads)
        {
            foreach ((Vector3, Vector3) key in Edges(quad))
            {
                if (!edges.TryGetValue(key, out List<Quad> list))
                    edges[key] = list = new List<Quad>();

                list.Add(quad);
            }
        }

        HashSet<Quad> visited = new();

        foreach (Quad start in quads)
        {
            if (!visited.Add(start))
                continue;

            List<Quad> group = new() { start };

            for (int i = 0; i < group.Count; i++)
            {
                foreach ((Vector3, Vector3) key in Edges(group[i]))
                {
                    foreach (Quad next in edges[key])
                    {
                        if (next.Color.Equals(start.Color) && visited.Add(next))
                            group.Add(next);
                    }
                }
            }

            if (group.Count != 6 || !TryBox(group, out GlbShape box))
                continue;

            shapes.Add(box);
            group.ForEach(q => q.Removed = true);
        }

        quads.RemoveAll(q => q.Removed);
    }

    private static IEnumerable<(Vector3, Vector3)> Edges(Quad quad)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = quad.Corners[i], b = quad.Corners[(i + 1) % 4];
            yield return a.GetHashCode() < b.GetHashCode() ? (a, b) : (b, a);
        }
    }

    private static bool TryBox(List<Quad> group, out GlbShape box)
    {
        box = default;

        Vector3 up = GlbReducer.Unit(group[0].Corners[3] - group[0].Corners[0]);
        Quaternion rotation = Quaternion.LookRotation(group[0].Normal, up);
        Quaternion inverse = Quaternion.Inverse(rotation);

        Vector3[] points = group.SelectMany(q => q.Corners).Select(c => inverse * c).ToArray();
        Bounds bounds = new(points[0], Vector3.zero);
        foreach (Vector3 point in points)
            bounds.Encapsulate(point);

        Vector3 size = bounds.size;
        float tolerance = size.magnitude * 0.005f;

        if (Mathf.Min(size.x, size.y, size.z) <= tolerance)
            return false;

        HashSet<int> sides = new();

        foreach (Quad quad in group)
        {
            Vector3 normal = inverse * quad.Normal;
            int axis = Axis(normal);
            float sign = Mathf.Sign(normal[axis]);
            float plane = bounds.center[axis] + sign * size[axis] * 0.5f;

            if (Mathf.Abs(normal[axis]) < 0.999f || !sides.Add(axis * 2 + (sign > 0f ? 1 : 0)))
                return false;

            foreach (Vector3 corner in quad.Corners)
            {
                Vector3 local = inverse * corner - bounds.center;

                if (Mathf.Abs(local[axis] + bounds.center[axis] - plane) > tolerance)
                    return false;

                for (int other = 0; other < 3; other++)
                {
                    if (other != axis && Mathf.Abs(Mathf.Abs(local[other]) - size[other] * 0.5f) > tolerance)
                        return false;
                }
            }
        }

        box = new GlbShape
        {
            Type = SpawnablePrimitive.Cube,
            Position = rotation * bounds.center,
            Rotation = rotation,
            Scale = size,
            Color = group[0].Color,
        };
        return true;
    }

    private void FindIsosceles(List<GlbFace> faces, bool[] used, List<GlbShape> shapes, bool doubleSided)
    {
        Dictionary<(Vector3, Vector3), List<(int Face, Vector3 End)>> legs = new();

        for (int i = 0; i < faces.Count; i++)
        {
            if (used[i] || !TryRight(faces[i], out Vector3 p, out Vector3 a, out Vector3 b))
                continue;

            foreach ((Vector3 shared, Vector3 end) in new[] { (a, b), (b, a) })
            {
                if (!legs.TryGetValue((p, shared), out List<(int Face, Vector3 End)> list))
                    legs[(p, shared)] = list = new List<(int Face, Vector3 End)>();

                int match = list.FindIndex(o => !used[o.Face] && Matches(faces[i], faces[o.Face])
                                                && (o.End + end - p * 2f).magnitude < (end - p).magnitude * 0.01f);

                if (match >= 0)
                {
                    used[i] = used[list[match].Face] = true;
                    Add(shapes, _isosceles, p, end - p, shared - p, faces[i], doubleSided);
                    break;
                }

                list.Add((i, end));
            }
        }
    }

    private void Fit(List<GlbShape> shapes, GlbFace face, bool doubleSided)
    {
        if (TryRight(face, out Vector3 p, out Vector3 a, out Vector3 b))
        {
            Add(shapes, _right, p, a - p, b - p, face, doubleSided);
            return;
        }

        Vector3[] v = { face.A, face.B, face.C };

        if (_isosceles != null)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 apex = v[i], left = v[(i + 1) % 3], right = v[(i + 2) % 3];
                if (!Same((apex - left).magnitude, (apex - right).magnitude))
                    continue;

                Vector3 middle = (left + right) * 0.5f;
                Add(shapes, _isosceles, middle, (right - left) * 0.5f, apex - middle, face, doubleSided);
                return;
            }
        }

        int longest = Enumerable.Range(0, 3).OrderByDescending(i => (v[(i + 1) % 3] - v[(i + 2) % 3]).sqrMagnitude).First();
        Vector3 c = v[longest], start = v[(longest + 1) % 3], end = v[(longest + 2) % 3];
        Vector3 edge = end - start;

        if (edge.sqrMagnitude <= 1e-12f)
            return;

        float along = Vector3.Dot(c - start, edge) / edge.sqrMagnitude;
        Vector3 foot = start + edge * along;

        if (along > 0.03f)
            Add(shapes, _right, foot, start - foot, c - foot, face, doubleSided);

        if (along < 0.97f)
            Add(shapes, _right, foot, end - foot, c - foot, face, doubleSided);
    }

    private static void Add(List<GlbShape> shapes, Template template, Vector3 origin, Vector3 u, Vector3 v,
        GlbFace face, bool doubleSided)
    {
        Vector3 uAxis = GlbReducer.Unit(u);
        v -= uAxis * Vector3.Dot(v, uAxis);

        if (u.magnitude < 0.001f || v.magnitude < 0.001f)
            return;

        Vector3 normal = Normal(face);
        shapes.Add(Place(template, origin, u, v, normal, face.Color));

        if (doubleSided)
            shapes.Add(Place(template, origin, u, v, -normal, face.Color));
    }

    private static GlbShape Place(Template template, Vector3 origin, Vector3 u, Vector3 v, Vector3 normal, Color32 color)
    {
        Vector3 local = Vector3.Cross(template.U, template.V);

        if (Vector3.Dot(local, template.Front) * Vector3.Dot(Vector3.Cross(u, v), normal) < 0f)
        {
            if (template.Type == SpawnablePrimitive.Triangle90)
                (u, v) = (v, u);
            else
                u = -u;
        }

        Vector3 scale = Vector3.one;
        scale[Axis(template.U)] = u.magnitude / template.U.magnitude;
        scale[Axis(template.V)] = v.magnitude / template.V.magnitude;

        Quaternion rotation =
            Quaternion.LookRotation(GlbReducer.Unit(Vector3.Cross(u, v)), GlbReducer.Unit(v))
            * Quaternion.Inverse(Quaternion.LookRotation(GlbReducer.Unit(local), GlbReducer.Unit(template.V)));

        return new GlbShape
        {
            Type = template.Type,
            Position = origin - rotation * Vector3.Scale(scale, template.Origin),
            Rotation = rotation,
            Scale = scale,
            Color = color,
        };
    }

    private static Vector3 Normal(GlbFace face) => GlbReducer.Unit(Vector3.Cross(face.B - face.A, face.C - face.A));

    private static bool Matches(GlbFace a, GlbFace b) => a.Color.Equals(b.Color) && Vector3.Dot(Normal(a), Normal(b)) > 0.999f;

    private static bool Same(float a, float b) => Mathf.Abs(a - b) <= Mathf.Max(a, b) * 0.005f;

    private static bool TryRight(GlbFace face, out Vector3 corner, out Vector3 a, out Vector3 b)
    {
        Vector3[] v = { face.A, face.B, face.C };

        for (int i = 0; i < 3; i++)
        {
            corner = v[i];
            a = v[(i + 1) % 3];
            b = v[(i + 2) % 3];

            if (Mathf.Abs(Vector3.Dot(GlbReducer.Unit(a - corner), GlbReducer.Unit(b - corner))) < RightTolerance)
                return true;
        }

        corner = a = b = default;
        return false;
    }

    private static Vector3[] Corners(Mesh mesh)
    {
        List<Vector3> corners = new();

        foreach (Vector3 vertex in mesh.vertices)
        {
            if (corners.All(c => (c - vertex).sqrMagnitude > 1e-8f))
                corners.Add(vertex);
        }

        return corners.ToArray();
    }

    private static Template Right()
    {
        Mesh mesh = MaterialCache.GetMeshFromCache(SpawnablePrimitive.Triangle90);
        Vector3[] v = Corners(mesh);

        if (v.Length != 3 || !TryRight(new GlbFace { A = v[0], B = v[1], C = v[2] }, out Vector3 p, out Vector3 a, out Vector3 b))
            return null;

        return Create(SpawnablePrimitive.Triangle90, mesh, p, a - p, b - p);
    }

    private static Template Isosceles()
    {
        Mesh mesh = MaterialCache.GetMeshFromCache(SpawnablePrimitive.Triangle);
        Vector3[] v = Corners(mesh);

        if (v.Length != 3)
            return null;

        for (int i = 0; i < 3; i++)
        {
            Vector3 apex = v[i], left = v[(i + 1) % 3], right = v[(i + 2) % 3];
            if (!Same((apex - left).magnitude, (apex - right).magnitude))
                continue;

            Vector3 middle = (left + right) * 0.5f;
            Template template = Create(SpawnablePrimitive.Triangle, mesh, middle, (right - left) * 0.5f, apex - middle);
            if (template != null)
                return template;
        }

        return null;
    }

    private static Template Create(SpawnablePrimitive type, Mesh mesh, Vector3 origin, Vector3 u, Vector3 v)
    {
        if (!Aligned(u) || !Aligned(v))
            return null;

        Vector3[] vertices = mesh.vertices;
        int[] t = mesh.triangles;

        return new Template
        {
            Type = type,
            Origin = origin,
            U = u,
            V = v,
            Front = GlbReducer.Unit(Vector3.Cross(vertices[t[1]] - vertices[t[0]], vertices[t[2]] - vertices[t[0]])),
        };
    }

    private static int Axis(Vector3 v)
    {
        Vector3 a = new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return a.x > a.y && a.x > a.z ? 0 : a.y > a.z ? 1 : 2;
    }

    private static bool Aligned(Vector3 v) => Mathf.Abs(GlbReducer.Unit(v)[Axis(v)]) > 0.999f;
}