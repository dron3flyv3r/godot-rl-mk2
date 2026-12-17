@tool
class_name RLSceneSetupAdvice
extends RLCheckAdvice
## The fixes for a scene that cannot run: no scene, no Academy, no agents, no .NET.

const LaunchCodes := preload("res://addons/godot_rl/runtime/launch/launch_codes.gd")
const SceneCheck := preload("res://addons/godot_rl/runtime/debug/scene_check.gd")


func codes() -> Array[StringName]:
	return [LaunchCodes.NO_SCENE, LaunchCodes.NO_ACADEMY, SceneCheck.NO_AGENTS, RLAcademy.NEEDS_DOTNET]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		LaunchCodes.NO_SCENE:
			return "Open the scene to train, or pick one under Training scene in the Train menu."
		LaunchCodes.NO_ACADEMY:
			return "Add an RLAcademy node to the scene."
		SceneCheck.NO_AGENTS:
			return "Add agents that extend RLAgent (and give them an RLBehavior) to the scene, or check that they are not freed before the check starts."
		RLAcademy.NEEDS_DOTNET:
			return "Training needs the .NET editor and a built project: build the C# solution and open the project in the .NET editor."
	return ""
