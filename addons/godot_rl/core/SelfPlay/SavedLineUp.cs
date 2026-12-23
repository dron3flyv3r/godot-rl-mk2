using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Models;

namespace GodotRL.SelfPlay;

/// <summary>One model for each behavior of a line-up, all saved at the same moment: a pool entry's players.</summary>
public sealed class SavedLineUp
{
    readonly ModelFile[] _models;

    /// <param name="models">In the order of <see cref="LineUp.Behaviors"/>.</param>
    public SavedLineUp(int id, LineUp lineUp, IReadOnlyList<ModelFile> models)
    {
        ArgumentNullException.ThrowIfNull(lineUp);
        ArgumentNullException.ThrowIfNull(models);
        if (models.Count != lineUp.Behaviors.Count)
            throw new ArgumentException($"The line-up {lineUp} needs {lineUp.Behaviors.Count} models, not {models.Count}.", nameof(models));
        Id = id;
        LineUp = lineUp;
        _models = [.. models];
    }

    public int Id { get; }
    public LineUp LineUp { get; }
    public IReadOnlyList<ModelFile> Models => _models;

    public static ISyncCodec<SavedLineUp> Codec { get; } = new WireCodec();

    sealed class WireCodec : ISyncCodec<SavedLineUp>
    {
        public void Write(WireBuffer buffer, SavedLineUp value)
        {
            buffer.WriteI32(value.Id);
            buffer.WriteU16(checked((ushort)value._models.Length));
            for (int i = 0; i < value._models.Length; i++)
            {
                buffer.WriteString(value.LineUp.Behaviors[i]);
                buffer.WriteBlob(value._models[i].ToBytes());
            }
        }

        public SavedLineUp Read(ref WireReader reader)
        {
            int id = reader.ReadI32();
            var behaviors = new string[reader.ReadU16()];
            var models = new ModelFile[behaviors.Length];
            for (int i = 0; i < behaviors.Length; i++)
            {
                behaviors[i] = reader.ReadString();
                models[i] = ModelOf(reader.ReadBlob().Span);
            }
            return new SavedLineUp(id, new LineUp(behaviors), models);
        }
    }

    internal static ModelFile ModelOf(ReadOnlySpan<byte> bytes)
    {
        var diagnostics = new DiagnosticList();
        var model = ModelFile.FromBytes(bytes, diagnostics);
        diagnostics.ThrowIfErrors();
        return model ?? throw new InvalidOperationException("A saved opponent holds no model.");
    }
}
