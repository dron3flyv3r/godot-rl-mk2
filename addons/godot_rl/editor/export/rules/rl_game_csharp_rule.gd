@tool
class_name RLGameCsharpRule
extends RLExportRule
## Stops an export of a game that has C# code of its own, and leaves every C# file out. A script the preset excludes, or C#
## no scene can use, does not stop it.

const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
## Error: A C# script of the game cannot run without .NET.
## Fix: Write the script in GDScript, or add it to the preset's Exclude filter if the game does not need it.
const GAME_CSHARP := &"game_export.game_csharp"
const SUFFIXES: PackedStringArray = [".cs", ".cs.uid", ".csproj", ".sln", ".slnx"]


func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void:
	var stopping := Array(contents.csharp.game).filter(func(path: String) -> bool: return not contents.preset.excludes(path))
	if not stopping.is_empty():
		var users := ProjectDependencies.scan(contents.root)
		for path: String in stopping:
			report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, GAME_CSHARP, path, _message(users.users_of(path))))
	for path in contents.paths():
		if Array(SUFFIXES).any(path.ends_with):
			contents.remove(path)


func _message(users: PackedStringArray) -> String:
	var names := PackedStringArray(Array(users).map(func(user: String) -> String: return user.get_file()))
	return "C# of the game cannot run without .NET.%s" % (" Used by %s." % ", ".join(names) if not names.is_empty() else "")
