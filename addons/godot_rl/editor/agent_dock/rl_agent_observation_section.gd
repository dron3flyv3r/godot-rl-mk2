@tool
class_name RLAgentObservationSection
extends RLInspectedAgentSection
## What the agent observes: each value as the agent gave it, with a bar of where it sits in its declared range. A value
## outside its range (or not a number) is drawn in the editor's warning colour and named below; the policy gets it
## clamped. A tensor input is one row with the lowest and highest value it holds, and an image one row with its size.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const RLRangeBar := preload("res://addons/godot_rl/editor/ui/range_bar.gd")
const RLObservedTensor := preload("res://addons/godot_rl/runtime/debug/records/observed_tensor.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

const COLUMNS := 3
## How many names the out-of-range note lists before it says "and N more".
const NAMES_IN_NOTE := 3

var _grid: GridContainer
var _note: Label
var _signature := PackedStringArray()
var _values: Array[RLMonoLabel] = []
var _bars: Array[RLRangeBar] = []
var _captions: Array[Label] = []


func order() -> int:
	return 40


func heading() -> String:
	return "Observations"


func build_body(_context: RLEditorContext) -> Control:
	var column := VBoxContainer.new()
	_grid = GridContainer.new()
	_note = Label.new()
	_grid.columns = COLUMNS
	column.add_child(_grid)
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_note.visible = false
	column.add_child(_note)
	return column


## The observation rows' names in order: the vector values, then the tensors.
func row_names() -> PackedStringArray:
	return _signature


func value_text_of(row: int) -> String:
	return _values[row].text


func bar_of(row: int) -> RLRangeBar:
	return _bars[row]


func note_text() -> String:
	return _note.text if _note.visible else ""


func update(state: RLAgentState) -> void:
	var names := _row_names_of(state)
	if names != _signature:
		_rebuild(names)
	var outside := PackedStringArray()
	var ranges := PackedStringArray()
	var count := mini(state.observation_labels.size(), state.observation_raw.size())
	for i in count:
		var value := state.observation_raw[i]
		var low := state.observation_low[i]
		var high := state.observation_high[i]
		_values[i].show_text(AgentFormat.plain(value))
		_bars[i].set_fill(clampf(0.0, low, high), value, low, high)
		_flag(i, outside, ranges, low, high)
	for t in state.tensors.size():
		if state.tensors[t].is_image:
			_show_image(count + t, state.tensors[t])
		else:
			_show_tensor(count + t, state.tensors[t], outside, ranges)
	_show_note(outside, ranges)
	_style()


func _show_image(row: int, tensor: RLObservedTensor) -> void:
	_values[row].show_text("%s image" % _size_text(tensor.shape))
	_bars[row].modulate = Color.TRANSPARENT


func _show_tensor(row: int, tensor: RLObservedTensor, outside: PackedStringArray, ranges: PackedStringArray) -> void:
	if tensor.raw.is_empty():
		_values[row].show_text("")
		_bars[row].set_fill(tensor.low, tensor.low, tensor.low, tensor.high)
	else:
		var lowest := INF
		var highest := -INF
		for value in tensor.raw:
			lowest = minf(lowest, value)
			highest = maxf(highest, value)
		_values[row].show_text("%s \u2026 %s" % [AgentFormat.plain(lowest), AgentFormat.plain(highest)])
		_bars[row].set_fill(lowest, highest, tensor.low, tensor.high)
	_flag(row, outside, ranges, tensor.low, tensor.high)


func reset() -> void:
	_signature = PackedStringArray()
	_rebuild(_signature)


func _row_names_of(state: RLAgentState) -> PackedStringArray:
	var names := state.observation_labels.slice(0, mini(state.observation_labels.size(), state.observation_raw.size()))
	for tensor in state.tensors:
		names.append(tensor.name if tensor.is_image else "%s [%s]" % [tensor.name, _size_text(tensor.shape)])
	return names


func _rebuild(names: PackedStringArray) -> void:
	if _grid == null:
		return
	for child in _grid.get_children():
		_grid.remove_child(child)
		child.free()
	_values.clear()
	_bars.clear()
	_captions.clear()
	_signature = names.duplicate()
	for caption in _signature:
		var label := Label.new()
		label.text = caption
		label.tooltip_text = caption
		label.mouse_filter = Control.MOUSE_FILTER_PASS
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_captions.append(label)
		_grid.add_child(label)
		var value := RLMonoLabel.new()
		_values.append(value)
		_grid.add_child(value)
		var bar := RLRangeBar.new()
		bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		_bars.append(bar)
		_grid.add_child(bar)


func _flag(row: int, outside: PackedStringArray, ranges: PackedStringArray, low: float, high: float) -> void:
	if _bars[row].is_out_of_range():
		_values[row].set_tone(RLTheme.warning(_values[row]))
		outside.append(_signature[row])
		ranges.append("%s … %s" % [AgentFormat.bound(low), AgentFormat.bound(high)])
	else:
		_values[row].clear_tone()


func _show_note(outside: PackedStringArray, ranges: PackedStringArray) -> void:
	var text := ""
	if outside.size() == 1:
		text = "%s is outside its declared range (%s)." % [outside[0], ranges[0]]
	elif outside.size() > 1:
		var listed := ", ".join(outside.slice(0, NAMES_IN_NOTE))
		var more := " and %d more" % (outside.size() - NAMES_IN_NOTE) if outside.size() > NAMES_IN_NOTE else ""
		text = "%d observations are outside their declared range: %s%s." % [outside.size(), listed, more]
	_note.visible = not text.is_empty()
	if _note.text != text:
		_note.text = text


func _style() -> void:
	var warning := RLTheme.warning(_note)
	if _note.get_theme_color(&"font_color") != warning:
		_note.add_theme_color_override(&"font_color", warning)


static func _size_text(shape: PackedInt32Array) -> String:
	return "×".join(Array(shape).map(str))
