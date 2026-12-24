@tool
extends RefCounted
## How the editor words a multi-process run: a worker's state and figures, the layout line, where the layout came from, the
## round, the floor note, and the run bar's chip ("6 workers", "5/6 workers", "5 / 7" while calibrating). Every sentence of
## the Workers section and the chip is made here, from an RLRunWorkers (and the run's RLRunUpdateSize), so both say the same
## thing. Preloaded, no class_name.

const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

const NONE := "—"
const SEPARATOR := " · "
const SECONDS_PER_MINUTE := 60
const SECONDS_PER_DAY := 86400

const PHASE_LABELS := {
	RLRunWorkers.Phase.STARTING: "Starting",
	RLRunWorkers.Phase.COLLECTING: "Collecting",
	RLRunWorkers.Phase.WAITING: "Sent · waiting",
	RLRunWorkers.Phase.STREAMING: "Streaming",
	RLRunWorkers.Phase.EVALUATING: "Evaluating",
	RLRunWorkers.Phase.RESTARTING: "Restarting",
	RLRunWorkers.Phase.GAVE_UP: "Gave up",
	RLRunWorkers.Phase.STOPPED: "Stopped",
}
## The phases in which a worker plays and reports a speed.
const PLAYING: Array[RLRunWorkers.Phase] = [RLRunWorkers.Phase.COLLECTING, RLRunWorkers.Phase.STREAMING,
		RLRunWorkers.Phase.EVALUATING]
## The phases in which a worker has no policy version to show.
const WITHOUT_POLICY: Array[RLRunWorkers.Phase] = [RLRunWorkers.Phase.STARTING, RLRunWorkers.Phase.RESTARTING,
		RLRunWorkers.Phase.GAVE_UP, RLRunWorkers.Phase.STOPPED]
## The phases in which a worker is out of the run.
const OUT: Array[RLRunWorkers.Phase] = [RLRunWorkers.Phase.RESTARTING, RLRunWorkers.Phase.GAVE_UP,
		RLRunWorkers.Phase.STOPPED]


## "Collecting", "Sent · waiting", "Waiting for v48" while the learner updates to the next version.
static func phase(worker: RLRunWorkers.RLWorker, workers: RLRunWorkers) -> String:
	if awaits_update(worker, workers):
		return "Waiting for v%d" % (workers.version + 1)
	return PHASE_LABELS[worker.phase]


## Whether the worker waits for the version the learner is updating to.
static func awaits_update(worker: RLRunWorkers.RLWorker, workers: RLRunWorkers) -> bool:
	return workers.updating and worker.phase == RLRunWorkers.Phase.WAITING


## "3.6k" while the worker plays, else a dash.
static func steps_per_second(worker: RLRunWorkers.RLWorker) -> String:
	if not PLAYING.has(worker.phase):
		return NONE
	return rate(worker.steps_per_second)


## A speed in steps per second: "3.6k".
static func rate(value: float) -> String:
	return ChartMath.steps_label(value)


## "16", the copies a worker runs; a dash when the run did not say.
static func copies(worker: RLRunWorkers.RLWorker) -> String:
	return str(worker.copies) if worker.copies > 0 else NONE


## "v46", "v46 → v47" while it waits for the learner's update to v47, or a dash while the worker has none.
static func policy(worker: RLRunWorkers.RLWorker, workers: RLRunWorkers) -> String:
	if WITHOUT_POLICY.has(worker.phase):
		return NONE
	if awaits_update(worker, workers):
		return "v%d → v%d" % [worker.version, workers.version + 1]
	return "v%d" % worker.version


## "0", "1", and "1 of 3" while the worker restarts.
static func restarts(worker: RLRunWorkers.RLWorker) -> String:
	if worker.phase == RLRunWorkers.Phase.RESTARTING:
		return "%d of %d" % [worker.restarts, worker.max_restarts]
	return str(worker.restarts)


## The workers still in the run (not restarting, not given up).
static func running_count(workers: RLRunWorkers) -> int:
	var count := 0
	for row in workers.rows:
		if not OUT.has(row.phase):
			count += 1
	return count


## How many workers the layout has: its count, else the rows reported.
static func total_count(workers: RLRunWorkers) -> int:
	return int(workers.workers) if workers.workers != null else workers.rows.size()


## The workers that gave up, in id order.
static func gave_up(workers: RLRunWorkers) -> Array[RLRunWorkers.RLWorker]:
	var found: Array[RLRunWorkers.RLWorker] = []
	for row in workers.rows:
		if row.phase == RLRunWorkers.Phase.GAVE_UP:
			found.append(row)
	return found


static func is_restarting(workers: RLRunWorkers) -> bool:
	return workers.rows.any(func(row: RLRunWorkers.RLWorker) -> bool: return row.phase == RLRunWorkers.Phase.RESTARTING)


## "6 workers × 16 copies · 96 agents", "5 of 6 workers · 80 agents" once one gave up, "1 worker × 8 copies"; empty before
## the layout is known.
static func layout(workers: RLRunWorkers) -> String:
	if workers.workers == null:
		return ""
	var total := int(workers.workers)
	var left := total - gave_up(workers).size()
	var agents := workers.agents
	if left < total:
		agents = int(workers.agents * float(left) / float(total)) if total > 0 else 0
		return "%d of %s · %d agents" % [left, _workers_word(total), agents]
	var text := "%s × %d copies" % [_workers_word(total), int(workers.copies)] if workers.copies != null else _workers_word(total)
	return text + (SEPARATOR + "%d agents" % agents if agents > 0 else "")


## "Auto · calibrated today 14:02 · synchronous", "Fixed · synchronous", "Auto · streaming · max lag 4 versions", and
## "Partly auto · calibrated …" when one number was set by hand.
static func origin(workers: RLRunWorkers, now_unix := Time.get_unix_time_from_system()) -> String:
	var parts := PackedStringArray()
	if workers.origin != RLRunWorkers.Origin.FIXED:
		parts.append("Auto" if workers.origin == RLRunWorkers.Origin.AUTO else "Partly auto")
		if workers.calibrated_at != null:
			parts.append("calibrated " + calibrated(int(workers.calibrated_at), now_unix))
	else:
		parts.append("Fixed")
	if workers.sync == RLRunWorkers.Sync.STREAMED:
		parts.append("streaming")
		parts.append("max lag %d version%s" % [workers.max_lag, "" if workers.max_lag == 1 else "s"])
	else:
		parts.append("synchronous")
	return SEPARATOR.join(parts)


## "today 14:02" or "2026-12-17 09:30": a unix time as the user's local clock reads it.
static func calibrated(at_unix: int, now_unix: float) -> String:
	var offset := int(Time.get_time_zone_from_system()["bias"]) * SECONDS_PER_MINUTE
	var local := Time.get_datetime_string_from_unix_time(at_unix + offset, true)
	var same_day := floori(float(at_unix + offset) / SECONDS_PER_DAY) == floori((now_unix + offset) / SECONDS_PER_DAY)
	return "today " + local.substr(11, 5) if same_day else local.left(16)


## The line under the table: the round and who is in, or the learner's state while it updates, or the stream's version.
static func round_line(workers: RLRunWorkers) -> String:
	if workers.updating:
		var text := "Updating to v%d" % (workers.version + 1)
		if workers.update_seconds != null:
			text += SEPARATOR + RunText.duration(float(workers.update_seconds))
		return text + (SEPARATOR + "preview paused" if workers.preview_paused else "")
	if workers.sync == RLRunWorkers.Sync.STREAMED:
		var text := "Learner at v%d." % workers.version
		if workers.dropped > 0:
			text += " %d fragments dropped so far (older than %d versions)." % [workers.dropped, workers.max_lag]
		return text
	return "Round %d: %d of %d fragments in%s" % [workers.round_number, workers.fragments_in, workers.fragments_expected,
			SEPARATOR + "learner idle" if not workers.updating else ""]


## "Calibrating · trial 5 of 7".
static func calibrating(workers: RLRunWorkers) -> String:
	return "Calibrating%strial %d of %d" % [SEPARATOR, workers.trial, workers.trials]


## "6 × 16", the layout of a trial.
static func trial_layout(workers: int, copies_per_worker: int) -> String:
	return "%d × %d" % [workers, copies_per_worker]


## "4.1×".
static func speedup(value: float) -> String:
	return "%.1f×" % value


## Why Auto stopped short, or empty when it did not: the layout it stopped at, the most agents the floor allows, the
## layout above it in speed ("Auto stopped at 8 × 4. … 16 × 4 would run 1.1× faster.").
static func floor_note(workers: RLRunWorkers, size: RLRunUpdateSize) -> String:
	if workers.capped_at == null:
		return ""
	var stopped_at := trial_layout(int(workers.capped_at), int(workers.copies)) if workers.copies != null \
			else _workers_word(int(workers.capped_at))
	var text := "Auto stopped at %s. More agents would make each update bigger than Steps per update" % stopped_at
	if size.steps_per_update != null and size.floor_steps > 0:
		text += ": %s ÷ floor %d = %d agents at most" % [RunText.count(int(size.steps_per_update)), size.floor_steps,
				floori(float(size.steps_per_update) / float(size.floor_steps))]
	text += "."
	if workers.uncapped_speedup != null and workers.speedup != null and float(workers.speedup) > 0.0:
		var faster := float(workers.uncapped_speedup) / float(workers.speedup)
		if workers.next_workers != null and workers.next_copies != null:
			text += " %s would run %.1f× faster." % [trial_layout(int(workers.next_workers), int(workers.next_copies)), faster]
		else:
			text += " The next layout would run %.1f× faster." % faster
	return text


## What the run lost or can no longer promise, one sentence each.
static func notes(workers: RLRunWorkers) -> PackedStringArray:
	var lines := PackedStringArray()
	for row in workers.rows:
		if row.phase == RLRunWorkers.Phase.RESTARTING:
			lines.append("Worker %d stopped answering and is restarting (%d of %d). Its steps from that round were dropped." % [
					row.id, row.restarts, row.max_restarts])
	return lines


## What the copy check found, in a sentence; empty when it did not run. Its reason follows when there is one.
static func isolation(workers: RLRunWorkers) -> String:
	return isolation_words(workers.isolation, workers.isolation_reason)


## The same from a verdict and its reason (the Inspector reads them from the layout cache).
static func isolation_words(verdict: RLRunWorkers.Isolation, reason: String) -> String:
	var because := (": " + reason) if not reason.is_empty() else ""
	match verdict:
		RLRunWorkers.Isolation.ISOLATED:
			return "Copies checked: they do not affect each other."
		RLRunWorkers.Isolation.LEAKS:
			return "Copies affect each other%s. Fewer copies per worker avoids it." % because
		RLRunWorkers.Isolation.INCONCLUSIVE:
			return "The copy check could not decide%s. The copies are trusted; a game that draws random numbers during play does this." % because
	return ""


static func not_reproducible(workers: RLRunWorkers) -> String:
	if workers.reproducible:
		return ""
	var reason := workers.not_reproducible
	return "This run is no longer reproducible%s (written to run.json)." % (": " + reason if not reason.is_empty() else "")


static func gave_up_line(worker: RLRunWorkers.RLWorker) -> String:
	return "Worker %d gave up after %d restarts" % [worker.id, worker.restarts]


static func gave_up_detail(workers: RLRunWorkers) -> String:
	var left := running_count(workers)
	var output := "Its last output is in the Output panel under \"worker %d\"; Show Output opens it." % gave_up(workers)[0].id
	return output + (" Training goes on with %d workers." % left if left > 0 else " Every worker gave up, so training stopped.")


## The run bar chip's workers part: "6 workers", "5/6 workers" while one is out, "5 / 7" while calibrating; empty for a
## run in one process.
static func chip(workers: RLRunWorkers) -> String:
	if workers.calibrating:
		return "%d / %d" % [workers.trial, workers.trials]
	return count_text(workers)


## "6 workers", "5/6 workers" while one is out; empty for a run in one process (and while calibrating).
static func count_text(workers: RLRunWorkers) -> String:
	if workers.calibrating or not workers.has_workers():
		return ""
	var total := total_count(workers)
	var running := running_count(workers) if not workers.rows.is_empty() else total
	return "%d/%d workers" % [running, total] if running < total else _workers_word(total)


static func _workers_word(count: int) -> String:
	return "1 worker" if count == 1 else "%d workers" % count
