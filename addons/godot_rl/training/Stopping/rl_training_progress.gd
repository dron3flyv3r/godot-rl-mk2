class_name RLTrainingProgress
extends RefCounted
## How far a behavior's training has come: what an RLStopRule reads in _stop_reason.
##
## One per rule, filled before every check.

## The name of the behavior being trained.
var behavior := ""
## Steps trained so far.
var steps := 0
## The step budget (the Academy's Total Steps); 0 without one.
var total_steps := 0
## Policy updates so far.
var updates := 0
## Seconds of real time trained, counting the time before a resume.
var elapsed_seconds := 0.0
## False until the first progress reading; reward and best_reward are 0 until then.
var has_reward := false
## The mean reward of the recent episodes (the Academy's Progress Episodes), or of the last evaluation.
var reward := 0.0
## The mean reward of the best model so far; 0 before one was kept.
var best_reward := 0.0
## True when `reward` came from an evaluation (RLEvaluation), not from training episodes.
var from_evaluation := false
## How many recent episodes are counted, at most the Academy's Progress Episodes.
var episodes := 0
## Share of the recent episodes that ended with RL.EpisodeResult.SUCCESS.
var success_rate := 0.0
## The curriculum's current lesson, from 0; -1 without a curriculum.
var lesson := -1
## How many lessons the curriculum has; 0 without one.
var lesson_count := 0
## True in the curriculum's last lesson, and always without a curriculum.
var in_final_lesson := true
## True during a scene check (Check scene), which trains nothing.
var preflight := false
