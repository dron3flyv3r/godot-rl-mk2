using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Training.Session;

/// <summary>
/// The sections a session reports, in the order they were described, one per <see cref="RunSectionKey"/>. A second
/// section with a taken key is refused with <see cref="Duplicate"/>: the first one stays.
/// </summary>
public sealed class RunSections : IReadOnlyList<IRunSection>
{
    public static readonly DiagnosticCode Duplicate = new("run.duplicate_section", Severity.Warning,
        "Two parts of training describe a run section under the same name; the first is kept.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly List<IRunSection> _sections = new();

    public int Count => _sections.Count;
    public IRunSection this[int index] => _sections[index];

    /// <summary>Adds <paramref name="section"/>; false (and a <see cref="Duplicate"/> warning) when its key is taken.</summary>
    public bool Describe(IRunSection section, DiagnosticList diagnostics)
    {
        System.ArgumentNullException.ThrowIfNull(section);
        if (Of(section.Key) is { } taken)
        {
            if (!ReferenceEquals(taken, section))
                diagnostics.Warn(Duplicate, section.Key.Name,
                    $"Two run sections are named '{section.Key.Name}' ({taken.GetType().Name} and {section.GetType().Name}); the first is kept.");
            return false;
        }
        _sections.Add(section);
        return true;
    }

    public IRunSection? Of(RunSectionKey key)
    {
        foreach (var section in _sections)
            if (section.Key.Equals(key)) return section;
        return null;
    }

    /// <summary>Every section as an object under its key.</summary>
    public void WriteAll(Utf8JsonWriter json)
    {
        foreach (var section in _sections)
        {
            json.WriteStartObject(section.Key.Name);
            section.Write(json);
            json.WriteEndObject();
        }
    }

    /// <summary>Every section as one JSON object (the live status carries it); not for a hot path.</summary>
    public string ToJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            WriteAll(json);
            json.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public IEnumerator<IRunSection> GetEnumerator() => _sections.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
