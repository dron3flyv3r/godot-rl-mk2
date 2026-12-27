using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// Occlusion: covers one patch of the picture after the other with the usual picture and sees how much the output loses. Every pixel gets the mean over
/// the patches that covered it, shared equally by its channels.
/// </summary>
public sealed class CoverPatches : AttributionMethod
{
    const int PatchesInHeight = 6, StridesInPatch = 4;

    public override string Id => "cover_patches";
    public override string Label => "Cover patches";

    /// <summary>The patch's side in pixels; 0 is a sixth of the picture's height.</summary>
    public int PatchSize { get; init; }

    /// <summary>The pixels from one patch to the next; 0 is a quarter of the patch.</summary>
    public int Stride { get; init; }

    public override bool Fits(ObservationKey input) => ObservationKinds.IsPicture(input);
    public override int? RankFor(ObservationKey input) => ObservationKinds.IsPicture(input) ? 0 : null;

    public override string AboutBrightSpots(string action) => $"Covering a bright spot changes {action} most.";

    public override float[] Explain(AttributionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Fits(request.Input)) throw new ArgumentException($"'{request.Input.Name}' is not a picture.", nameof(request));
        var grid = new Grid(request, PatchSize, Stride);
        using var noGrad = Autograd.NoGrad();
        var arena = new TensorArena();
        var usual = request.Run(request.Observation);
        var tally = new Tally(grid);
        int done = 0;
        foreach (var batch in grid.Patches.Chunk(request.MostRows))
        {
            using (arena.Begin())
            {
                var changes = request.Output.Changes(request.Run(grid.Covered(batch)), usual);
                for (int i = 0; i < batch.Length; i++) tally.Add(batch[i], changes[i]);
            }
            request.Progress?.Invoke((double)(done += batch.Length) / grid.Patches.Count);
        }
        return tally.PerValue();
    }

    /// <summary>The picture inside the observation, and the patches that together cover all of it.</summary>
    sealed class Grid
    {
        readonly float[] _observation, _baseline;
        readonly int _start;

        public Grid(AttributionRequest request, int patchSize, int stride)
        {
            var shape = request.Shape;
            (Height, Width, Channels) = (shape[0], shape[1], shape[2]);
            _observation = request.Observation.ToArray();
            _baseline = request.Baseline.ToArray();
            _start = request.Range.Start;
            int side = patchSize > 0 ? patchSize : Math.Max(1, (int)MathF.Round((float)Height / PatchesInHeight));
            int step = stride > 0 ? stride : Math.Max(1, (int)MathF.Round((float)side / StridesInPatch));
            int height = Math.Min(side, Height), width = Math.Min(side, Width);
            Patches = [.. from top in Starts(Height - height, step) from left in Starts(Width - width, step) select new PicturePatch(top, left, height, width)];
        }

        public int Height { get; }
        public int Width { get; }
        public int Channels { get; }
        public IReadOnlyList<PicturePatch> Patches { get; }

        /// <summary>Every step, and the edge.</summary>
        static IEnumerable<int> Starts(int last, int step)
        {
            for (int at = 0; at < last; at += step) yield return at;
            yield return last;
        }

        /// <summary>One observation for each patch, with that patch covered.</summary>
        public Tensor Covered(PicturePatch[] patches)
        {
            int size = _observation.Length;
            var rows = Tensor.Zeros(patches.Length, size);
            using var write = rows.OpenWrite();
            for (int i = 0; i < patches.Length; i++)
            {
                var row = write.Values.Slice(i * size, size);
                _observation.CopyTo(row);
                for (int y = patches[i].Top; y < patches[i].Top + patches[i].Height; y++)
                {
                    int from = _start + (y * Width + patches[i].Left) * Channels, count = patches[i].Width * Channels;
                    _baseline.AsSpan(from, count).CopyTo(row[from..]);
                }
            }
            return rows;
        }
    }

    /// <summary>The changes of the patches on every pixel.</summary>
    sealed class Tally(Grid grid)
    {
        readonly double[] _sum = new double[grid.Height * grid.Width];
        readonly int[] _count = new int[grid.Height * grid.Width];

        public void Add(PicturePatch patch, float change)
        {
            for (int y = patch.Top; y < patch.Top + patch.Height; y++)
                for (int x = patch.Left; x < patch.Left + patch.Width; x++)
                {
                    _sum[y * grid.Width + x] += change;
                    _count[y * grid.Width + x]++;
                }
        }

        public float[] PerValue()
        {
            var values = new float[_sum.Length * grid.Channels];
            for (int pixel = 0; pixel < _sum.Length; pixel++)
                values.AsSpan(pixel * grid.Channels, grid.Channels).Fill((float)(_sum[pixel] / _count[pixel] / grid.Channels));
            return values;
        }
    }
}
