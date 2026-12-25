@tool
extends EditorPlugin
## GodotRL editor entry point. Written in GDScript so it also loads in the standard, non-.NET Godot editor, where
## trained models can still be imported and run. It sets up the hosts (the GodotRL main screen after Asset Store, the
## Agent dock beside the Inspector, the run bar in the editor's toolbar, the Inspector sections, the Tools menu
## actions) and the debugger link; every view in them is found by its class (editor/shell/view_catalog.gd), so
## nothing here lists views. The main screen is a main-screen EditorDock: Godot 4.8 leaks the dock it wraps a
## _has_main_screen() plugin in.

const ModelImporter := preload("res://addons/godot_rl/editor/import/rl_model_importer.gd")
const RLDebuggerPlugin := preload("res://addons/godot_rl/editor/common/rl_debugger_plugin.gd")
const RLEditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")
const RLScreen := preload("res://addons/godot_rl/editor/shell/screen.gd")
const AgentDock := preload("res://addons/godot_rl/editor/shell/agent_dock.gd")
const RLRunBar := preload("res://addons/godot_rl/editor/shell/run_bar.gd")
const RLInspectorHost := preload("res://addons/godot_rl/editor/shell/inspector_host.gd")
const RLInspectorPlugin := preload("res://addons/godot_rl/editor/shell/inspector_plugin.gd")
const RLSceneUpgrader := preload("res://addons/godot_rl/editor/upgrades/scene_upgrader.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

const PLUGIN_NAME := "GodotRL"
const ACTION_PREFIX := "GodotRL: "
const ICON := &"GraphEdit"

var _model_importer: EditorImportPlugin
var _context: RLEditorContext
var _port: RLEditorInterfacePort
var _upgrader: RLSceneUpgrader
var _debugger: RLDebuggerPlugin
var _screen: RLScreen
var _screen_dock: EditorDock
var _dock: EditorDock
var _run_bar: RLRunBar
var _inspector: RLInspectorPlugin
var _actions: Array[RLEditorAction] = []


func _enter_tree() -> void:
	_model_importer = ModelImporter.new()
	add_import_plugin(_model_importer)
	var hub := RLEditorHub.new()
	add_child(hub)
	_port = RLEditorInterfacePort.new()
	scene_changed.connect(func(_root: Node) -> void: _port.edited_scene_changed.emit())
	_upgrader = RLSceneUpgrader.new(_port)
	_context = RLEditorContext.new(hub, null, _port)
	_context.page_requested.connect(func(_page: Script) -> void: _show_screen())
	_debugger = RLDebuggerPlugin.new()
	_debugger.session_started.connect(hub.attach)
	add_debugger_plugin(_debugger)
	_screen = RLScreen.new(_context)
	_screen.visibility_changed.connect(func() -> void: _screen.set_active(_screen.is_visible_in_tree()))
	_screen_dock = _make_dock(PLUGIN_NAME, &"GodotRLScreen", EditorDock.DOCK_SLOT_MAIN_SCREEN, _screen)
	_screen_dock.available_layouts = EditorDock.DOCK_LAYOUT_MAIN_SCREEN
	_screen_dock.closable = false
	add_dock(_screen_dock)
	_dock = _make_dock("Agent", &"GodotRLAgent", EditorDock.DOCK_SLOT_RIGHT_UL, AgentDock.new(_context))
	add_dock(_dock)
	_show_inspector.call_deferred()
	_run_bar = RLRunBar.new(_context)
	add_control_to_container(CONTAINER_TOOLBAR, _run_bar)
	_inspector = RLInspectorPlugin.new(RLInspectorHost.new(_context))
	add_inspector_plugin(_inspector)
	for view in ViewCatalog.create(RLEditorAction, _context):
		var action: RLEditorAction = view
		_actions.append(action)
		add_tool_menu_item(ACTION_PREFIX + action.title(), action.activate.bind(_context))


func _exit_tree() -> void:
	_context.close_dialogs()
	for action in _actions:
		remove_tool_menu_item(ACTION_PREFIX + action.title())
	_actions.clear()
	remove_dock(_screen_dock)
	_screen_dock.free()
	remove_inspector_plugin(_inspector)
	remove_control_from_container(CONTAINER_TOOLBAR, _run_bar)
	_run_bar.free()
	remove_dock(_dock)
	_dock.free()
	remove_debugger_plugin(_debugger)
	remove_import_plugin(_model_importer)
	_model_importer = null


func _make_dock(title: String, layout_key: StringName, slot: EditorDock.DockSlot, content: Control) -> EditorDock:
	var dock := EditorDock.new()
	dock.title = title
	dock.layout_key = layout_key
	dock.default_slot = slot
	dock.icon_name = ICON
	dock.add_child(content)
	return dock


func _show_screen() -> void:
	_screen_dock.make_visible()
	EditorInterface.set_main_screen_editor(PLUGIN_NAME)


## Adding a dock brings it to the front of its slot; the Inspector stays in front.
func _show_inspector() -> void:
	var node: Node = EditorInterface.get_inspector()
	while node != null and not node is EditorDock:
		node = node.get_parent()
	if node != null:
		(node as EditorDock).make_visible()


## Before the project runs: each action's check (the generate action warns when generated files are stale).
func _build() -> bool:
	for action in _actions:
		action.before_run()
	return true
