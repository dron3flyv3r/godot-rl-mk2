using System.Globalization;
using System.IO;

namespace GodotRL.Tools;

/// <summary>A file's path, last write and length as text: another text when the file changed.</summary>
internal static class FileStamp
{
    public static string Of(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? string.Create(CultureInfo.InvariantCulture, $"{path}|{file.LastWriteTimeUtc.Ticks}|{file.Length}") : path;
    }
}
