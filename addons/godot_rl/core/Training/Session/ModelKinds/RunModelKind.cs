using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// One kind of model file a run keeps, known by its file name. A new kind is a new class (and, for the editor's pages, a
/// GDScript <c>RLRunModelKind</c>).
/// </summary>
public abstract class RunModelKind : Descriptor
{
    /// <summary>Lower is offered first.</summary>
    public abstract int Order { get; }

    /// <summary>What the model in <paramref name="fileName"/> is called, and where it comes among its kind; null when it is not of this kind.</summary>
    public abstract (string Label, int Place)? Describe(string fileName);
}
