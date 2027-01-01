using System;

namespace AegisEditor.API.Attributes;

/// <summary>
/// Marks an <see cref="Enum"/> as an asset enum whose members can be resolved to a name through <see cref="AssetsName"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class AssetsEnumAttribute : Attribute { }