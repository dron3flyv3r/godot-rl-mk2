@tool
class_name RLSceneSetupAdvice
extends RLCheckAdvice
## The fixes for a scene that cannot run: no scene, no Academy, no agents, no .NET.


func codes() -> Array[StringName]:
	return [&"launch.no_scene", &"launch.no_academy", &"scene.no_agents", &"academy.needs_dotnet"]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		&"launch.no_scene":
			return "Open the scene to train, or pick one under Training scene in the Train menu."
		&"launch.no_academy":
			return "Add an RLAcademy node to the scene."
		&"scene.no_agents":
			return "Add agents that extend RLAgent (and give them an RLBehavior) to the scene, or check that they are not freed before the check starts."
	return "Training needs the .NET editor and a built project: build the C# solution and open the project in the .NET editor."
