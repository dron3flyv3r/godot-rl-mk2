@tool
extends VBoxContainer
## The chosen model on the Models page: the model header over a TabBar and the chosen tab's content. Every RLModelTab
## found is built once and hosted by a ViewTabs (relevance, the tab the user picked, shown/hidden, focus); the tabs are
## handed the model when another is chosen. A page without models says so, and a model whose file cannot be read shows
## why instead of its tabs. Preloaded, no class_name.

const RLModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const RLModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const RLModelHeaderBar := preload("res://addons/godot_rl/editor/models/model_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLViewTabs := preload("res://addons/godot_rl/editor/ui/view_tabs.gd")

const NOTHING_SELECTED := "No models yet. Train a behavior, or put a run's model in the project with Use Model… on the run."

var header: RLModelHeaderBar
var empty_label := Label.new()
var problem_label := Label.new()
var tab_bar := TabBar.new()
var tabs: RLViewTabs

var _body := VBoxContainer.new()


func _init(context: RLEditorContext) -> void:
	header = RLModelHeaderBar.new(context)
	add_child(header)
	empty_label.text = NOTHING_SELECTED
	empty_label.size_flags_vertical = Control.SIZE_EXPAND_FILL
	empty_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	empty_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(empty_label)
	problem_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(problem_label)
	add_child(tab_bar)
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_body)
	tabs = RLViewTabs.with_tab_bar(tab_bar)
	for view in ViewCatalog.create(RLModelTab, context):
		var content := (view as RLModelTab).build(context)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		_body.add_child(content)
		tabs.add(view as RLTabView, [content])
	show_model(null, null, [])


## Shows `entry` (null: none) with its `details` (null: its file could not be read; `problems` say why).
func show_model(entry: RLModelEntry, details: RLModelDetails, problems: Array[RLDiagnostic]) -> void:
	header.show_model(entry, details)
	empty_label.visible = entry == null
	problem_label.visible = entry != null and details == null
	problem_label.text = "\n".join(problems.map(func(p: RLDiagnostic) -> String: return p.format())) if details == null else ""
	tabs.set_subject(details)
	tab_bar.visible = tabs.has_listed()
	_body.visible = tab_bar.visible


## The page came on screen (true) or left it: the tab on screen is told so.
func set_active(active: bool) -> void:
	tabs.set_active(active)


## Shows the tab of script `tab` (null: the one on screen) and has it bring `target` forward (null: nothing).
func open(tab: Script, target: Variant = null) -> void:
	tabs.open(tab, target)
