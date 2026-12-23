# Turn-based games

In a board or card game, an agent decides when it is its turn. Add an `RLTurnOrder` under the environment:

```text
TicTacToe (Node)                ← extends RLEnvironment
├── Cross (Node)                   Behavior: player.tres
├── Nought (Node)                  Behavior: player.tres
└── TurnOrder (RLTurnOrder)
```

**On this page you will learn how to:**

- **Basic:** [take turns](#take-turns) · [show only legal moves](#show-only-legal-moves) · [pass a turn](#pass-a-turn) · [train the game](#train-the-game)
- **Advanced:** [play against a person](#play-against-a-person) · [move more than once](#move-more-than-once) · [take turns as a team](#take-turns-as-a-team) · [change the order](#change-the-order) · [ask an agent yourself](#ask-an-agent-yourself)
- **Fix a problem:** [the game stands still](#the-game-stands-still) · [an agent moves out of turn](#an-agent-moves-out-of-turn) · [a player never learns that it lost](#a-player-never-learns-that-it-lost)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Take turns

In the behavior, set **Decision Mode** to **On Request**. The agents now wait until they are asked, and the turn order asks them.

Call `end_turn()` when a player has moved:

<!-- snippet: turns.play -->
```gdscript
func play(player: BoardPlayer, cell: int) -> void:
	cells[cell] = player
	if has_line(player):
		win(player)
	elif not cells.has(null):
		end_match_draw()
	turns.end_turn()
```
<!-- /snippet -->

The next player is asked in the next physics tick. Players that are done or sit out are passed over, and each match begins with the
first player.

> [!NOTE]
> You may call `end_turn()` before or after `end_match()`. The match ends either way.

<details>
<summary><b>Read more:</b> which move a reward counts for</summary>

A decision lasts until the player's next one. So a reward or penalty during the opponent's turn counts for the player's own last
move. That is how an agent learns that its move let the opponent win.

What comes in before a player's first move counts for the episode's reward, but for none of its moves.

</details>

## Show only legal moves

The player sees the board from its own side: 1 for its marks, -1 for the opponent's. Both players can then learn as one. Its mask
rules out the cells that are taken:

<!-- snippet: turns.player -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(CELLS, board.cells.map(_as_seen))


func _write_action_mask() -> void:
	for cell in TicTacToe.SIZE:
		act.cell.forbid_if(board.cells[cell] != null, cell)


func _on_actions() -> void:
	board.play(self, act.cell.value)
```
<!-- /snippet -->

The board must have its full size before the first `_on_reset()`: GodotRL reads what an agent observes before the first match begins.

## Pass a turn

A player without a legal move must not decide: its mask would rule out everything. End its turn as it starts:

<!-- snippet: turns.pass -->
```gdscript
func _on_turn_started(_who: Node) -> void:
	if not cells.has(null):
		turns.end_turn()
```
<!-- /snippet -->

`end_turn()` takes back the question, so the player does not move. This also works for a clock: call it when the time is up.

## Train the game

Train it like any other match, with [self-play](self-play.md):

```text
Training (RLAcademy)
├── Boards (RLArenaCopies)      Scene: tic_tac_toe.tscn, Copies: 64
└── SelfPlay (RLSelfPlay)
```

One player moves at a time, so a board gives one decision per tick, however many players it has. Use many copies.

The example trains for 300,000 steps, which takes less than a minute. Two players that move at random win about 58 of 100 matches
when they begin, and 29 when they come second. The trained agent wins about 90 and 80, and loses only a few.

---

# Advanced

## Play against a person

Pause the person's agent when its turn begins, and resume it once they have chosen:

<!-- snippet: turns.person -->
```gdscript
class_name Person
extends BoardPlayer
## A person at the board: the game waits for their click.

var chosen := 0


func _ready() -> void:
	board.turns.turn_started.connect(func(who: Node) -> void:
			if who == self:
				pause())


func _on_cell_clicked(cell: int) -> void:
	if board.turns.current_player() == self and board.cells[cell] == null:
		chosen = cell
		resume()


func _heuristic() -> void:
	act.cell.value = chosen
```
<!-- /snippet -->

Set the **Mode** of this agent's behavior to **Heuristic**, so `_heuristic()` makes the move. The opponent plays its model in
**Inference**.

## Move more than once

A turn lasts until `end_turn()`. To let the player move again, as after a capture in checkers, call `request_decision()` on it
instead. Each move is a decision of its own.

## Take turns as a team

An [`RLTeam`](matches-and-teams.md#make-teams) takes its turn together: all members decide in the same tick. Call `end_turn()` once,
when the whole team has moved.

For members that move one after the other, list the agents themselves in **Players**.

## Change the order

**Players** lists who takes turns, and in which order. Leave it empty for all sides in the order of the scene.

For an order that changes, extend `RLTurnOrder`. This one draws who begins:

<!-- snippet: turns.order -->
```gdscript
extends RLTurnOrder
## Draws who begins; after that the players alternate.

@onready var rng := RL.rng_for(self)


func _next_turn(current: Node) -> Node:
	if current == null:
		return players[rng.randi_range(0, players.size() - 1)]
	return player_after(current)
```
<!-- /snippet -->

`player_after()` finds the next one that can play, so your rule only says what is special.

## Ask an agent yourself

You do not need a turn order. Any code may call `request_decision()`, for example when an event card is drawn or a unit arrives:

<!-- snippet: agents.on_request -->
```gdscript
func _on_card_drawn() -> void:
	request_decision()
```
<!-- /snippet -->

The environment's `match_started` signal says when a match begins, for a turn system of your own.

---

# Fix a problem

## The game stands still

- `turn.never_ends`: nobody has moved for a minute. Look for a path in `_on_actions()` that does not reach `end_turn()`, such as a move
  that was not allowed.
- `agent.never_asked`: the agent is set to **On Request**, but there is no turn order and nobody calls `request_decision()`.

## An agent moves out of turn

`turn.not_on_request`: the agent decides at a steady rate, so it also moves during the turns of others. Set **Decision Mode** to
**On Request** on its behavior. If the agent overrides it, change it there.

## A player never learns that it lost

Give the penalty before you call `end_match()`. In a later tick the agent's episode is over, and rewards are ignored:

<!-- snippet: turns.win -->
```gdscript
func win(player: BoardPlayer) -> void:
	player.add_reward(1.0, WON)
	opponent_of(player).add_reward(-1.0, LOST)
	end_match(player)
```
<!-- /snippet -->

---

# Reference

## RLTurnOrder

<!-- api: RLTurnOrder -->
**Settings in the Inspector**

- **Players** (`players`): Who takes turns, in this order: agents, their bodies or teams. Empty: every side of the environment, in scene order. A team takes its turn together.

**Functions you override**

- `_next_turn(current: Node) -> Node`: Who comes after `current`. Override it for another order. `current` is null at the start of a match, and when the player who had the turn is gone.

**Functions you call**

- `current_player() -> Node`: The player whose turn it is; null between matches and when nobody can play.
- `end_turn()`: The turn is over: the next player is asked in the next physics tick, and one that has not decided yet no longer does. Call it in `turn_started` to pass.
- `player_after(current: Node) -> Node`: The next one in the order that can play, starting again after the last. For null: the first one, or the one behind a player that is gone. When nobody else can play, it is `current` again. Null when nobody can.

**Signals**

- `turn_started(who: Node)`: A turn begins. `who` is a player: an agent, or a team whose members all decide in this turn.
<!-- /api -->

`request_decision()`, `pause()` and `resume()` are on [Agents](agents.md#reference), and **Decision Mode** is on
[Behaviors and models](behaviors-and-models.md#reference).

## The complete example

<details>
<summary>Tic-tac-toe: the environment</summary>

<!-- snippet: turns.whole_board -->
```gdscript
class_name TicTacToe
extends RLEnvironment
## Three in a row wins. The two players take turns.

const SIZE := 9
const LINES: Array[Array] = [
	[0, 1, 2], [3, 4, 5], [6, 7, 8],
	[0, 3, 6], [1, 4, 7], [2, 5, 8],
	[0, 4, 8], [2, 4, 6],
]

static var WON := RLRewardSource.new(&"won")
static var LOST := RLRewardSource.new(&"lost")

@export var turns: RLTurnOrder
@export var cross: BoardPlayer
@export var nought: BoardPlayer

## Who owns each cell; null while it is empty.
var cells := _empty_board()


func _on_reset() -> void:
	cells = _empty_board()


func play(player: BoardPlayer, cell: int) -> void:
	cells[cell] = player
	if has_line(player):
		win(player)
	elif not cells.has(null):
		end_match_draw()
	turns.end_turn()


func win(player: BoardPlayer) -> void:
	player.add_reward(1.0, WON)
	opponent_of(player).add_reward(-1.0, LOST)
	end_match(player)


func has_line(player: BoardPlayer) -> bool:
	return LINES.any(func(line: Array) -> bool:
			return line.all(func(cell: int) -> bool: return cells[cell] == player))


func opponent_of(player: BoardPlayer) -> BoardPlayer:
	return nought if player == cross else cross


func _empty_board() -> Array[BoardPlayer]:
	var empty: Array[BoardPlayer] = []
	empty.resize(SIZE)
	return empty
```
<!-- /snippet -->

</details>

<details>
<summary>Tic-tac-toe: the player</summary>

<!-- snippet: turns.whole_player -->
```gdscript
class_name BoardPlayer
extends RLAgent
## Puts its mark on an empty cell when it is its turn.

const MINE := 1.0
const EMPTY := 0.0
const THEIRS := -1.0

static var CELLS := RLObservationKey.values(&"cells", TicTacToe.SIZE)


class Actions:
	extends RLActionSet
	var cell := RLChoice.new(TicTacToe.SIZE)


var act := Actions.new()

@onready var board := RL.environment_of(self) as TicTacToe
@onready var rng := RL.rng_for(self)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(CELLS, board.cells.map(_as_seen))


func _write_action_mask() -> void:
	for cell in TicTacToe.SIZE:
		act.cell.forbid_if(board.cells[cell] != null, cell)


func _on_actions() -> void:
	board.play(self, act.cell.value)


func _as_seen(owner_of_cell: BoardPlayer) -> float:
	if owner_of_cell == null:
		return EMPTY
	return MINE if owner_of_cell == self else THEIRS


## A bot that plays anywhere.
func _heuristic() -> void:
	var free := range(TicTacToe.SIZE).filter(func(cell: int) -> bool: return board.cells[cell] == null)
	act.cell.value = free[rng.randi_range(0, free.size() - 1)]
```
<!-- /snippet -->

</details>

---

**Next:** [Matches and teams](matches-and-teams.md) · [Self-play](self-play.md) · [Actions](actions.md)
