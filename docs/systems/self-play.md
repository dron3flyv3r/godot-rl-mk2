# Self-play

Agents that play against each other can train against older versions of themselves. Add one node:

```text
Training (RLAcademy)
├── Duels (RLArenaCopies)      Scene: duel.tscn
└── SelfPlay (RLSelfPlay)
```

**On this page you will learn how to:**

- **Basic:** [play against older versions](#play-against-older-versions) · [see who is stronger](#see-who-is-stronger) · [play against a saved version](#play-against-a-saved-version) · [make difficulty levels](#make-difficulty-levels) · [stop when it is good enough](#stop-when-it-is-good-enough)
- **Advanced:** [play against your own bot](#play-against-your-own-bot) · [play against a trained model](#play-against-a-trained-model) · [train unlike sides](#train-unlike-sides) · [train teams](#train-teams) · [choose who is met](#choose-who-is-met) · [write a sampler in C#](#write-a-sampler-in-c) · [change the rating](#change-the-rating)
- **Fix a problem:** [there is only one side](#there-is-only-one-side) · [the rating does not move](#the-rating-does-not-move) · [the reward stays near zero](#the-reward-stays-near-zero) · [the evaluation does nothing](#the-evaluation-does-nothing)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Play against older versions

Put two agents with the same behavior in one environment, and end each match with its winner:

<!-- snippet: self_play.end_match -->
```gdscript
func _physics_process(delta: float) -> void:
	var red_there := absf(red.position.x - coin) < REACH
	var blue_there := absf(blue.position.x - coin) < REACH
	if red_there and blue_there:
		end_match_draw()
	elif red_there or blue_there:
		win(red if red_there else blue)
	time_left -= delta
	if time_left <= 0.0:
		end_match_draw()


func win(winner: DuelAgent) -> void:
	winner.add_reward(1.0, WON)
	opponent_of(winner).add_reward(-1.0, LOST)
	end_match(winner)
```
<!-- /snippet -->

Then add an `RLSelfPlay` under the academy and train. Now and then it saves the agent as it is. In about half of the matches one
side plays such an older version.

Without it, both sides always play the newest version. An agent then only learns to beat what it does itself right now, and can
forget how to beat what it did before.

> [!NOTE]
> The older version does not learn, and nothing it does counts in the charts. The sides take turns at learning.

## See who is stronger

Open the run's **Matches** tab. It shows the rating over time, how the latest matches ended, and every saved version.

The **rating** starts at 1200, goes up with a win and down with a loss. A win against a stronger
opponent moves it more.

`best.rlmodel` is the version with the highest rating, not the one with the highest reward.

<details>
<summary><b>Read more:</b> what the numbers mean</summary>

The rating is an Elo rating, as in chess. An agent that is 200 points ahead is expected to win about 3 of 4 matches, one that is
400 ahead about 10 of 11.

Every saved version has a rating too. It starts at what the agent was rated when it was saved, and moves on with its own matches.

A match between two newest versions of the same side moves nothing. Between unlike sides, such as hiders and a seeker, it moves both
ratings.

</details>

## Play against a saved version

Click **Play against…** beside a version in the **Matches** tab. Choose which side it plays, and who plays the other one:

- **You**: you play through your agent's `_heuristic()`, so [read your keys there](behaviors-and-models.md#play-with-your-keyboard).
- **The newest agent**: you watch.

Nothing is trained, and your scene stays as it is.

## Make difficulty levels

Click **Export opponents…** in the **Matches** tab. **Pick** chooses versions that are evenly spread by rating, and names them
from Easy to Expert. Change what you like, and click **Export**.

You get one `RLModelSet` file. [Play it in your game](behaviors-and-models.md#play-difficulty-levels).

## Stop when it is good enough

Add an `RLStopAtRating` under the academy, and set its **Rating**:

```text
Training (RLAcademy)
├── Duels (RLArenaCopies)
├── SelfPlay (RLSelfPlay)
└── StopAtRating (RLStopAtRating)   Rating: 1600
```

`RLStopAtReward` is of little use here: when the agent gets better, so do its opponents.

---

# Advanced

## Play against your own bot

Write the bot in the agent's `_heuristic()`:

<!-- snippet: self_play.bot -->
```gdscript
## A slow bot to train against: it runs to the coin, but rests half of the time.
func _heuristic() -> void:
	act.move.value = 1 + int(signf(arena.coin - position.x)) * arena.rng.randi_range(0, 1)
```
<!-- /snippet -->

Then add an `RLHeuristicOpponent` to **Opponents** of the `RLSelfPlay`. **Weight** says how often it is met, against 1 for all
saved versions together.

Its **Rating** never moves. So when your agent is rated above it, the agent wins more than half of their matches.

## Play against a trained model

Add an `RLModelOpponent` to **Opponents**, and drag the `.rlmodel` onto its **Models**. It must have the same observations and
actions as the agent that trains.

## Train unlike sides

Nothing changes. When hiders play against a seeker, each side has its own older versions and its own rating, because they have
different behaviors:

```text
HideAndSeek (Node2D)            ← extends RLEnvironment
├── Hiders (RLTeam2D)              Behavior: hider.tres
└── Seeker (Node2D)                Behavior: seeker.tres
```

To give older versions to some behaviors only, list those in **Behaviors**. The others always play their newest version, and are
still judged by their reward.

## Train teams

A side is an [`RLTeam`](matches-and-teams.md#make-teams), or an agent without one. A team is saved as a whole: when it has a tank
and a healer, both are saved together, and an old tank only plays with the healer it learned with.

It works with every algorithm, also those that [learn as a team](matches-and-teams.md#learn-as-a-team).

## Choose who is met

**Sampler** says which of the saved versions is the next opponent. Without one, each is as likely. **RLRatingWindowSampler**
prefers versions about as strong as the agent.

For your own rule in GDScript, extend `RLOpponentRule`:

<!-- snippet: self_play.rule -->
```gdscript
class_name RecentVersions
extends RLOpponentRule
## Prefers new versions: each older one is met half as often as the one after it.


func _weight(_rating: float, age: int, _own_rating: float) -> float:
	return pow(0.5, age)
```
<!-- /snippet -->

Set **Sampler** to **New RLSamplerByRule**, and its **Rule** to **New RecentVersions**. `age` is 0 for the version saved last.

<details>
<summary><b>Read more:</b> which settings to change</summary>

- **Snapshot Every Steps**: lower it when a run is short. After a third of the run there should be a few versions.
- **Pool Size**: more versions make the agent all-round, but it meets each of them less often.
- **Play Latest Ratio**: both sides learn in a match between newest versions, so a higher value collects steps faster.

</details>

## Write a sampler in C#

Give each version a weight. The resource below it makes it a choice for **Sampler**:

<!-- snippet: self_play.sampler -->
```csharp
/// <summary>Always the highest rated version.</summary>
public sealed class StrongestVersion : OpponentSampler
{
    public override void Weights(ReadOnlySpan<PoolEntry> pool, float learnerRating, Span<float> weights)
    {
        int best = 0;
        for (int i = 1; i < pool.Length; i++)
            if (pool[i].Rating > pool[best].Rating) best = i;
        weights.Clear();
        weights[best] = 1f;
    }
}

/// <summary>Puts <see cref="StrongestVersion"/> in the Inspector.</summary>
[GlobalClass]
public partial class StrongestSampler : RLOpponentSampler
{
    protected internal override OpponentSampler Create(RunSetup setup) => new StrongestVersion();
}
```
<!-- /snippet -->

The versions come oldest first. A weight of 0 means never. The sampler runs in the process that trains; with
[workers](multi-process.md), every worker draws its matches from the weights.

<details>
<summary><b>Read more:</b> how a match is set up</summary>

At each reset, one side of every environment is the learning side and plays the newest version. For each other side one number is
drawn: with the chance of **Play Latest Ratio** it plays the newest version too, else an opponent is drawn by weight. This holds
until the next reset.

The sides are found anew at every reset, so teams may be made up in `_on_reset()`, and players may be freed and replaced. A side that
comes into a running match plays its newest version until the next one. A side that
sits out the whole match takes no turn as the learning side. The combinations of behaviors are fixed when training begins
(`self_play.unknown_side`).

The match results travel to the process that trains, once per update round. There they move the ratings, in the same order in every
run. Runs with workers still have a [known problem with repeating](multi-process.md#repeat-a-run-with-workers).

An older version picks its actions by chance, as it did when it was trained.

A new or restarted worker gets all saved versions in one message of at most 512 MB. That is enough for ten versions of a network with
ten million weights. Lower **Pool Size** for a larger one.

</details>

## Change the rating

Add an `RLEloRating` beside the `RLSelfPlay` to change its settings. A higher **Max Change** follows a fast learner better, and a
lower one is steadier.

For a rating of your own, extend `RatingSystem` (in `GodotRL.SelfPlay`), and set `setup.Rating` in the `ConfigureRun()` of
[your own module](training-loop-and-modules.md#add-a-section-to-the-run).

---

# Fix a problem

## There is only one side

`self_play.one_side`: a match needs two sides. Put both agents under **one** `RLEnvironment`, and give them no team or two
different teams.

❌ **Wrong**

```text
Duel (RLEnvironment)
└── Fighters (RLTeam2D)
    ├── Red
    └── Blue
```

✅ **Right**

```text
Duel (RLEnvironment)
├── Red
└── Blue
```

## The rating does not move

The matches end without a result, and each counts as a draw (`match.no_result`). End them with `end_match(winner)`, not with
`end_episode_all()`.

Early in a run it is also normal: until a first version is saved, both sides play the newest one.

The warning `self_play.unknown_side` is a third reason: a side has a combination of behaviors that no side had when training began.
Put the agents in their teams in the scene, or in `_ready()`.

## The reward stays near zero

What one side wins, the other one loses. Look at the rating instead.

## The evaluation does nothing

`self_play.evaluation_ignored`: `RLEvaluation` leaves out the behaviors that play against themselves. Their rating already says how
strong they are.

---

# Reference

## RLSelfPlay

<!-- api: RLSelfPlay -->
**Settings in the Inspector**

- **Snapshot Every Steps** (`SnapshotEverySteps`, default `50000`): Steps between two saved versions.
- **Pool Size** (`PoolSize`, default `10`): How many saved versions are kept. The oldest makes room for a new one.
- **Play Latest Ratio** (`PlayLatestRatio`, default `0.5`): The chance that the other side plays the newest version too. Both sides learn from such a match.
- **Sampler** (`Sampler`): Which saved version is met. Empty: each is as likely.
- **Opponents** (`Opponents`): Opponents from outside the run: your heuristic, or trained models.
<!-- /api -->

## RLOpponent

<!-- api: RLOpponent -->
**Settings in the Inspector**

- **Weight** (`Weight`, default `0.2`): How often it is met, against 1 for all saved versions together. 0: never.
- **Rating** (`Rating`, default `1200`): How strong it is, on the scale the run starts at 1200. It stays at this.

**Functions you override**

- `Read(RunSetup setup, string name) -> ListedOpponent?` (required): What plays; null, with the reason in `setup.Diagnostics`, when it cannot.
<!-- /api -->

## RLHeuristicOpponent

<!-- api: RLHeuristicOpponent -->
Everything it has comes from `RLOpponent`.
<!-- /api -->

## RLModelOpponent

<!-- api: RLModelOpponent -->
**Settings in the Inspector**

- **Models** (`Models`): One model for each behavior of the side it plays. Each plays the behavior it was trained as.
<!-- /api -->

## RLOpponentSampler

<!-- api: RLOpponentSampler -->
**Functions you override**

- `Create(RunSetup setup) -> OpponentSampler?` (required): The sampler of one run; null, with the reason in `setup.Diagnostics`, when the settings cannot be used.
<!-- /api -->

## RLUniformSampler

<!-- api: RLUniformSampler -->
Everything it has comes from `RLOpponentSampler`.
<!-- /api -->

## RLRatingWindowSampler

<!-- api: RLRatingWindowSampler -->
**Settings in the Inspector**

- **Window** (`Window`, default `200`): How far off a version may be: its chance halves for every this many rating points.
<!-- /api -->

## RLSamplerByRule

<!-- api: RLSamplerByRule -->
**Settings in the Inspector**

- **Rule** (`Rule`): Your rule: a resource whose script extends `RLOpponentRule`.
<!-- /api -->

## RLOpponentRule

<!-- api: RLOpponentRule -->
**Functions you override**

- `_weight(rating: float, age: int, own_rating: float) -> float` (required): How likely a saved version is to be the next opponent, against the others: 0 for never, and twice as much is twice as often. `age` is 0 for the newest saved version, 1 for the one before it, and so on.
<!-- /api -->

## RLEloRating

<!-- api: RLEloRating -->
**Settings in the Inspector**

- **Initial Rating** (`InitialRating`, default `1200`): The rating an untrained policy starts at.
- **Max Change** (`MaxChange`, default `16`): The most one match moves the rating of a side; sides played by the same version add up. Higher follows a fast learner better; lower is steadier.
<!-- /api -->

## RLStopAtRating

<!-- api: RLStopAtRating -->
**Settings in the Inspector**

- **Rating** (`Rating`, default `1600`): Training ends once the rating is at least this. A new run starts at 1200.
<!-- /api -->

## The complete example

<details>
<summary>The coin duel: the environment</summary>

<!-- snippet: self_play.whole_arena -->
```gdscript
class_name DuelArena
extends RLEnvironment
## Two agents and one coin. Whoever gets to the coin first wins the match.

const LENGTH := 200.0
const REACH := 5.0
const MATCH_SECONDS := 3.0

static var WON := RLRewardSource.new(&"won")
static var LOST := RLRewardSource.new(&"lost")

@export var red: DuelAgent
@export var blue: DuelAgent

@onready var rng := RL.rng_for(self)

var coin := 0.0
var time_left := 0.0


func _on_reset() -> void:
	time_left = MATCH_SECONDS
	red.position.x = 0.0
	blue.position.x = LENGTH
	coin = LENGTH / 2.0


func _physics_process(delta: float) -> void:
	var red_there := absf(red.position.x - coin) < REACH
	var blue_there := absf(blue.position.x - coin) < REACH
	if red_there and blue_there:
		end_match_draw()
	elif red_there or blue_there:
		win(red if red_there else blue)
	time_left -= delta
	if time_left <= 0.0:
		end_match_draw()


func win(winner: DuelAgent) -> void:
	winner.add_reward(1.0, WON)
	opponent_of(winner).add_reward(-1.0, LOST)
	end_match(winner)


func opponent_of(agent: DuelAgent) -> DuelAgent:
	return blue if agent == red else red
```
<!-- /snippet -->

</details>

<details>
<summary>The agent</summary>

<!-- snippet: self_play.whole_agent -->
```gdscript
class_name DuelAgent
extends RLAgent2D
## Runs along a line for a coin, against another agent that wants the same coin.

const STEP := 10.0

static var TO_COIN := RLObservationKey.scalar(&"to_coin", -DuelArena.LENGTH, DuelArena.LENGTH)
static var TO_OPPONENT := RLObservationKey.scalar(&"to_opponent", -DuelArena.LENGTH, DuelArena.LENGTH)


class Actions:
	extends RLActionSet
	var move := RLChoice.new(3)


var act := Actions.new()

@onready var arena := RL.environment_of(self) as DuelArena


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, arena.coin - position.x)
	obs.add(TO_OPPONENT, arena.opponent_of(self).position.x - position.x)


func _on_actions() -> void:
	run(act.move.value - 1)


## A slow bot to train against: it runs to the coin, but rests half of the time.
func _heuristic() -> void:
	act.move.value = 1 + int(signf(arena.coin - position.x)) * arena.rng.randi_range(0, 1)


func run(direction: int) -> void:
	position.x = clampf(position.x + direction * STEP, 0.0, DuelArena.LENGTH)
```
<!-- /snippet -->

</details>

---

**Next:** [Train two sides](../guides/train-two-sides.md) · [Matches and teams](matches-and-teams.md) · [Algorithms](algorithms.md) · [Multi-process training](multi-process.md)
