using AegisEditor.API.Features.Spawnable;

namespace AegisEditor.API.Interfaces;

// i cannot name </3.

/// <summary>
/// Checks if the object is useless before even spawning it.
/// for <see cref="AegisSpawnable"/>.
/// </summary>
public interface IPreCheckUseless
{
    /// <summary>
    /// Checks whether the spawnable serves no purpose and should be skipped.
    /// </summary>
    /// <returns>True if the spawnable should not be spawned.</returns>
    bool IsUseless();
}