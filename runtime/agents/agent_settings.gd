extends RefCounted
## The settings an agent leaf exports, held typed for agent_runtime.gd. Each export of the leaf writes its value here
## in its setter, and the leaf's components array is this one, so changes made in place reach the runtime too.
## Preloaded, no class_name.

## Truncate the episode after this many steps; 0 = no limit.
var max_steps := 0
## Subtracted every step (source RLStd.Rewards.STEP_PENALTY).
var step_penalty := 0.0
## Decide every n physics ticks.
var decision_period := 1
## Repeat the last actions between decisions.
var repeat_actions := true
var components: Array[RLAgentComponent] = []
