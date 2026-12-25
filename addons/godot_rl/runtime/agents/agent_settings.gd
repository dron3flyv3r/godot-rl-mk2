extends RefCounted
## The settings an agent leaf exports, held typed for agent_runtime.gd. Each export of the leaf writes its value here
## in its setter, and the leaf's components array is this one, so changes made in place reach the runtime too. The
## defaults are declared here once; the leaf's exports and RLBehavior take them from the constants below.
## The decision mode, decision period and repeat actions are inheritable (RLInherit): the agent's own value counts only when its
## override flag is on, else its behavior's.
## Preloaded, no class_name.

const DEFAULT_MAX_DECISIONS := 0
## What max_steps, the old name of max_decisions, holds when nothing uses it.
const OLD_NAME_UNUSED := -1
const DEFAULT_STEP_PENALTY := 0.0
const DEFAULT_DECISION_MODE := RLBehavior.DecisionMode.PERIODIC
const DEFAULT_DECISION_PERIOD := 1
const DEFAULT_REPEAT_ACTIONS := true
const DEFAULT_OVERRIDE := false
const DEFAULT_STARTS_IN_MATCH := true

## Truncate the episode after this many steps; 0 = no limit.
var max_decisions := DEFAULT_MAX_DECISIONS
## Subtracted every step (source RLStd.RLRewards.STEP_PENALTY).
var step_penalty := DEFAULT_STEP_PENALTY
var override_decision_mode := DEFAULT_OVERRIDE
## When it decides (this agent's own value, used when override_decision_mode is on).
var decision_mode := DEFAULT_DECISION_MODE
var override_decision_period := DEFAULT_OVERRIDE
## Decide every n physics ticks (this agent's own value, used when override_decision_period is on).
var decision_period := DEFAULT_DECISION_PERIOD
var override_repeat_actions := DEFAULT_OVERRIDE
## Repeat the last actions between decisions (this agent's own value, used when override_repeat_actions is on).
var repeat_actions := DEFAULT_REPEAT_ACTIONS
## Off: sits out at each reset until it joins the match.
var starts_in_match := DEFAULT_STARTS_IN_MATCH
var components: Array[RLAgentComponent] = []


## The decision mode in force for an agent of `behavior` (null: the default).
func effective_decision_mode(behavior: RLBehavior) -> RLBehavior.DecisionMode:
	var inherited := behavior.decision_mode if behavior != null else DEFAULT_DECISION_MODE
	return RLInherit.resolve(override_decision_mode, decision_mode, inherited)


## The decision period in force for an agent of `behavior` (null: the default).
func effective_decision_period(behavior: RLBehavior) -> int:
	var inherited := behavior.decision_period if behavior != null else DEFAULT_DECISION_PERIOD
	return RLInherit.resolve(override_decision_period, decision_period, inherited)


## Whether the agent repeats its last actions between decisions, for an agent of `behavior` (null: the default).
func effective_repeat_actions(behavior: RLBehavior) -> bool:
	var inherited := behavior.repeat_actions if behavior != null else DEFAULT_REPEAT_ACTIONS
	return RLInherit.resolve(override_repeat_actions, repeat_actions, inherited)
