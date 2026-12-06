using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using AegisEditor.API.Attributes;
using Mirror;
using UnityEngine;

namespace AegisEditor.API.Extensions;

/// <summary>
/// Extensions for spawnable asset enums and spawnable prefabs.
/// </summary>
public static class SpawnableAssetExtensions
{
    /// <summary>
    /// Instantiates a prefab, resets its transform and spawns it on the network.
    /// </summary>
    /// <typeparam name="T">The component type.</typeparam>
    /// <param name="prefab">The prefab to instantiate.</param>
    /// <param name="parent">The transform to attach to, or null.</param>
    /// <returns>The spawned instance.</returns>
    public static T SpawnInstance<T>(this T prefab, Transform? parent = null)
        where T : Component
    {
        T instance = UnityEngine.Object.Instantiate(prefab);
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        NetworkServer.Spawn(instance.gameObject);

        return instance;
    }

    /// <summary>
    /// Gets the asset name of an enum member, as defined by its <see cref="AssetsName"/> attribute.
    /// </summary>
    /// <typeparam name="T">The enum type. Must be marked with <see cref="AssetsEnumAttribute"/>.</typeparam>
    /// <param name="id">The enum member.</param>
    /// <returns>The asset name of the member.</returns>
    /// <exception cref="ArgumentException">
    /// The enum type is not marked with <see cref="AssetsEnumAttribute"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The enum member has no <see cref="AssetsName"/> attribute.
    /// </exception>
    public static string GetName<T>(this T id)
        where T : struct, System.Enum
    {
        return AssetNameCache<T>.Names.TryGetValue(id, out string? name)
            ? name
            : throw new InvalidOperationException(
                $"{typeof(T).Name}.{id} has no [{nameof(AssetsName)}] attribute.");
    }

    /// <summary>
    /// Caches the asset names of an enum type, resolved once through reflection.
    /// </summary>
    /// <typeparam name="T">The enum type.</typeparam>
    private static class AssetNameCache<T>
        where T : struct, System.Enum
    {
        /// <summary>
        /// Maps each enum member that has an <see cref="AssetsName"/> attribute to its asset name.
        /// </summary>
        public static readonly Dictionary<T, string> Names = Build();

        private static Dictionary<T, string> Build()
        {
            Type type = typeof(T);

            if (!type.IsDefined(typeof(AssetsEnumAttribute), false))
                throw new ArgumentException(
                    $"{type.Name} is not marked with [{nameof(AssetsEnumAttribute)}].");

            Dictionary<T, string> names = new();

            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                AssetsName? attribute = field.GetCustomAttribute<AssetsName>();

                if (attribute is null)
                    continue;

                names[(T)field.GetValue(null)!] = attribute.Asset;
            }

            return names;
        }
    }
}