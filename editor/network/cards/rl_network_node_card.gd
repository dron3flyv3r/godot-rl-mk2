@tool
class_name RLNetworkNodeCard
extends RLNetworkCard
## The selected layer: what layer it is, its settings, what it reads and gives, its parameters, the line of the network
## script that made it (a link that opens it) and the modules it sits in.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const NetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")
const SourceText := preload("res://addons/godot_rl/editor/network/source_text.gd")

const LAYER := "Layer"
const INPUT := "Input"
const OUTPUT := "Output"
const PARAMETERS := "Parameters"
const STATE := "Memory"
const ADDED := "Added"
const DEFINED_AT := "Defined at"
const CODE := "Code"
const INSIDE := "Inside"

var grid: ValueGrid
var source_link: LinkButton
var _context: RLEditorContext
var _shown: NetworkNode


func title() -> String:
	return "Layer"


func heading() -> String:
	return _shown.path if _shown != null else title()


func order() -> int:
	return 10


func is_relevant(selection: NetworkSelection) -> bool:
	return selection.node != null


func build_body(context: RLEditorContext) -> Control:
	_context = context
	grid = ValueGrid.new()
	return grid


func show(selection: NetworkSelection) -> void:
	_shown = selection.node
	var node := selection.node
	var rows := PackedStringArray()
	_row(rows, LAYER, node.layer if not node.layer.is_empty() else node.op.capitalize(), node.summary)
	for key: String in node.settings:
		_row(rows, key.capitalize(), _setting_text(node.settings[key]))
	if not node.inputs.is_empty():
		_row(rows, INPUT, NetworkWords.inputs_of(node, selection.document))
	_row(rows, OUTPUT, NetworkWords.shape(node.shape))
	_row(rows, PARAMETERS, _parameters_text(node))
	if node.state_size > 0:
		_row(rows, STATE, "%s values kept between decisions" % NetworkWords.count(node.state_size))
	if node.is_added():
		_row(rows, ADDED, "by the plugin, for the algorithm" if node.part == NetworkNode.Part.HEAD else "by the plugin, input preprocessing")
	if node.has_source():
		rows.append(DEFINED_AT)
		_link(NetworkWords.source(node.source_file, node.source_line), node.source_file)
		var code := SourceText.line_of(node.source_file, node.source_line)
		if not code.is_empty():
			_row(rows, CODE, code)
	_row(rows, INSIDE, NetworkWords.inside(node, selection.modules, selection.document))
	_keep_only(rows)


func _row(rows: PackedStringArray, caption: String, value: String, tooltip := "") -> void:
	rows.append(caption)
	grid.set_value(caption, value, tooltip)


func _link(text: String, file: String) -> void:
	var link := grid.set_link(DEFINED_AT, text, file)
	if link != source_link:
		source_link = link
		source_link.pressed.connect(_open_source)


func _open_source() -> void:
	if _shown != null and _shown.has_source():
		_context.open_script(_shown.source_file, _shown.source_line)


## Removes the rows of the layer shown before that this one has not, and puts the rows in `rows`' order.
func _keep_only(rows: PackedStringArray) -> void:
	for caption in grid.captions():
		if not rows.has(caption):
			grid.remove_row(caption)
			if caption == DEFINED_AT:
				source_link = null
	var captions := {}
	for caption in rows:
		captions[caption] = caption
	grid.arrange(Array(rows), captions)


static func _parameters_text(node: NetworkNode) -> String:
	var text := NetworkWords.count(node.parameters)
	if node.weights.size() > 1:
		var parts := PackedStringArray()
		for parameter: String in node.weights:
			parts.append("%s %s" % [parameter, NetworkWords.count(node.weights[parameter])])
		text += NetworkWords.SEPARATOR + ", ".join(parts)
	return text


static func _setting_text(value: Variant) -> String:
	if value is String or value is StringName:
		return String(value).capitalize()
	if value is float and value == roundf(value):
		return str(int(value))
	return str(value)
