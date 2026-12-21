@tool
class_name RLNetworkSummaryCard
extends RLNetworkCard
## The network as a whole: its script, how its streams share weights, its weights (per stream when there are several),
## its memory, the observations it reads, the renames it lists and its hash.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const NetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const NetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")

const SCRIPT := "Script"
const SHARING := "Sharing"
const WEIGHTS := "Weights"
const MEMORY := "Memory"
const OBSERVATIONS := "Observations"
const RENAMES := "Renames"
const HASH := "Hash"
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
	grid.set_value(SCRIPT, document.title if not document.title.is_empty() else DEFAULT_SCRIPT, document.script_path)
	grid.set_value(SHARING, NetworkWords.sharing(document.sharing()))
	grid.set_value(WEIGHTS, _weights_text(document))
	grid.set_value(MEMORY, NetworkWords.memory(document))
	grid.set_value(OBSERVATIONS, NetworkWords.observations(document))
	if document.renames.is_empty():
		grid.remove_row(RENAMES)
	else:
		grid.set_value(RENAMES, ", ".join(PackedStringArray(document.renames.map(func(r: RefCounted) -> String: return "%s → %s" % [r.from, r.to]))))
	if document.network_hash.is_empty():
		grid.remove_row(HASH)
	else:
		grid.set_value(HASH, _hash_text(document.network_hash), document.network_hash)
	grid.arrange([SCRIPT, SHARING, WEIGHTS, MEMORY, OBSERVATIONS, RENAMES, HASH],
			{SCRIPT: SCRIPT, SHARING: SHARING, WEIGHTS: WEIGHTS, MEMORY: MEMORY, OBSERVATIONS: OBSERVATIONS, RENAMES: RENAMES, HASH: HASH})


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
