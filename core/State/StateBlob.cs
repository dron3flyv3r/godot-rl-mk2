using System;
using GodotRL.Diagnostics;

namespace GodotRL.State;

/// <summary>The element types of a state blob's blocks, as written in its JSON header.</summary>
internal enum BlockType : byte { F32, F64, I32, I64, U8, Text }

internal static class StateBlob
{
    public const int Alignment = 8;

    public static string Name(BlockType type) => type switch
    {
        BlockType.F32 => "f32",
        BlockType.F64 => "f64",
        BlockType.I32 => "i32",
        BlockType.I64 => "i64",
        BlockType.U8 => "u8",
        _ => "text",
    };

    public static bool TryParse(string name, out BlockType type)
    {
        type = name switch
        {
            "f32" => BlockType.F32,
            "f64" => BlockType.F64,
            "i32" => BlockType.I32,
            "i64" => BlockType.I64,
            "u8" => BlockType.U8,
            "text" => BlockType.Text,
            _ => (BlockType)255,
        };
        return (byte)type != 255;
    }

    public static int ElementSize(BlockType type) => type switch
    {
        BlockType.F64 or BlockType.I64 => 8,
        BlockType.F32 or BlockType.I32 => 4,
        _ => 1,
    };

    /// <summary>A key or child name: lowercase snake_case segments, digits and '.' allowed, no '/'.</summary>
    public static void CheckName(string name)
    {
        bool ok = name.Length > 0;
        foreach (char c in name)
            if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.')) ok = false;
        if (!ok)
            throw DiagnosticException.Of(StateReader.BadName, name,
                $"'{name}' is not a state name: use lowercase snake_case segments (digits and '.' allowed, no '/').");
    }

    public static void RequireLittleEndian()
    {
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("State blobs are read and written on little-endian machines only.");
    }
}
