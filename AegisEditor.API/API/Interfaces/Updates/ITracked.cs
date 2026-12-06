namespace AegisEditor.API.Interfaces.Updates;

/// <summary>
/// Marks a spawnable whose properties are tracked and synced to the client when they change.
/// </summary>
internal interface ITracked
{
    /// <summary>
    /// Registers the tracked properties with <c>Track</c>.
    /// </summary>
    void RegisterTracked();
}