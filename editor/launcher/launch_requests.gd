@tool
extends RefCounted
## The launch requests the Train menu makes: each built from the request factories (train, resume, play, preflight) and
## given what every editor launch shares, the runs folder the Runs page reads, so a run that is started shows up there.
## Preloaded, no class_name.


static func train(context: RLEditorContext, scene: String) -> RLLaunchRequest:
	return _shared(RLLaunchRequest.train(scene), context)


static func resume(context: RLEditorContext, scene: String, run_folder: String) -> RLLaunchRequest:
	return _shared(RLLaunchRequest.resume(scene, run_folder), context)


static func play(context: RLEditorContext, scene: String) -> RLLaunchRequest:
	return _shared(RLLaunchRequest.play(scene), context)


static func preflight(context: RLEditorContext, scene: String) -> RLLaunchRequest:
	return _shared(RLLaunchRequest.preflight(scene), context)


static func _shared(request: RLLaunchRequest, context: RLEditorContext) -> RLLaunchRequest:
	request.runs_folder = ProjectSettings.globalize_path(context.runs.root)
	return request
