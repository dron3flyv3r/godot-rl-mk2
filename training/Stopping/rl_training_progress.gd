class_name RLTrainingProgress
extends RefCounted
## Where a training session stands, as an RLStopRule reads it in _stop_reason. Filled before every check.

## The name of the behavior the session trains.
var behavior := ""
## Steps the session has taken.
var steps := 0
## The session's step budget (the Academy's Total Steps); 0 without one.
var total_steps := 0
## Policy updates so far.
var updates := 0
## Wall time since the session started.
var elapsed_seconds := 0.0
## False until the first progress reading; reward and best_reward are 0 until then.
var has_reward := false
## The progress reward: the mean reward of the recent episodes (the Academy's Progress Episodes).
var reward := 0.0
## The progress reward the best model was kept at; 0 before one was kept.
var best_reward := 0.0
## True when the reward came from an evaluation, not from training episodes.
var from_evaluation := false
## Recent episodes counted (at most the Academy's Progress Episodes).
var episodes := 0
## Share of the recent episodes that ended with RL.EpisodeResult.SUCCESS.
var success_rate := 0.0
## The curriculum's current lesson, from 0; -1 without a curriculum.
var lesson := -1
## The curriculum's lessons; 0 without a curriculum.
var lesson_count := 0
## True in the curriculum's last lesson, and always without a curriculum.
var in_final_lesson := true
## True during the short preflight run before training (the scene check).
var preflight := false
