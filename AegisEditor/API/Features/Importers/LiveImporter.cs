using System.IO;

namespace AegisEditor.API.Features.Importers;

/// <summary>
/// A format that can be imported on the running server.
/// </summary>
public abstract class LiveImporter
{
    /// <summary>
    /// Display name of the format.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Checks if the importer understands the path.
    /// </summary>
    public abstract bool CanImport(string path);

    /// <summary>
    /// Imports the source of the context. Throws on invalid input.
    /// </summary>
    public abstract void Import(LiveImportContext context);
}

/// <summary>
/// Base live importer. Subclasses only parse the format and build the objects.
/// </summary>
/// <typeparam name="TData">The parsed representation of the format.</typeparam>
public abstract class LiveImporter<TData> : LiveImporter where TData : class
{
    /// <inheritdoc />
    public sealed override void Import(LiveImportContext context)
    {
        TData data = Parse(context.SourcePath)
                     ?? throw new InvalidDataException($"{context.SourcePath} is not a {Name} file.");

        Build(data, context);
    }

    /// <summary>
    /// Reads the path into data.
    /// </summary>
    protected abstract TData Parse(string path);

    /// <summary>
    /// Creates the objects of the data inside the context.
    /// </summary>
    protected abstract void Build(TData data, LiveImportContext context);
}
