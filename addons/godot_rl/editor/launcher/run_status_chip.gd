@tool
extends Button
## The run bar's status chip: nothing while idle; while a run goes the behavior, then its lesson, steps per second and
## share done in the editor's monospace font (or the scene check or the game being played); after it the best reward
## and whether a model was saved, or the problem that stopped it. It follows the hub's launcher and its training
## reports, restyles itself from the editor's colours (the accent while a run goes, the warning colour while it is paused
## or for a problem).
## Clicked, it opens the dialog about a launch problem, else it shows the run on the GodotRL screen (the screen as it is when the launch has no run). The chip is never
## wider than MAX_LINES text lines, so it leaves room for the editor's main-screen tabs: a longer head ends in an
## ellipsis, the figures are never cut (the button's right margin holds them), and the tooltip holds all of it.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RunStatusText := preload("res://addons/godot_rl/editor/launcher/run_status_text.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")

## How far the chip's fill moves from the editor's panel colour towards the state's colour.
const TINT := 0.3
const STYLED_STATES: Array[StringName] = [&"normal", &"hover", &"pressed"]
## The widest the chip gets, in lines of the editor's text.
const MAX_LINES := 13.0
## How far the figures' colour moves from the editor's text colour towards the accent.
const FIGURES_TINT := 0.4

## Clicked while a launch problem is on: tell the user about it.
signal problem_opened()

var context: RLEditorContext
## A training run's figures, drawn in the room the chip's right margin keeps for them.
var figures := RLMonoLabel.new(HORIZONTAL_ALIGNMENT_RIGHT)
var _applied_fill := Color.TRANSPARENT
var _applied_room := 0.0
var _restyling := false


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLRunStatus"
	flat = false
	clip_text = true
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	figures.mouse_filter = Control.MOUSE_FILTER_IGNORE
	figures.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	figures.set_anchors_preset(Control.PRESET_RIGHT_WIDE)
	figures.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	add_child(figures)
	figures.minimum_size_changed.connect(_on_figures_resized)
	pressed.connect(_on_pressed)
	context.hub.launch_changed.connect(refresh)
	context.hub.message_received.connect(_on_message)
	refresh()


## Shows the launcher's state now.
func refresh() -> void:
	var launcher := context.hub.launcher
	var head := RunStatusText.head(launcher)
	visible = launcher.state != RLLauncherStatus.RLLauncherState.IDLE
	if text != head:
		text = head
	figures.show_text(RunStatusText.figures(launcher))
	figures.visible = not figures.text.is_empty()
	var hint := RunStatusText.tooltip(launcher)
	if tooltip_text != hint:
		tooltip_text = hint
	_restyle()
	_update_icon()
	_fit_width()


## The widest the chip may be.
func max_width() -> float:
	return RLTheme.line_height(self, MAX_LINES)


## The whole line the chip shows: its head, then its figures.
func line() -> String:
	return RunStatusText.text(context.hub.launcher)


## The width the figures take in the chip's right margin (the label's own minimum width), with the gap before them; 0
## with no figures.
func figures_room() -> float:
	if figures.text.is_empty() or not is_inside_tree():
		return 0.0
	return ceilf(figures.get_combined_minimum_size().x) + get_theme_constant(&"h_separation")


## Shows the launch's run on the GodotRL screen: the first session's run folder, or the screen as it is without one.
func show_run() -> void:
	var status := context.hub.launcher.status
	for session in status.sessions if status != null else []:
		if not session.folder.is_empty():
			context.show_run(ProjectSettings.globalize_path(session.folder).simplify_path())
			return
	context.show_screen()


func _on_pressed() -> void:
	if context.hub.launcher.is_launch_problem():
		problem_opened.emit()
	else:
		show_run()


func _on_figures_resized() -> void:
	_restyle()
	_fit_width()


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport or message is RLSceneCheckReport:
		refresh()


func _fill_of(launcher: RLLauncherStatus) -> Color:
	var panel := RLTheme.color(self, &"base_color")
	if launcher.state == RLLauncherStatus.RLLauncherState.TRAINING and launcher.paused:
		return panel.lerp(RLTheme.warning(self), TINT)
	match launcher.state:
		RLLauncherStatus.RLLauncherState.CHECKING, RLLauncherStatus.RLLauncherState.TRAINING, RLLauncherStatus.RLLauncherState.PLAYING:
			return panel.lerp(RLTheme.accent(self), TINT)
		RLLauncherStatus.RLLauncherState.PROBLEM:
			return panel.lerp(RLTheme.warning(self), TINT)
	return panel.lightened(TINT * 0.3)


## The chip's boxes in the state's fill, their right margin widened by the figures' room, the figures placed in it.
## `again` rebuilds them for a new editor theme; otherwise only a new fill or room does.
func _restyle(again := false) -> void:
	if not is_inside_tree():
		return
	var fill := _fill_of(context.hub.launcher)
	var room := figures_room()
	if not again and fill == _applied_fill and room == _applied_room:
		return
	_applied_fill = fill
	_applied_room = room
	_restyling = true
	begin_bulk_theme_override()
	var margin := 0.0
	for state in STYLED_STATES:
		remove_theme_stylebox_override(state)
		var base := get_theme_stylebox(state, &"Button")
		var style: StyleBoxFlat = base.duplicate() if base is StyleBoxFlat else StyleBoxFlat.new()
		margin = base.get_margin(SIDE_RIGHT)
		style.bg_color = fill
		style.content_margin_right = margin + room
		add_theme_stylebox_override(state, style)
	end_bulk_theme_override()
	_restyling = false
	figures.offset_right = -margin
	figures.offset_left = -margin - maxf(room - get_theme_constant(&"h_separation"), 0.0)
	figures.set_tone(RLTheme.text(self).lerp(RLTheme.accent(self), FIGURES_TINT))


func _update_icon() -> void:
	var launcher := context.hub.launcher
	if launcher.state == RLLauncherStatus.RLLauncherState.TRAINING and launcher.paused:
		icon = RLTheme.icon(self, &"Pause")
		return
	match launcher.state:
		RLLauncherStatus.RLLauncherState.FINISHED:
			icon = RLTheme.icon(self, &"StatusSuccess")
		RLLauncherStatus.RLLauncherState.PROBLEM:
			icon = RLTheme.icon(self, &"StatusWarning")
		_:
			icon = RLTheme.icon(self, &"Play")


## As wide as its line needs, up to max_width(), and never narrower than its icon and figures. The chip always clips its
## head, so its own minimum width leaves the text out: the head's width is measured once with the font and added.
func _fit_width() -> void:
	var chrome := get_minimum_size().x
	var natural := chrome + _head_width()
	var width := maxf(chrome, minf(natural, max_width()))
	if custom_minimum_size.x != width:
		custom_minimum_size.x = width


## The width of the head in the chip's font, with the gap that separates it from the icon.
func _head_width() -> float:
	if text.is_empty():
		return 0.0
	var font := get_theme_font(&"font")
	return font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, get_theme_font_size(&"font_size")).x \
			+ get_theme_constant(&"h_separation")


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and context != null and not _restyling:
		_restyle(true)
		_update_icon()
		_fit_width()
