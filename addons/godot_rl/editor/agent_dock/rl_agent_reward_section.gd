@tool
class_name RLAgentRewardSection
extends RLInspectedAgentSection
## The reward: what each source gave in the last step and in the episode so far, the totals, and a graph of the
## step reward over the episode, a point for every step (each report brings the steps that closed since the last). Each
## source's pause toggle arms the game to pause after a step that source pays (RLPauseOnRewardCommand), so a developer
## stops at a hit wall and not at the shaping paid every step.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

const TOTAL_CAPTION := "Total"
const COLUMNS := 4
const CHART_LINES := 6.0
## The most points the graph keeps; past it the oldest quarter goes.
const MAX_POINTS := 2000

var chart: RLChart
## The reward of each step of this episode; made with the first state (keys are not made while the plugin loads).
var points: RLMetricSeries

var _graph: RLChartSeries
var _table: GridContainer
var _head_labels: Array[Label] = []
var _sources := PackedStringArray()
## Caption -> [step MonoLabel, episode MonoLabel] of each row, the total row last.
var _amounts := {}
## Source name -> its pause toggle.
var _pause_toggles := {}
var _context: RLEditorContext
var _captions: Array[String] = []
## The episode and the step the graph shows up to; null before the first report of an agent.
var _episode: Variant = null
var _step: Variant = null
## The sources sent as armed that the game has not confirmed yet, and when they were sent; null while nothing waits.
## How long (milliseconds) after a change of the user's a state report may still keep the toggles from showing what the
## game says: a game that never confirms (a lost command) is believed again after it.
var confirm_msec := 2000
var _unconfirmed: Variant = null
var _sent_at_msec := 0


func order() -> int:
	return 30


func heading() -> String:
	return "Reward"


func build_body(context: RLEditorContext) -> Control:
	_context = context
	var column := VBoxContainer.new()
	_table = GridContainer.new()
	chart = RLChart.new()
	_table.columns = COLUMNS
	for caption in ["Source", "Step", "Episode"]:
		var label := Label.new()
		label.text = caption
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if _head_labels.is_empty() else HORIZONTAL_ALIGNMENT_RIGHT
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL if _head_labels.is_empty() else Control.SIZE_FILL
		_head_labels.append(label)
		_table.add_child(label)
	_table.add_child(Control.new())
	column.add_child(_table)
	chart.smoothing = 0.0
	chart.show_raw = false
	column.add_child(chart)
	return column


## The table's rows by caption: each source, then the total.
func row_captions() -> Array[String]:
	return _captions


func step_text_of(caption: String) -> String:
	return (_amounts[caption][0] as RLMonoLabel).text


func episode_text_of(caption: String) -> String:
	return (_amounts[caption][1] as RLMonoLabel).text


## The toggle that pauses the game after a step source `source_name` pays.
func pause_toggle_of(source_name: String) -> Button:
	return _pause_toggles.get(source_name)


func update(state: RLAgentState) -> void:
	if points == null:
		_start_graph()
	if _captions.is_empty() or state.source_names != _sources:
		_rebuild_rows(state.source_names)
	for i in _sources.size():
		_show_amounts(_sources[i], state.source_step[i], state.source_episode[i])
	_show_amounts(TOTAL_CAPTION, state.step_reward, state.episode_reward)
	_show_armed(state.pause_sources)
	_style()
	_follow_graph(state)


func reset() -> void:
	_episode = null
	_step = null
	_unconfirmed = null
	if points != null:
		points.clear()
		chart.data_changed()


func _start_graph() -> void:
	points = RLMetricSeries.new(RLMetric.game(&"step_reward"))
	_graph = RLChartSeries.of("Step reward", Color(), points)
	chart.set_series([_graph] as Array[RLChartSeries])


func _rebuild_rows(sources: PackedStringArray) -> void:
	for child in _table.get_children().slice(COLUMNS):
		_table.remove_child(child)
		child.free()
	_sources = sources.duplicate()
	_amounts.clear()
	_pause_toggles.clear()
	_unconfirmed = null
	_captions.clear()
	for caption in _sources:
		_add_row(caption, false)
	_add_row(TOTAL_CAPTION, true)


func _add_row(caption: String, total: bool) -> void:
	var name_label := Label.new()
	name_label.text = caption
	name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_table.add_child(name_label)
	var step_label := RLMonoLabel.new()
	var episode_label := RLMonoLabel.new()
	_table.add_child(step_label)
	_table.add_child(episode_label)
	_table.add_child(Control.new() if total else _pause_toggle(caption))
	if total:
		for label in [name_label, step_label, episode_label]:
			label.add_theme_font_override(&"font", RLTheme.bold_font(label))
	_amounts[caption] = [step_label, episode_label]
	_captions.append(caption)


func _pause_toggle(source_name: String) -> Button:
	var toggle := Button.new()
	toggle.toggle_mode = true
	toggle.flat = true
	toggle.tooltip_text = "Pause the game after a step that %s pays" % source_name
	toggle.toggled.connect(func(_on: bool) -> void: _send_armed())
	_pause_toggles[source_name] = toggle
	return toggle


func _send_armed() -> void:
	var command := RLPauseOnRewardCommand.new()
	for source_name in _pause_toggles:
		if (_pause_toggles[source_name] as Button).button_pressed:
			command.sources.append(source_name)
	_unconfirmed = _sorted(command.sources)
	_sent_at_msec = Time.get_ticks_msec()
	_context.hub.send(command)


## The toggles show the sources the game says are armed, except while a change of the user's has not come back in a report:
## a report made before the game heard it would undo the toggle.
func _show_armed(armed: PackedStringArray) -> void:
	if _unconfirmed != null:
		if _sorted(armed) == _unconfirmed or Time.get_ticks_msec() - _sent_at_msec > confirm_msec:
			_unconfirmed = null
		else:
			return
	for source_name in _pause_toggles:
		(_pause_toggles[source_name] as Button).set_pressed_no_signal(armed.has(source_name))


static func _sorted(names: PackedStringArray) -> PackedStringArray:
	var sorted := names.duplicate()
	sorted.sort()
	return sorted


func _show_amounts(caption: String, step_amount: float, episode_amount: float) -> void:
	var labels: Array = _amounts[caption]
	var step_label: RLMonoLabel = labels[0]
	step_label.show_text(AgentFormat.signed(step_amount))
	if is_zero_approx(step_amount):
		step_label.set_tone(RLTheme.dim_text(step_label))
	elif step_amount > 0.0:
		step_label.set_tone(RLTheme.accent(step_label))
	else:
		step_label.set_tone(RLTheme.warning(step_label))
	(labels[1] as RLMonoLabel).show_text(AgentFormat.signed(episode_amount))


func _style() -> void:
	var dim := RLTheme.dim_text(chart)
	for label in _head_labels:
		if label.get_theme_color(&"font_color") != dim:
			label.add_theme_color_override(&"font_color", dim)
	var minimum := Vector2(0.0, RLTheme.line_height(chart, CHART_LINES))
	if chart.custom_minimum_size != minimum:
		chart.custom_minimum_size = minimum
	var pause := RLTheme.icon(chart, &"Pause")
	for toggle in _pause_toggles.values():
		if toggle.icon != pause:
			toggle.icon = pause
	var accent := RLTheme.accent(chart)
	if _graph.color != accent:
		_graph.color = accent
		chart.data_changed()


func _follow_graph(state: RLAgentState) -> void:
	if state.episode != _episode:
		points.clear()
	_episode = state.episode
	if state.recent_steps.is_empty():
		return
	var seconds_per_step := state.episode_seconds / state.episode_step if state.episode_step > 0 else 0.0
	for i in state.recent_steps.size():
		var step := state.recent_steps[i]
		if _step != null and step <= _step:
			points.clear()
		_step = step
		points.append(step, step * seconds_per_step, state.recent_rewards[i])
	if points.size() > MAX_POINTS:
		_drop_oldest_quarter()
	chart.data_changed()


func _drop_oldest_quarter() -> void:
	@warning_ignore("integer_division")
	var first := points.size() / 4
	points.steps = points.steps.slice(first)
	points.times = points.times.slice(first)
	points.values = points.values.slice(first)
