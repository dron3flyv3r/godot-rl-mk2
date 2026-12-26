using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class FilesResultKind : ResultKind<Files>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/files_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Folder = "folder", Items = "items", Name = "name", About = "about", Bytes = "bytes";
    }

    public override string Id => "files";
    public override string Label => "Files";

    internal override Dictionary<string, object> Fields(Files result, ResultTree tree) => new()
    {
        [Keys.Folder] = result.Folder,
        [Keys.Items] = new List<object>(result.Items.Select(File)),
    };

    static Dictionary<string, object> File(WrittenFile file) => new()
    {
        [Keys.Name] = file.Name,
        [Keys.About] = file.About,
        [Keys.Bytes] = file.Bytes,
    };
}
