namespace GodotRL.Tools;

/// <summary>One picture under its caption, as large as its place, with sharp pixels.</summary>
public sealed record PictureView(Picture Picture, string Caption = "") : Result;
