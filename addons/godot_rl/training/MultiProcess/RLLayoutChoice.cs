using GodotRL.Discovery;

namespace GodotRL;

/// <summary>Who decides a number of the layout: calibration (<see cref="Auto"/>) or the Inspector (<see cref="Fixed"/>).</summary>
[GdMirror("res://addons/godot_rl/editor/launcher/multi_process_node.gd", Member = "LayoutChoice")]
public enum RLLayoutChoice { Auto, Fixed }
