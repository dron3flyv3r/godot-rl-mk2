using System.Text.Json;

namespace GodotRL.Models;

/// <summary>How GodotRL writes JSON that people read: indented, with the same bytes on every system.</summary>
public static class JsonText
{
    public static JsonWriterOptions Indented => new() { Indented = true, NewLine = "\n" };
}
