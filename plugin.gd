@tool
extends EditorPlugin
## GodotRL editor entry point. Written in GDScript so it also loads in the standard, non-.NET
## Godot editor, where trained models can still be imported and run.

const ModelImporter := preload("res://addons/godot_rl/editor/import/rl_model_importer.gd")

var _model_importer: EditorImportPlugin


func _enter_tree() -> void:
	_model_importer = ModelImporter.new()
	add_import_plugin(_model_importer)


func _exit_tree() -> void:
	if _model_importer != null:
		remove_import_plugin(_model_importer)
		_model_importer = null
