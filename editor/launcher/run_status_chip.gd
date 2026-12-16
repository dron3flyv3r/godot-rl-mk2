@tool
extends Button
## The run bar's status chip: nothing while idle; while a run goes the behavior, lesson, share done and steps per second
## (or the scene check or the game being played); after it the best reward and whether a model was saved, or the
## problem that stopped it. It follows the hub's launcher and its training reports, restyles itself from the editor's
## colours (the accent while a run goes, the warning colour for a problem). Clicked, it shows the run on the GodotRL
## screen (the screen as it is when the launch has no run). The chip is never wider than MAX_LINES text lines, so it
## leaves room for the editor's main-screen tabs; a longer line ends in an ellipsis and the tooltip holds all of it.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RunStatusText := preload("res://addons/godot_rl/editor/launcher/run_status_text.gd")

## How far the chip's fill moves from the editor's panel colour towards the state's colour.
const TINT := 0.3
const STYLED_STATES: Array[StringName] = [&"normal", &"hover", &"pressed"]
## The widest the chip gets, in lines of the editor's text.
const MAX_LINES := 12.0

var context: RLEditorContext
var _applied_fill := Color.TRANSPARENT


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLRunStatus"
	flat = false
	pressed.connect(show_run)
	context.hub.launch_changed.connect(refresh)
	context.hub.message_received.connect(_on_message)
	refresh()


## Shows the launcher's state now.
func refresh() -> void:
	var launcher := context.hub.launcher
	var line := RunStatusText.text(launcher)
	visible = launcher.state != LauncherStatus.LauncherState.IDLE
	if text != line:
		text = line
	var hint := RunStatusText.tooltip(launcher)
	if tooltip_text != hint:
		tooltip_text = hint
	_restyle()
	_update_icon()
	_fit_width()


## The widest the chip may be.
func max_width() -> float:
	return RLTheme.line_height(self, MAX_LINES)


## Shows the launch's run on the GodotRL screen: the first session's run folder, or the screen as it is without one.
func show_run() -> void:
	var status := context.hub.launcher.status
	for session in status.sessions if status != null else []:
		if not session.folder.is_empty():
			context.show_run(ProjectSettings.globalize_path(session.folder).simplify_path())
			return
	context.show_screen()


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport or message is RLSceneCheckReport:
		refresh()


func _fill_of(state: LauncherStatus.LauncherState) -> Color:
	var panel := RLTheme.color(self, &"base_color")
	match state:
		LauncherStatus.LauncherState.CHECKING, LauncherStatus.LauncherState.TRAINING, LauncherStatus.LauncherState.PLAYING:
			return panel.lerp(RLTheme.accent(self), TINT)
		LauncherStatus.LauncherState.PROBLEM:
			return panel.lerp(RLTheme.warning(self), TINT)
	return panel.lightened(TINT * 0.3)


func _restyle() -> void:
	var fill := _fill_of(context.hub.launcher.state)
	if fill == _applied_fill:
		return
	_applied_fill = fill
	for state in STYLED_STATES:
		var base := get_theme_stylebox(state, &"Button")
		var style: StyleBoxFlat = base.duplicate() if base is StyleBoxFlat else StyleBoxFlat.new()
		style.bg_color = fill
		add_theme_stylebox_override(state, style)


func _update_icon() -> void:
	match context.hub.launcher.state:
		LauncherStatus.LauncherState.FINISHED:
			icon = RLTheme.icon(self, &"StatusSuccess")
		LauncherStatus.LauncherState.PROBLEM:
			icon = RLTheme.icon(self, &"StatusWarning")
		_:
			icon = RLTheme.icon(self, &"Play")


## As wide as its line needs, up to max_width(): the line's natural width is measured unclipped, then the chip clips.
func _fit_width() -> void:
	clip_text = false
	text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
	var natural := get_minimum_size().x
	clip_text = true
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	var width := minf(natural, max_width())
	if custom_minimum_size.x != width:
		custom_minimum_size.x = width


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and context != null:
		_restyle()
		_update_icon()
		_fit_width()
