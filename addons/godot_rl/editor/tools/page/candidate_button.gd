@tool
extends OptionButton
## A drop-down of candidates (RLToolCandidate), told apart by their keys, with "None" first where nothing may be chosen. The items are
## made again only when the candidates changed. Preloaded, no class_name.

const RLToolCandidate := preload("res://addons/godot_rl/editor/tools/tool_candidate.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The user picked the candidate with this key; null for none.
signal picked(key: Variant)

const NONE := "None"
const WIDTH_EM := 12.0

var _offers_none: bool
var _help: String
## The keys and labels listed now.
var _listed: Array[PackedStringArray] = []


func _init(offers_none := false, help := "") -> void:
	_offers_none = offers_none
	_help = help
	fit_to_longest_item = false
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	item_selected.connect(_on_selected)


func show_candidates(candidates: Array[RLToolCandidate], key: Variant) -> void:
	var next: Array[PackedStringArray] = []
	for candidate in candidates:
		next.append(PackedStringArray([candidate.key, candidate.label]))
	if next != _listed or item_count == 0:
		_list(next)
	var index := -1
	for i in item_count:
		if get_item_metadata(i) == key:
			index = i
	if selected != index:
		select(index)
	_update_tooltip()


func _list(next: Array[PackedStringArray]) -> void:
	_listed = next
	clear()
	if _offers_none:
		add_item(NONE)
	for candidate in next:
		add_item(candidate[1])
		set_item_metadata(item_count - 1, candidate[0])


func _on_selected(index: int) -> void:
	_update_tooltip()
	picked.emit(get_item_metadata(index))


## A long label is cut short, so the tooltip has it whole.
func _update_tooltip() -> void:
	tooltip_text = "\n".join([text, _help].filter(func(line: String) -> bool: return not line.is_empty()))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size.x = RLTheme.font_size(self) * WIDTH_EM
