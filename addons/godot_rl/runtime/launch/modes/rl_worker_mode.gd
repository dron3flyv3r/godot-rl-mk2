@tool
# docs: internal
class_name RLWorkerMode
extends RLLaunchMode
## A worker of a multi-process run: the learner starts it headless. It builds sessions and runs the scene like a training
## launch, but writes no run (the learner owns every file), and its Academy joins the learner named by the request's
## worker arguments. Never started from a menu.


## The mode's id. The learner writes a worker's request with RLLaunchRequest.worker_args(), so no C# copy of it exists.
class RLIds:
	const WORKER := &"worker"


func id() -> StringName:
	return RLIds.WORKER


func label() -> String:
	return "Worker"
