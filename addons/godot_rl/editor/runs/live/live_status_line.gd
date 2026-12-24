@tool
extends HBoxContainer
## The line at the top of the GodotRL screen while a run trains: a dot (green while it trains, the warning colour while it
## is paused) and "reach_discrete training · lesson 2/4 · 41% · 4.2k steps/s". Hidden while nothing trains. It follows the
## hub's training reports. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

var dot := ColorSwatch.new()
var label := Label.new()

var _context: RLEditorContext


func _init(context: RLEditorContext) -> void:
	_context = context
	name = &"GodotRLStatusLine"
	alignment = BoxContainer.ALIGNMENT_END
	dot.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(dot)
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(label)
	context.hub.message_received.connect(_on_message)
	context.hub.launch_changed.connect(refresh)
	refresh()


## Shows the run as the launcher knows it now.
func refresh() -> void:
	var launcher := _context.hub.launcher
	var trains := launcher.state == RLLauncherStatus.RLLauncherState.TRAINING and launcher.status != null
	var line := LiveText.summary(launcher.status, launcher.paused) if trains else ""
	visible = not line.is_empty()
	if label.text != line:
		label.text = line
	_tint()


func _tint() -> void:
	var color := RLTheme.warning(self) if _context.hub.launcher.paused else RLTheme.success(self)
	if dot.color != color:
		dot.color = color


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport:
		refresh()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_tint()
