@tool
extends RefCounted
## What the run bar's status chip says for the launcher's state: idle says nothing, a scene check or a training run says
## what runs and how far it got, a finished run its best reward and whether a model was saved, a problem why it stopped.
## A line is a head (what runs: "reach_discrete", or "Paused · reach_discrete") and its figures (how far: "lesson 2/4 ·
## 4.2k sps · 41 %"), so the chip can shorten the head and keep every figure. A training run's head is its behavior alone,
## since the chip's icon and fill already say it trains. tooltip() holds the whole story, in words ("Training ·
## reach_discrete", "model saved"). Preloaded, no class_name.

const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")

const SEPARATOR := " · "
## A problem longer than this is cut in the chip (the tooltip keeps it all).
const PROBLEM_CHARS := 48
const STARTING := "Starting"
const MODEL_SAVED := "model saved"
const CALIBRATING := "Calibrating"
const PLAYING := "Playing"


## The whole line: the head, then the figures.
static func text(launcher: RLLauncherStatus) -> String:
	return _joined(head(launcher), figures(launcher))


## What runs, or how it ended.
static func head(launcher: RLLauncherStatus) -> String:
	match launcher.state:
		RLLauncherStatus.RLLauncherState.CHECKING:
			return _joined("Checking scene", _scene_of(launcher))
		RLLauncherStatus.RLLauncherState.TRAINING:
			return _training_head(launcher)
		RLLauncherStatus.RLLauncherState.PLAYING:
			return _joined(launcher.request.mode.label() if launcher.request != null else PLAYING, _scene_of(launcher))
		RLLauncherStatus.RLLauncherState.FINISHED:
			return _finished(launcher)
		RLLauncherStatus.RLLauncherState.PROBLEM:
			return _problem(launcher)
	return ""


## How far a training run got (lesson, the last evaluation's reward once it evaluated: "eval 1.84", steps per second while
## it is not paused, share done, its workers: "6 workers", "5/6 workers" while one restarts); while it calibrates, the
## trial it is on ("5 / 7"); empty in the other states.
static func figures(launcher: RLLauncherStatus) -> String:
	if launcher.state != RLLauncherStatus.RLLauncherState.TRAINING or _sessions(launcher).is_empty():
		return ""
	var first: RLSessionStatus = _sessions(launcher)[0]
	var workers: RLRunWorkers = first.section(RLRunWorkers)
	if workers.calibrating:
		return WorkerWords.chip(workers)
	var progress: RLRunProgress = first.section(RLRunProgress)
	var parts := PackedStringArray()
	if progress.lessons > 1 and progress.lesson != null:
		parts.append("lesson %d/%d" % [int(progress.lesson) + 1, progress.lessons])
	if progress.evaluation_reward != null:
		parts.append("eval %s" % ChartMath.value_label(float(progress.evaluation_reward)))
	if progress.steps_per_second != null and not launcher.paused:
		parts.append("%s sps" % ChartMath.steps_label(float(progress.steps_per_second)))
	if progress.fraction_done() != null:
		parts.append(LiveText.percent(progress))
	if not WorkerWords.chip(workers).is_empty():
		parts.append(WorkerWords.chip(workers))
	return SEPARATOR.join(parts)


## The chip's whole line in words first (the chip itself may end its head in an ellipsis), then the launch and what went
## wrong.
static func tooltip(launcher: RLLauncherStatus) -> String:
	var lines := PackedStringArray()
	var line := _joined(_spelled_out_head(launcher), figures(launcher))
	if not line.is_empty():
		lines.append(line)
	if launcher.request != null:
		lines.append("%s: %s" % [launcher.request.mode.label(), launcher.request.scene])
	elif launcher.hello != null and not launcher.hello.scene.is_empty():
		lines.append("Played from the editor: %s" % launcher.hello.scene)
	for session in launcher.status.sessions if launcher.status != null else []:
		lines.append("Behavior: %s" % session.behavior)
	for problem in launcher.problems:
		lines.append(problem.format())
	if launcher.is_launch_problem():
		lines.append("Click to see what happened.")
	elif launcher.state == RLLauncherStatus.RLLauncherState.FINISHED or launcher.state == RLLauncherStatus.RLLauncherState.PROBLEM:
		lines.append("Click to open the GodotRL screen.")
	elif launcher.is_busy():
		lines.append("Click to open the GodotRL screen. " + ("Stop ends the run and saves it." if _saves(launcher) else "Stop ends the game."))
	return "\n".join(lines)


## The launched scene, or for a game the editor plays the main scene its hello names; empty when neither is known.
static func _scene_of(launcher: RLLauncherStatus) -> String:
	if launcher.request != null:
		return LaunchLabels.scene_name(launcher.request.scene)
	return LaunchLabels.scene_name(launcher.hello.scene) if launcher.hello != null else ""


static func _joined(head_: String, detail: String) -> String:
	return head_ if detail.is_empty() else head_ + SEPARATOR + detail


static func _sessions(launcher: RLLauncherStatus) -> Array:
	return launcher.status.sessions if launcher.status != null else []


## The head with every word the chip leaves to its icon: "Training · reach_discrete", "Finished · best 1.31 · model saved".
static func _spelled_out_head(launcher: RLLauncherStatus) -> String:
	match launcher.state:
		RLLauncherStatus.RLLauncherState.TRAINING:
			if not _sessions(launcher).is_empty() and _is_calibrating(launcher):
				return _joined(CALIBRATING, _behaviors(launcher))
			return _joined(ActiveWords.of(launcher.paused), _behaviors(launcher))
		RLLauncherStatus.RLLauncherState.FINISHED:
			return _joined(_finished(launcher), MODEL_SAVED if _saved_a_model(launcher) else "")
	return head(launcher)


## The behavior that trains ("reach_discrete +1" with others); "Paused · " before it while the game is paused;
## "Calibrating · " before it while the workers' layout is measured.
static func _training_head(launcher: RLLauncherStatus) -> String:
	if _sessions(launcher).is_empty():
		return STARTING
	if _is_calibrating(launcher):
		return _joined(CALIBRATING, _behaviors(launcher))
	return _joined(ActiveWords.PAUSED, _behaviors(launcher)) if launcher.paused else _behaviors(launcher)


## Whether stopping writes the models: a play or a recording has none.
static func _saves(launcher: RLLauncherStatus) -> bool:
	return launcher.request == null or launcher.request.mode.builds_sessions()


static func _is_calibrating(launcher: RLLauncherStatus) -> bool:
	return (_sessions(launcher)[0] as RLSessionStatus).section(RLRunWorkers).calibrating


static func _behaviors(launcher: RLLauncherStatus) -> String:
	var sessions := _sessions(launcher)
	if sessions.is_empty():
		return STARTING.to_lower()
	var first: RLSessionStatus = sessions[0]
	return first.behavior if sessions.size() == 1 else "%s +%d" % [first.behavior, sessions.size() - 1]


static func _saved_a_model(launcher: RLLauncherStatus) -> bool:
	return launcher.request != null and launcher.request.mode.writes_run() and not launcher.request.mode.is_check()


static func _finished(launcher: RLLauncherStatus) -> String:
	if launcher.request != null and launcher.request.mode.is_check():
		return "Scene check passed" + _warnings(launcher)
	var parts := PackedStringArray([FinishWords.of_launch(launcher)])
	var best: Variant = _best_reward(launcher)
	if best != null:
		parts.append("best %s" % ChartMath.value_label(float(best)))
	return SEPARATOR.join(parts)


static func _warnings(launcher: RLLauncherStatus) -> String:
	if launcher.check == null or launcher.check.warning_count() == 0:
		return ""
	var count := launcher.check.warning_count()
	return SEPARATOR + "%d warning%s" % [count, "" if count == 1 else "s"]


static func _best_reward(launcher: RLLauncherStatus) -> Variant:
	var best: Variant = null
	if launcher.status == null:
		return best
	for session in launcher.status.sessions:
		var reward: Variant = (session.section(RLRunProgress) as RLRunProgress).best_reward
		if reward != null and (best == null or float(reward) > float(best)):
			best = reward
	return best


static func _problem(launcher: RLLauncherStatus) -> String:
	if launcher.request != null and launcher.request.mode.is_check() and launcher.check != null:
		var count := launcher.check.error_count()
		return "Scene check found %d problem%s" % [count, "" if count == 1 else "s"]
	var first := launcher.problems[0].message if not launcher.problems.is_empty() else "see Output"
	if first.length() > PROBLEM_CHARS:
		first = first.left(PROBLEM_CHARS - 1).strip_edges() + "…"
	return "Stopped: %s" % first
