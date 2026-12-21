@tool
class_name RLNetworkNodeCard
extends RLNetworkCard
## The selected layer: what layer it is, its settings, what it reads and gives, its parameters, the line of the network
## script that made it (a link that opens it) and the modules it sits in.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const NetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")
const SourceText := preload("res://addons/godot_rl/editor/network/source_text.gd")

## The rows every layer may have; its settings come between LAYER and INPUT, each captioned by its name.
enum Row { LAYER, INPUT, OUTPUT, PARAMETERS, STATE, ADDED, DEFINED_AT, CODE, INSIDE }

const CAPTIONS := {
	Row.LAYER: "Layer",
	Row.INPUT: "Input",
	Row.OUTPUT: "Output",
	Row.PARAMETERS: "Parameters",
	Row.STATE: "Memory",
	Row.ADDED: "Added",
	Row.DEFINED_AT: "Defined at",
	Row.CODE: "Code",
	Row.INSIDE: "Inside",
}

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
	var shown := PackedStringArray()
	_row(shown, Row.LAYER, node.layer if not node.layer.is_empty() else node.op.capitalize(), node.summary)
	for key: String in node.settings:
		_shown_value(shown, key.capitalize(), _setting_text(node.settings[key]))
	if not node.inputs.is_empty():
		_row(shown, Row.INPUT, NetworkWords.inputs_of(node, selection.document))
	_row(shown, Row.OUTPUT, NetworkWords.shape(node.shape))
	_row(shown, Row.PARAMETERS, NetworkWords.parameters_of(node))
	if node.state_size > 0:
		_row(shown, Row.STATE, "%s values kept between decisions" % NetworkWords.count(node.state_size))
	if node.is_added():
		_row(shown, Row.ADDED, "by the plugin, for the algorithm" if node.part == NetworkNode.Part.HEAD else "by the plugin, input preprocessing")
	if node.has_source():
		shown.append(CAPTIONS[Row.DEFINED_AT])
		_link(NetworkWords.source(node.source_file, node.source_line), node.source_file)
		var code := SourceText.line_of(node.source_file, node.source_line)
		if not code.is_empty():
			_row(shown, Row.CODE, code)
	_row(shown, Row.INSIDE, NetworkWords.inside(node, selection.modules, selection.document))
	if not shown.has(CAPTIONS[Row.DEFINED_AT]):
		source_link = null
	grid.keep_only(shown)


func _row(shown: PackedStringArray, row: Row, value: String, tooltip := "") -> void:
	_shown_value(shown, CAPTIONS[row], value, tooltip)


func _shown_value(shown: PackedStringArray, caption: String, value: String, tooltip := "") -> void:
	shown.append(caption)
	grid.set_value(caption, value, tooltip)


func _link(text: String, file: String) -> void:
	var link := grid.set_link(CAPTIONS[Row.DEFINED_AT], text, file)
	if link != source_link:
		source_link = link
		source_link.pressed.connect(_open_source)


func _open_source() -> void:
	if _shown != null and _shown.has_source():
		_context.open_script(_shown.source_file, _shown.source_line)


static func _setting_text(value: Variant) -> String:
	if value is String or value is StringName:
		return String(value).capitalize()
	if value is float and value == roundf(value):
		return str(int(value))
	return str(value)
