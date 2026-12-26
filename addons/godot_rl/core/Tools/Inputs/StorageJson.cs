using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// How a tool's values are written: readable, enums by name, fields too, and NaN as text. The serializer caches how to read each
/// type for the whole process, which would keep the tools' assemblies loaded after a build: the caches are emptied before the unload.
/// </summary>
internal static class StorageJson
{
    public static readonly JsonSerializerOptions Options = Create();

    static JsonSerializerOptions Create()
    {
        AssemblyUnload.Run(EmptySerializerCaches);
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            NewLine = "\n",
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() },
        };
    }

    /// <summary>The runtime's own hot reload hook; .NET has no public call for it.</summary>
    static void EmptySerializerCaches() =>
        typeof(JsonSerializerOptions).Assembly.GetType("System.Text.Json.JsonSerializerOptionsUpdateHandler")
            ?.GetMethod("ClearCache", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, [null]);
}
