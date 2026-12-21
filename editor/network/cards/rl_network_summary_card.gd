@tool
class_name RLNetworkSummaryCard
extends RLNetworkCard
## The network as a whole: its script, how its streams share weights, its weights (per stream when there are several),
## its memory, the observations it reads, the renames it lists and its hash.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const NetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const NetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")

enum Row { SCRIPT, SHARING, WEIGHTS, MEMORY, OBSERVATIONS, RENAMES, HASH }

const CAPTIONS := {
	Row.SCRIPT: "Script",
	Row.SHARING: "Sharing",
	Row.WEIGHTS: "Weights",
	Row.MEMORY: "Memory",
	Row.OBSERVATIONS: "Observations",
	Row.RENAMES: "Renames",
	Row.HASH: "Hash",
}
const ORDER: Array[Row] = [Row.SCRIPT, Row.SHARING, Row.WEIGHTS, Row.MEMORY, Row.OBSERVATIONS, Row.RENAMES, Row.HASH]
## The hash shows its first characters, in groups of HASH_GROUP.
const HASH_SHOWN := 12
const HASH_GROUP := 8
const DEFAULT_SCRIPT := "the algorithm's default"

var grid: ValueGrid


func title() -> String:
	return "Network"


func order() -> int:
	return 20


func is_relevant(selection: NetworkSelection) -> bool:
	return selection.document.has_nodes()


func build_body(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func show(selection: NetworkSelection) -> void:
	var document := selection.document
	_show_row(Row.SCRIPT, document.title if not document.title.is_empty() else DEFAULT_SCRIPT, document.script_path)
	_show_row(Row.SHARING, NetworkWords.sharing(document.sharing()))
	_show_row(Row.WEIGHTS, _weights_text(document))
	_show_row(Row.MEMORY, NetworkWords.memory(document))
	_show_row(Row.OBSERVATIONS, NetworkWords.observations(document))
	_show_row(Row.RENAMES, ", ".join(PackedStringArray(document.renames.map(func(r: RefCounted) -> String: return "%s → %s" % [r.from, r.to]))))
	_show_row(Row.HASH, _hash_text(document.network_hash) if not document.network_hash.is_empty() else "", document.network_hash)
	grid.arrange(ORDER, CAPTIONS)


## Shows `value` in `row`; an empty value removes the row.
func _show_row(row: Row, value: String, tooltip := "") -> void:
	if value.is_empty():
		grid.remove_row(CAPTIONS[row])
	else:
		grid.set_value(CAPTIONS[row], value, tooltip)


static func _weights_text(document: NetworkDocument) -> String:
	var text := NetworkWords.count(document.weights())
	if document.streams.size() > 1:
		var parts := PackedStringArray()
		for stream in document.streams:
			parts.append("%s %s" % [stream, NetworkWords.count(document.weights_in(stream))])
		text += NetworkWords.SEPARATOR + NetworkWords.SEPARATOR.join(parts)
	return text


## "3f9a1c07 e2b4…".
static func _hash_text(full: String) -> String:
	var shown := full.substr(0, HASH_SHOWN)
	return "%s %s…" % [shown.substr(0, HASH_GROUP), shown.substr(HASH_GROUP)]
