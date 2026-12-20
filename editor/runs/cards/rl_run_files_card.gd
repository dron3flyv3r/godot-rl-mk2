@tool
class_name RLRunFilesCard
extends RLRunGridCard
## The files a run kept: its folder, its metrics, its models and checkpoints, and a row for every other file or folder
## in it (what an extension writes there shows with no edit here), with a button that opens the folder.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

enum Row { FOLDER, METRICS, MODELS, CHECKPOINTS }

const CAPTIONS := {
	Row.FOLDER: "Folder",
	Row.METRICS: "Metrics",
	Row.MODELS: "Models",
	Row.CHECKPOINTS: "Checkpoints",
}
const ORDER: Array[Row] = [Row.FOLDER, Row.METRICS, Row.MODELS, Row.CHECKPOINTS]
const SHOW_FOLDER := "Show in file manager"
const NONE := "none"
const SEPARATOR := " · "
## Files beside a run's own that the editor makes (Godot's import and uid files), never listed.
const EDITOR_SUFFIXES: Array[String] = [".import", ".uid"]

## What shows a folder (the operating system's file manager); tests replace it.
var show_folder: Callable = _show_in_file_manager
var show_button: Button

var _context: RLEditorContext
var _shown: RunEntry


func title() -> String:
	return "Files"


func column() -> Column:
	return Column.RIGHT


func order() -> int:
	return 30


func build(context: RLEditorContext) -> Control:
	_context = context
	var column_box := VBoxContainer.new()
	column_box.add_child(super(context))
	show_button = Button.new()
	show_button.text = SHOW_FOLDER
	show_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	show_button.pressed.connect(func() -> void:
		if _shown != null:
			show_folder.call(ProjectSettings.globalize_path(_shown.run.path)))
	column_box.add_child(show_button)
	return column_box


func fill(entry: RunEntry) -> void:
	_shown = entry
	var run := entry.run
	grid.clear_rows()
	grid.set_value(CAPTIONS[Row.FOLDER], _context.runs.display_path(run), ProjectSettings.globalize_path(run.path))
	var metrics := run.metrics_path()
	set_or_remove(CAPTIONS[Row.METRICS], "%s%s%s" % [RunFolder.METRICS, SEPARATOR, RunText.size(_size_of(metrics))] if FileAccess.file_exists(metrics) else "")
	var models := run.models()
	var bytes := 0
	for model in models:
		bytes += _size_of(model.path)
	set_or_remove(CAPTIONS[Row.MODELS], "%s%s%s" % [_files_word(models.size()), SEPARATOR, RunText.size(bytes)] if not models.is_empty() else "")
	var checkpoints := run.checkpoints().size()
	grid.set_value(CAPTIONS[Row.CHECKPOINTS], str(checkpoints) if checkpoints > 0 else NONE)
	for name in other_files(run):
		var path := run.of(name)
		grid.set_value(name, _files_word(DirAccess.get_files_at(path).size()) if DirAccess.dir_exists_absolute(path) else RunText.size(_size_of(path)))
	grid.arrange(ORDER, CAPTIONS)


## The names of the files and folders in the run's folder that are not its run.json, metrics, models or checkpoints.
static func other_files(run: RunFolder) -> PackedStringArray:
	var known := PackedStringArray([RunFolder.RUN_JSON, RunFolder.METRICS, RunFolder.CHECKPOINTS])
	for model in run.models():
		known.append(model.path.get_file())
	var found := PackedStringArray()
	if not DirAccess.dir_exists_absolute(run.path):
		return found
	var names := DirAccess.get_files_at(run.path)
	names.append_array(DirAccess.get_directories_at(run.path))
	for name in names:
		if not known.has(name) and not name.begins_with(".") and not EDITOR_SUFFIXES.any(func(suffix: String) -> bool: return name.ends_with(suffix)):
			found.append(name)
	return found


static func _size_of(path: String) -> int:
	var file := FileAccess.open(path, FileAccess.READ)
	return file.get_length() if file != null else 0


static func _files_word(count: int) -> String:
	return "1 file" if count == 1 else "%d files" % count


func _show_in_file_manager(folder: String) -> void:
	OS.shell_show_in_file_manager(folder, true)
