@tool
class_name RLRunWorkers
extends RLRunSection
## The workers of a multi-process run (run.json and status section "workers"): the layout and where it came from, how
## steps sync, the current round, one row per worker and, while calibrating, the trials. Empty (no rows) for a run in
## one process. Written in C# by GodotRL.Distributed.Status.RunWorkers.


class RLKeys:
	const SECTION := "workers"
	const WORKERS := "workers"
	const COPIES := "copies"
	const AGENTS := "agents"
	const ORIGIN := "origin"
	const CALIBRATED_AT := "calibrated_at"
	const SPEEDUP := "speedup"
	const CAPPED_AT := "capped_at"
	const UNCAPPED_SPEEDUP := "uncapped_speedup"
	const NEXT_WORKERS := "next_workers"
	const NEXT_COPIES := "next_copies"
	const SYNC := "sync"
	const MAX_LAG := "max_lag"
	const ROUND := "round"
	const FRAGMENTS_IN := "fragments_in"
	const FRAGMENTS_EXPECTED := "fragments_expected"
	const VERSION := "version"
	const UPDATING := "updating"
	const PREVIEW_PAUSED := "preview_paused"
	const DROPPED := "dropped"
	const REPRODUCIBLE := "reproducible"
	const NOT_REPRODUCIBLE := "not_reproducible"
	const ROWS := "rows"
	const ID := "id"
	const PHASE := "phase"
	const STEPS_PER_SECOND := "steps_per_second"
	const RESTARTS := "restarts"
	const MAX_RESTARTS := "max_restarts"
	const CALIBRATION := "calibration"
	const TRIAL := "trial"
	const TRIALS := "trials"
	const ELAPSED := "elapsed"
	const RESULTS := "results"
	const MEASURING := "measuring"
	const ISOLATION := "isolation"
	const ISOLATION_REASON := "isolation_reason"
	const FAILURE := "failure"
	const UPDATE_SECONDS := "update_seconds"


## Where the layout came from: by hand, calibrated, or one number by hand and the other calibrated. Mirrors
## GodotRL.Distributed.Layout.LayoutOrigin.
enum Origin { FIXED, AUTO, MIXED }
## What the copy-isolation check found for the layout's copies. Mirrors GodotRL.Distributed.Calibration.IsolationState.
enum Isolation { UNCHECKED, ISOLATED, LEAKS, INCONCLUSIVE }
## How steps reach the learner. Mirrors GodotRL.Distributed.Sync.SyncKind.
enum Sync { ROLLOUTS, STREAMED }
## What a worker is doing. Mirrors GodotRL.Distributed.Messages.WorkerPhase.
enum Phase { STARTING, COLLECTING, WAITING, STREAMING, EVALUATING, RESTARTING, GAVE_UP, STOPPED }


## One worker's row.
class RLWorker:
	var id := 0
	var copies := 0
	var phase := Phase.STARTING
	var steps_per_second := 0.0
	var version := 0
	var restarts := 0
	var max_restarts := 0


## One measured layout of a calibration; a failed one has its reason in `failure` and no speed.
class RLTrial:
	var workers := 0
	var copies := 0
	var steps_per_second := 0.0
	var speedup := 0.0
	var failure := ""


## Null until the layout is known.
var workers: Variant = null
var copies: Variant = null
var agents := 0
var origin := Origin.FIXED
## Unix seconds; null when the layout was not calibrated.
var calibrated_at: Variant = null
var speedup: Variant = null
## Set when Auto stopped short because of the step floor: the workers it stopped at, and the next layout's speed-up,
## workers and copies.
var capped_at: Variant = null
var uncapped_speedup: Variant = null
var next_workers: Variant = null
var next_copies: Variant = null
## The copy-isolation verdict of the calibrated layout, and why (empty when it needs no reason).
var isolation := Isolation.UNCHECKED
var isolation_reason := ""
var sync := Sync.ROLLOUTS
var max_lag := 0
var round_number := 0
var fragments_in := 0
var fragments_expected := 0
var version := 0
var updating := false
## While an update runs: seconds it has taken so far; null otherwise.
var update_seconds: Variant = null
var preview_paused := false
var dropped := 0
var reproducible := true
var not_reproducible := ""
var rows: Array[RLWorker] = []
## Set while calibrating.
var calibrating := false
var trial := 0
var trials := 0
var elapsed := 0.0
var results: Array[RLTrial] = []
## The layout being measured now: [workers, copies], or empty.
var measuring: Array[int] = []


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	workers = whole_or_null(data.get(RLKeys.WORKERS))
	copies = whole_or_null(data.get(RLKeys.COPIES))
	agents = int(data.get(RLKeys.AGENTS, 0))
	origin = Origin.get(text_of(data, RLKeys.ORIGIN, "fixed").to_upper(), Origin.FIXED)
	calibrated_at = whole_or_null(data.get(RLKeys.CALIBRATED_AT))
	speedup = number_or_null(data.get(RLKeys.SPEEDUP))
	capped_at = whole_or_null(data.get(RLKeys.CAPPED_AT))
	uncapped_speedup = number_or_null(data.get(RLKeys.UNCAPPED_SPEEDUP))
	next_workers = whole_or_null(data.get(RLKeys.NEXT_WORKERS))
	next_copies = whole_or_null(data.get(RLKeys.NEXT_COPIES))
	isolation = Isolation.get(text_of(data, RLKeys.ISOLATION, "unchecked").to_upper(), Isolation.UNCHECKED)
	isolation_reason = text_of(data, RLKeys.ISOLATION_REASON)
	sync = Sync.get(text_of(data, RLKeys.SYNC, "rollouts").to_upper(), Sync.ROLLOUTS)
	max_lag = int(data.get(RLKeys.MAX_LAG, 0))
	round_number = int(data.get(RLKeys.ROUND, 0))
	fragments_in = int(data.get(RLKeys.FRAGMENTS_IN, 0))
	fragments_expected = int(data.get(RLKeys.FRAGMENTS_EXPECTED, 0))
	version = int(data.get(RLKeys.VERSION, 0))
	updating = bool(data.get(RLKeys.UPDATING, false))
	update_seconds = number_or_null(data.get(RLKeys.UPDATE_SECONDS))
	preview_paused = bool(data.get(RLKeys.PREVIEW_PAUSED, false))
	dropped = int(data.get(RLKeys.DROPPED, 0))
	reproducible = bool(data.get(RLKeys.REPRODUCIBLE, true))
	not_reproducible = text_of(data, RLKeys.NOT_REPRODUCIBLE)
	rows.clear()
	for row: Variant in data.get(RLKeys.ROWS, []):
		if row is Dictionary:
			rows.append(_worker(row))
	_read_calibration(data.get(RLKeys.CALIBRATION))


## True for a run with workers (a layout or rows); false for a run in one process.
func has_workers() -> bool:
	return workers != null or not rows.is_empty() or calibrating


func _worker(data: Dictionary) -> RLWorker:
	var worker := RLWorker.new()
	worker.id = int(data.get(RLKeys.ID, 0))
	worker.copies = int(data.get(RLKeys.COPIES, 0))
	worker.phase = Phase.get(text_of(data, RLKeys.PHASE, "starting").to_upper(), Phase.STARTING)
	worker.steps_per_second = float(data.get(RLKeys.STEPS_PER_SECOND, 0.0))
	worker.version = int(data.get(RLKeys.VERSION, 0))
	worker.restarts = int(data.get(RLKeys.RESTARTS, 0))
	worker.max_restarts = int(data.get(RLKeys.MAX_RESTARTS, 0))
	return worker


func _read_calibration(data: Variant) -> void:
	calibrating = data is Dictionary
	results.clear()
	measuring.clear()
	if not calibrating:
		return
	trial = int(data.get(RLKeys.TRIAL, 0))
	trials = int(data.get(RLKeys.TRIALS, 0))
	elapsed = float(data.get(RLKeys.ELAPSED, 0.0))
	for result: Variant in data.get(RLKeys.RESULTS, []):
		if result is Dictionary:
			var measured := RLTrial.new()
			measured.workers = int(result.get(RLKeys.WORKERS, 0))
			measured.copies = int(result.get(RLKeys.COPIES, 0))
			measured.steps_per_second = float(result.get(RLKeys.STEPS_PER_SECOND, 0.0))
			measured.speedup = float(result.get(RLKeys.SPEEDUP, 0.0))
			measured.failure = text_of(result, RLKeys.FAILURE)
			results.append(measured)
	var now: Variant = data.get(RLKeys.MEASURING)
	if now is Dictionary:
		measuring = [int(now.get(RLKeys.WORKERS, 0)), int(now.get(RLKeys.COPIES, 0))]
