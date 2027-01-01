using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

/// <summary>
/// Quadric edge collapse that keeps the borders between colors.
/// </summary>
internal sealed class GlbReducer
{
    private const float BorderWeight = 10f;

    private readonly List<Vector3> _positions = new();
    private readonly List<double[]> _quadrics = new();
    private readonly List<double[]> _strict = new();
    private readonly List<HashSet<int>> _links = new();
    private readonly List<int> _versions = new();
    private readonly List<int[]> _faces = new();
    private readonly List<Color32> _colors = new();
    private readonly SortedSet<(double Cost, int A, int B, int VersionA, int VersionB)> _queue = new();

    public int Count { get; private set; }

    public GlbReducer(List<GlbFace> faces, float weld)
    {
        Dictionary<Vector3Int, int> lookup = new();

        foreach (GlbFace face in faces)
        {
            int a = Vertex(face.A), b = Vertex(face.B), c = Vertex(face.C);
            if (a == b || b == c || a == c)
                continue;

            int index = _faces.Count;
            _faces.Add(new[] { a, b, c });
            _colors.Add(face.Color);
            _links[a].Add(index);
            _links[b].Add(index);
            _links[c].Add(index);

            Vector3 cross = Vector3.Cross(_positions[b] - _positions[a], _positions[c] - _positions[a]);
            AddPlane(Unit(cross), _positions[a], cross.magnitude * 0.5f, a, b, c);
        }

        Count = _faces.Count;
        AddBorders();

        for (int v = 0; v < _positions.Count; v++)
        {
            foreach (int other in Neighbors(v))
            {
                if (other > v)
                    Push(v, other);
            }
        }

        return;

        int Vertex(Vector3 p)
        {
            Vector3Int key = Vector3Int.RoundToInt(p / weld);
            if (lookup.TryGetValue(key, out int index))
                return index;

            lookup[key] = index = _positions.Count;
            _positions.Add(p);
            _quadrics.Add(new double[10]);
            _strict.Add(new double[10]);
            _links.Add(new HashSet<int>());
            _versions.Add(0);
            return index;
        }
    }

    public static Vector3 Unit(Vector3 v)
    {
        float length = v.magnitude;
        return length > 1e-20f ? v / length : Vector3.zero;
    }

    public IEnumerable<GlbFace> Faces()
    {
        for (int i = 0; i < _faces.Count; i++)
        {
            int[] f = _faces[i];
            if (f != null)
                yield return new GlbFace { A = _positions[f[0]], B = _positions[f[1]], C = _positions[f[2]], Color = _colors[i] };
        }
    }

    public void Reduce(int target, double limit = double.MaxValue)
    {
        List<(double, int, int, int, int)> skipped = new();

        while (Count > target && _queue.Count > 0)
        {
            var edge = _queue.Min;
            _queue.Remove(edge);

            (double _, int a, int b, int versionA, int versionB) = edge;
            if (_versions[a] != versionA || _versions[b] != versionB || _links[a].Count == 0 || _links[b].Count == 0)
                continue;

            Vector3 p = Best(a, b, out _);
            if (Error(_strict[a], p) + Error(_strict[b], p) > limit)
            {
                skipped.Add(edge);
                continue;
            }

            if (Flips(a, b, p) || Flips(b, a, p))
                continue;

            _positions[a] = p;
            for (int i = 0; i < 10; i++)
            {
                _quadrics[a][i] += _quadrics[b][i];
                _strict[a][i] += _strict[b][i];
            }

            foreach (int index in _links[b].ToArray())
            {
                int[] f = _faces[index];

                if (f.Contains(a))
                {
                    foreach (int v in f)
                        _links[v].Remove(index);

                    _faces[index] = null;
                    Count--;
                    continue;
                }

                f[System.Array.IndexOf(f, b)] = a;
                _links[a].Add(index);
            }

            _links[b].Clear();
            _versions[a]++;
            _versions[b]++;

            foreach (int other in Neighbors(a))
                Push(a, other);
        }

        foreach ((double, int, int, int, int) edge in skipped)
            _queue.Add(edge);
    }

    private IEnumerable<int> Neighbors(int v) =>
        _links[v].SelectMany(i => _faces[i]).Where(o => o != v).Distinct();

    private void AddBorders()
    {
        Dictionary<(int, int), List<int>> edges = new();

        for (int i = 0; i < _faces.Count; i++)
        {
            for (int e = 0; e < 3; e++)
            {
                int a = _faces[i][e], b = _faces[i][(e + 1) % 3];
                (int, int) key = a < b ? (a, b) : (b, a);

                if (!edges.TryGetValue(key, out List<int> list))
                    edges[key] = list = new List<int>();

                list.Add(i);
            }
        }

        foreach (KeyValuePair<(int, int), List<int>> pair in edges)
        {
            (int a, int b) = pair.Key;
            List<int> list = pair.Value;

            if (list.Count > 1 && list.All(i => _colors[i].Equals(_colors[list[0]])))
                continue;

            Vector3 edge = _positions[b] - _positions[a];

            foreach (int i in list)
            {
                int[] f = _faces[i];
                Vector3 normal = Vector3.Cross(_positions[f[1]] - _positions[f[0]], _positions[f[2]] - _positions[f[0]]);
                AddPlane(Unit(Vector3.Cross(edge, Unit(normal))), _positions[a], edge.sqrMagnitude * BorderWeight, a, b);
            }
        }
    }

    private void AddPlane(Vector3 n, Vector3 point, double weight, params int[] vertices)
    {
        double a = n.x, b = n.y, c = n.z, d = -Vector3.Dot(n, point);
        double[] q = { a * a, a * b, a * c, a * d, b * b, b * c, b * d, c * c, c * d, d * d };

        foreach (int v in vertices)
        {
            for (int i = 0; i < 10; i++)
            {
                _quadrics[v][i] += q[i] * weight;
                _strict[v][i] += q[i];
            }
        }
    }

    private Vector3 Best(int a, int b, out double cost)
    {
        Vector3 best = default;
        cost = double.MaxValue;

        foreach (Vector3 p in new[] { (_positions[a] + _positions[b]) * 0.5f, _positions[a], _positions[b] })
        {
            double current = Error(_quadrics[a], p) + Error(_quadrics[b], p);
            if (current >= cost)
                continue;

            cost = current;
            best = p;
        }

        return best;
    }

    private static double Error(double[] q, Vector3 p)
    {
        double x = p.x, y = p.y, z = p.z;
        return q[0] * x * x + 2 * q[1] * x * y + 2 * q[2] * x * z + 2 * q[3] * x
               + q[4] * y * y + 2 * q[5] * y * z + 2 * q[6] * y
               + q[7] * z * z + 2 * q[8] * z + q[9];
    }

    private void Push(int a, int b)
    {
        if (a > b)
            (a, b) = (b, a);

        Best(a, b, out double cost);
        _queue.Add((cost, a, b, _versions[a], _versions[b]));
    }

    private bool Flips(int vertex, int other, Vector3 target)
    {
        foreach (int index in _links[vertex])
        {
            int[] f = _faces[index];
            if (f.Contains(other))
                continue;

            Vector3 a = _positions[f[0]], b = _positions[f[1]], c = _positions[f[2]];
            Vector3 before = Unit(Vector3.Cross(b - a, c - a));

            if (f[0] == vertex)
                a = target;
            else if (f[1] == vertex)
                b = target;
            else
                c = target;

            if (before != Vector3.zero && Vector3.Dot(before, Unit(Vector3.Cross(b - a, c - a))) < 0.2f)
                return true;
        }

        return false;
    }
}