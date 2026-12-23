# Start from a trained model

A new run can begin with what an older one learned. Teach an agent to drive alone, then let that skill start the run that
teaches it to drive in a team:

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)              Scene: drive_together.tscn
└── StartFromModel (RLStartFromModel)   Model: driver.rlmodel
```

**On this page you will learn how to:**

- **Basic:** [start from a model](#start-from-a-model) · [give the agent more to see](#give-the-agent-more-to-see) · [check what was kept](#check-what-was-kept) · [give several roles the same start](#give-several-roles-the-same-start) · [grow a team in lessons instead](#grow-a-team-in-lessons-instead)
- **Advanced:** [protect the old skill](#protect-the-old-skill) · [explore again](#explore-again) · [change the algorithm](#change-the-algorithm) · [use your own network](#use-your-own-network)
- **Fix a problem:** [the model does not fit](#the-model-does-not-fit) · [the scaling differs](#the-scaling-differs) · [the agent forgets what it knew](#the-agent-forgets-what-it-knew)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Start from a model

1. Train the first agent and [save its model](behaviors-and-models.md#use-a-trained-model) in your project.
2. In the training scene of the new agent, add an `RLStartFromModel` under the academy.
3. Drag the model onto **Model**, and train.

The agent plays as the model did from its first step, and learns on from there. Everything else is a new run: its step count,
its charts and its rewards.

> [!NOTE]
> This is not **Resume**. Resuming goes on with the same run, in the same game. A resumed run ignores this node.

## Give the agent more to see

The first agent sees its place and the flag:

<!-- snippet: start_from_model.driver -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, car.position)
	obs.add(TO_FLAG, arena.flag - car.position)
```
<!-- /snippet -->

The new one also sees its teammate:

<!-- snippet: start_from_model.team_driver -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_MATE, arena.mate_of(self).car.position - car.position)
	super(obs)
```
<!-- /snippet -->

What the two have in common is found by name, so the order does not matter. A new observation has no influence at first; the
agent learns to use it. A new action starts untrained.

> [!WARNING]
> Keep the names and the meaning. An observation you renamed is a new one, and one whose range changed looks different to the
> agent.

## Check what was kept

**Train > Check scene** and the start of each run say what the agent got:

```text
Starts from 'driver.rlmodel'. Carried over: 4 observations, actions move. New observations
(no influence at first): to_mate/0, to_mate/1. The first 10 updates train only the value estimate.
```

If the model used an observation that the agent no longer has, you get a warning: the agent may act differently at first.

## Give several roles the same start

List the behaviors under **Behaviors** on the node. Leave it empty to use the model for all of them. For another model, add a
second node:

```text
Training (RLAcademy)
├── StartFromModel (RLStartFromModel)     Model: driver.rlmodel    Behaviors: tank, healer
└── StartScout (RLStartFromModel)         Model: scout.rlmodel     Behaviors: scout
```

## Grow a team in lessons instead

When both games fit in one scene, you need no second run. Make the team size a setting that lessons can change:

<!-- snippet: start_from_model.params -->
```gdscript
class_name TeamSizeParams
extends RefCounted

@export_range(1, 2) var drivers := 2
```
<!-- /snippet -->

Then let the drivers that a lesson does not use sit out:

<!-- snippet: start_from_model.lessons -->
```gdscript
func _on_reset() -> void:
	var params: TeamSizeParams = RLParams.of(self, TeamSizeParams)
	var drivers := team.members()
	for i in drivers.size():
		if i >= params.drivers:
			drivers[i].sit_out()
```
<!-- /snippet -->

The agent then has the same observations in every lesson. See [Curriculum](curriculum.md).

Start from a model when the new game is another scene, has other rewards, or when several roles share a skill.

---

# Advanced

## Protect the old skill

A model holds what the agent does, but not the **value estimate**: the part that guesses how much reward is still to come, which
the algorithm learns from. It starts untrained, and learning from bad guesses can ruin a good agent within a few updates.

So the first updates train only that estimate, and the agent plays on unchanged. **Warm Up Updates** says how many. At -1 the
algorithm decides: 10 for PPO and SAC, 300 for A2C, whose updates are much smaller. Raise the number when the reward drops right
after the warm-up. Set it to 0 to train everything at once.

> [!NOTE]
> SAC gets a little worse for a while after the warm-up, whatever the number. It tries actions the old agent never took, and has to learn
> what they are worth. PPO keeps an old skill best.

<details>
<summary><b>Read more:</b> what stands still</summary>

Every weight the policy's output depends on is held. When the value estimate shares layers with the policy, only its own
last layer trains. The optimizer starts anew after the warm-up, so its first steps are small.

The observation scaling also comes from the model. It goes on adapting, slowly, as if the model had seen a million steps. A new
observation has a scale of its own and finds it within an update or so, and so does one that never changed in the old run.

SAC's temperature, which rewards trying things out, stands still during the warm-up too, and starts at 0.01 or less. The usual 1
would reward a trained agent for giving up what it knows.

</details>

## Explore again

A trained agent is sure of itself and tries little. Turn on **Explore Again** when the new game needs other actions than the old
one. A range action gets back the spread of a new agent. A choice keeps its order of preference, but the unlikely options are
tried more often.

It makes the agent play worse at first, so leave it off when the old skill is most of the new one.

## Change the algorithm

PPO, A2C and SAC can start from each other's models, as long as the new algorithm supports the actions.

SAC squashes its range actions into their limits and PPO cuts them off, so after a change between the two the agent acts nearly, but
not exactly, as before. SAC decides itself how much to explore; **Explore Again** does nothing there. It also does nothing for a
network that makes its own heads.

> [!NOTE]
> PPO scales observations by default and SAC does not. Turn on **Normalize Observations** in the SAC config to start from a PPO
> model.

## Use your own network

The new network needs the same layers as the model's. Layers you renamed with `_renames()` are found, see
[Networks and layers](networks-and-layers.md).

New observations work when your network only joins its inputs and hands them to linear layers. A network that mixes them first, for
example with attention or a layer norm, needs exactly the observations the model had.

---

# Fix a problem

## The model does not fit

`start_model.no_match` says what differs:

- **A layer's size or activation.** Give the network the settings of the model's. Look them up on the **Models** page.
- **It knows none of the observations or actions.** The names changed, or it is another agent's model.
- **The observations have no names.** An agent that writes plain numbers can only start from a model with just as many.

## The scaling differs

`start_model.scaling_differs`: the old run scaled its observations and the new one does not, or the other way around. Set
**Normalize Observations** and **Observation Clip** in the algorithm config as they were.

## The agent forgets what it knew

- Raise **Warm Up Updates**. With SAC, lower **Initial Alpha** or use PPO instead.
- Lower the learning rate of the new run.
- Turn **Explore Again** off.
- Look for `start_model.other_action_range`: an action whose limits changed does something else in the game.
- Look for `start_model.other_decision_period`: at another **Decision Period** the same actions last longer or shorter.

---

# Reference

## RLStartFromModel

<!-- api: RLStartFromModel -->
**Settings in the Inspector**

- **Model** (`Model`): The trained model the new run begins with.
- **Warm Up Updates** (`WarmUpUpdates`, default `-1`): How many updates train only the value estimate at the start. A model does not hold that estimate, and learning from a bad one could ruin what the agent can do. -1: as many as the algorithm needs (PPO and SAC 10, A2C 300). 0: everything trains at once.
- **Explore Again** (`ExploreAgain`, default `false`): Makes the agent less sure of itself at the start, so it tries new things. Use it when the new task needs other actions than the old one. It does nothing with SAC, which sets how much it explores by itself.
<!-- /api -->

The list **Behaviors** comes from [`RLAcademyModule`](training-loop-and-modules.md#reference). Two nodes for one behavior are an error.

## The complete example

<details>
<summary>The driver that learns alone</summary>

<!-- snippet: start_from_model.whole_driver -->
```gdscript
class_name DriverAgent
extends RLAgent2D
## Drives its car to the flag.

const FIELD := 100.0

static var POSITION := RLObservationKey.vector2(&"position", -FIELD, FIELD)
static var TO_FLAG := RLObservationKey.vector2(&"to_flag", -2.0 * FIELD, 2.0 * FIELD)


class Actions:
	extends RLActionSet
	var move := Vector2.ZERO


var act := Actions.new()

@export var speed := 80.0

@onready var car := get_parent() as Node2D
@onready var arena := RL.environment_of(self)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, car.position)
	obs.add(TO_FLAG, arena.flag - car.position)


func _on_actions() -> void:
	car.position += act.move * speed * get_physics_process_delta_time()
	car.position = car.position.clampf(-FIELD, FIELD)
```
<!-- /snippet -->

</details>

<details>
<summary>The driver in a team</summary>

<!-- snippet: start_from_model.whole_team_driver -->
```gdscript
class_name TeamDriverAgent
extends DriverAgent
## A driver that also sees its teammate.

static var TO_MATE := RLObservationKey.vector2(&"to_mate", -2.0 * FIELD, 2.0 * FIELD)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_MATE, arena.mate_of(self).car.position - car.position)
	super(obs)
```
<!-- /snippet -->

</details>

<details>
<summary>The arena, for one car or two</summary>

<!-- snippet: start_from_model.whole_arena -->
```gdscript
class_name DriveArena
extends RLEnvironment
## Every car drives to the flag. The match is won when all of them stand at it together.

const REACH := 15.0
const MATCH_SECONDS := 6.0
const PROGRESS_SCALE := 0.01

static var PROGRESS := RLRewardSource.new(&"progress")
static var ARRIVED := RLRewardSource.new(&"arrived")

var flag := Vector2.ZERO
var time_left := 0.0
var _distances: Dictionary[Node, float] = {}


func _on_reset() -> void:
	time_left = MATCH_SECONDS
	flag = _any_place()
	for driver: DriverAgent in agents():
		driver.car.position = _any_place()
		_distances[driver] = _distance_of(driver)


func _physics_process(delta: float) -> void:
	if reset_index() == 0:
		return
	time_left -= delta
	var everyone_is_there := true
	for driver: DriverAgent in agents():
		var distance := _distance_of(driver)
		driver.add_reward((_distances[driver] - distance) * PROGRESS_SCALE, PROGRESS)
		_distances[driver] = distance
		everyone_is_there = everyone_is_there and distance < REACH
	if everyone_is_there:
		for driver: DriverAgent in agents():
			driver.add_reward(1.0, ARRIVED)
		end_episode_all(RL.EpisodeResult.SUCCESS)
	elif time_left <= 0.0:
		end_episode_all(RL.EpisodeResult.FAILURE)


## The other driver of a team of two.
func mate_of(driver: DriverAgent) -> DriverAgent:
	for other: DriverAgent in agents():
		if other != driver:
			return other
	return driver


func _distance_of(driver: DriverAgent) -> float:
	return driver.car.position.distance_to(flag)


func _any_place() -> Vector2:
	return Vector2(randf_range(-1.0, 1.0), randf_range(-1.0, 1.0)) * DriverAgent.FIELD
```
<!-- /snippet -->

</details>

---

**Next:** [Curriculum](curriculum.md) · [Matches and teams](matches-and-teams.md) · [Behaviors and models](behaviors-and-models.md)
