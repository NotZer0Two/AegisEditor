using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace AegisEditor.LiveImporter.MER.Data;

/// <summary>
/// Object of a MER file. Keys ignore case and underscores, so "primitive_type" matches "PrimitiveType".
/// </summary>
public sealed class MerMap : Dictionary<string, object>
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>
    /// Creates an empty map.
    /// </summary>
    public MerMap() : base(new KeyComparer())
    {
    }

    public bool Has(string key) => TryGetValue(key, out object value) && value != null;

    public string Text(string key, string fallback = "") =>
        TryGetValue(key, out object value) && value is string text ? text : fallback;

    public float Float(string key, float fallback = 0f) =>
        float.TryParse(Text(key), NumberStyles.Float, Culture, out float value) ? value : fallback;

    public int Int(string key, int fallback = 0) =>
        double.TryParse(Text(key), NumberStyles.Float, Culture, out double value) ? (int)Math.Round(value) : fallback;

    public bool Bool(string key, bool fallback = false) =>
        bool.TryParse(Text(key), out bool value) ? value : fallback;

    public T Enum<T>(string key, T fallback) where T : struct, System.Enum =>
        System.Enum.TryParse(Text(key), true, out T value) ? value : fallback;

    public MerMap Map(string key) => TryGetValue(key, out object value) && value is MerMap map ? map : new MerMap();

    public List<object> List(string key) =>
        TryGetValue(key, out object value) && value is List<object> list ? list : new List<object>();

    public IEnumerable<MerMap> Maps(string key) => List(key).OfType<MerMap>();

    /// <summary>
    /// Reads a vector written as "(x, y, z)" or as an object with x, y and z.
    /// </summary>
    public Vector3 Vector(string key, Vector3 fallback = default)
    {
        if (!TryGetValue(key, out object value))
            return fallback;

        if (value is MerMap map)
            return new Vector3(map.Float("x"), map.Float("y"), map.Float("z"));

        if (value is not string text)
            return fallback;

        string[] parts = text.Trim('(', ')', ' ').Split(',');
        Vector3 result = fallback;

        for (int i = 0; i < parts.Length && i < 3; i++)
        {
            if (float.TryParse(parts[i], NumberStyles.Float, Culture, out float component))
                result[i] = component;
        }

        return result;
    }

    private sealed class KeyComparer : IEqualityComparer<string>
    {
        public bool Equals(string x, string y) => string.Equals(Clean(x), Clean(y), StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(string key) => StringComparer.OrdinalIgnoreCase.GetHashCode(Clean(key));

        private static string Clean(string key) => key?.Replace("_", string.Empty) ?? string.Empty;
    }
}
