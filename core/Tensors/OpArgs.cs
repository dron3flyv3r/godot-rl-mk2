using System;

namespace GodotRL.Tensors;

/// <summary>An op's typed arguments. A struct, so recording an op allocates nothing; each accessor checks its factory.</summary>
public readonly struct OpArgs
{
    enum Form : byte { None, Scalar, Range, Affine, Axis, Slice, Columns, Rows, Payload }

    readonly Form _form;
    readonly float _a, _b;
    readonly int _i, _j;
    readonly bool _flag;
    readonly (int Offset, int Count)[]? _ranges;
    readonly int[]? _indices;
    readonly object? _payload;

    OpArgs(Form form, float a = 0, float b = 0, int i = 0, int j = 0, bool flag = false,
           (int, int)[]? ranges = null, int[]? indices = null, object? payload = null)
    {
        _form = form; _a = a; _b = b; _i = i; _j = j; _flag = flag; _ranges = ranges; _indices = indices; _payload = payload;
    }

    public static OpArgs Scalar(float value) => new(Form.Scalar, a: value);
    public static OpArgs Range(float min, float max) => new(Form.Range, a: min, b: max);
    /// <summary><c>x · scale + shift</c>: negation, scalar add and scalar multiply.</summary>
    public static OpArgs Affine(float scale, float shift) => new(Form.Affine, a: scale, b: shift);
    public static OpArgs Axis(int axis, bool keepDim) => new(Form.Axis, i: axis, flag: keepDim);
    public static OpArgs Slice(int start, int count) => new(Form.Slice, i: start, j: count);
    /// <summary>Column ranges of the last axis; the array is the one the caller already holds.</summary>
    public static OpArgs Columns((int Offset, int Count)[] ranges) => new(Form.Columns, ranges: ranges);
    /// <summary>Row indices (take rows, gather); the array is the one the caller already holds.</summary>
    public static OpArgs Rows(int[] indices) => new(Form.Rows, indices: indices);
    /// <summary>
    /// Arguments of an op family outside these forms (a convolution's kernel, stride and padding): an object the
    /// caller already holds (a layer's settings), so recording still allocates nothing.
    /// </summary>
    public static OpArgs Of<T>(T payload) where T : class => new(Form.Payload, payload: payload);

    public float Value => Is(Form.Scalar)._a;
    public float Min => Is(Form.Range)._a;
    public float Max => Is(Form.Range)._b;
    public float Scale => Is(Form.Affine)._a;
    public float Shift => Is(Form.Affine)._b;
    public int AxisIndex => Is(Form.Axis)._i;
    public bool KeepDim => Is(Form.Axis)._flag;
    public int Start => Is(Form.Slice)._i;
    public int Count => Is(Form.Slice)._j;
    public (int Offset, int Count)[] Ranges => Is(Form.Columns)._ranges!;
    public int[] Indices => Is(Form.Rows)._indices!;
    public T Payload<T>() where T : class =>
        Is(Form.Payload)._payload as T ?? throw new InvalidOperationException($"These op arguments do not carry a {typeof(T).Name}.");

    OpArgs Is(Form form) =>
        _form == form ? this : throw new InvalidOperationException($"These op arguments were made by OpArgs.{_form}, not OpArgs.{form}.");
}
