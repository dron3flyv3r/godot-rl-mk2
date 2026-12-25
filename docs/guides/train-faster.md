# Train faster

Spread the training of a heavy game over the cores of your machine, and check that the result is still good.

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)
├── MultiProcess (RLMultiProcess)   ← uses your cores
└── Evaluation (RLEvaluation)       ← a fair test
```

**Steps:** [make the game heavy](#make-the-game-heavy) · [check that cores will help](#check-that-more-cores-will-help) ·
[add workers](#add-workers) · [test fairly](#test-the-agent-fairly) · [repeat a run](#get-the-same-run-again) · [make
pictures cheap](#make-pictures-cheap)

## What you'll build

The coin chase of [Your first agent](first-agent.md), with one extra node that makes every physics tick expensive:

```text
HeavyCoinChase (the coin chase)   Training (RLAcademy)               Seed: 1234, Time Scale: 16
├── Field, Coin, Player           ├── Arenas (RLArenaCopies)         Scene: heavy_coin_chase.tscn, Copies: 16
│   └── Agent (RLAgent2D)         │                                  Spacing: 450
└── GameLoad (Node)               ├── Camera (Camera2D)
                                  ├── StopAtReward (RLStopAtReward)  Reward: 1.2
                                  ├── MultiProcess (RLMultiProcess)
                                  ├── Evaluation (RLEvaluation)
                                  └── WorkerLog (Node)
```

## Make the game heavy

Make an inherited scene, `heavy_coin_chase.tscn`, from `coin_chase.tscn` (**Scene > New Inherited Scene**). Add a `Node`
named `GameLoad` with a script that extends `Node` and holds the lines below, and set the **Scene** of `Arenas` to the new
scene. `GameLoad` stands in for the physics and scripts of a bigger game:

<!-- snippet: more_cores.game_load -->
```gdscript
@export var work_per_tick := 12000

var _sink := 0.0


func _physics_process(_delta: float) -> void:
	for i in work_per_tick:
		_sink += sqrt(float(i))
```
<!-- /snippet -->

The plain coin chase trains in seconds in one process, so more cores could not help it. To see this with real physics
instead, try the `crate_push_3d` sample in the GodotRL repository.

## Check that more cores will help

Choose **Train > Check scene**. When most of each step is spent in the game and cores sit idle, it says so:

> 100% of each step is spent in the game and 26 of 28 cores are idle; training with workers could be faster.
> [multiprocess.suggest_workers]

Without that line, make [one process faster](when-it-does-not-learn.md#training-is-slow) first.

## Add workers

Add an [RLMultiProcess](../systems/multi-process.md#add-the-node) node under the academy and leave it on **Auto**. Then
click **Train headless**.

The first run [measures a layout](../systems/multi-process.md#let-auto-pick-the-layout) (how many workers, with how many
copies each) before it trains. Later runs start at once. Follow it on the run's
[Workers tab](../systems/multi-process.md#watch-the-workers).

To print when a worker joins or is lost, add a `Node` named `WorkerLog` with a script that extends `Node` and holds the
lines below. Set its **Multi Process** to the `MultiProcess` node:

<!-- snippet: more_cores.worker_log -->
```gdscript
@export var multi_process: RLMultiProcess


func _ready() -> void:
	multi_process.WorkerJoined.connect(func(id: int) -> void: print("worker %d is in" % id))
	multi_process.WorkerLost.connect(func(id: int, reason: String) -> void: print("worker %d was lost: %s" % [id, reason]))
```
<!-- /snippet -->

## Test the agent fairly

Training episodes include random tries. An [evaluation](../systems/academy-and-training.md#test-the-agent-while-it-trains)
plays the agent as it is, and its reward then decides when to stop. Add an `RLEvaluation` node under the academy:

```text
Evaluation (RLEvaluation)
    Every               5      after every 5 updates of the agent
    Episodes            20
    Max Episode Steps   200
```

It is another measure, so set the goal again. Here training episodes reached about 1.45 while evaluations stayed near 1.26,
so **StopAtReward** is 1.2.

## Get the same run again

After one measured run, press **Fix this layout** on the node, and keep the **Seed**:

```text
Training (RLAcademy)              Seed: 1234
└── MultiProcess (RLMultiProcess)
        Workers             Fixed
        Copies Per Worker   Fixed
```

Two such runs should write the same `model.rlmodel`, byte for byte.

> [!WARNING]
> With workers this does not always work yet. Train in one process when you need the exact same model again. See
> [repeat a run with workers](../systems/multi-process.md#repeat-a-run-with-workers).

## Make pictures cheap

An agent that sees through a [grid or a camera](../systems/sensors.md#add-a-grid-sensor) usually spends its time in learning,
not in the game. More cores for the game then do not help, and a camera cannot use workers at all. Look at the **Update
time** chart of the run: the steps per second do not count the time an update takes.

To make updates cheaper, change these one at a time, from the top:

- **A smaller picture.** Half the width and height is a quarter of the pixels. **Grayscale** is a third of the numbers of
  color. A grid is smaller still.
- **A bigger batch.** Raise **Batch Size** from 64 to 256, which uses more cores at once. The agent then makes fewer, larger
  steps, so check that it learns as well.
- **One pair of eyes.** Set **Sharing** to `SHARED` on the
  [network](../systems/networks-and-layers.md#let-the-actor-and-the-critic-share-layers).
- **Fewer passes.** PPO looks at each step 10 times. Lower **Epochs** to 4.

What that gave for 6,144 steps of PPO, three updates, with a 64 by 64 picture of 3 numbers a pixel and `RLConvNetwork`:

- As it comes: about 27 seconds.
- With **Sharing** `SHARED`: about 15 seconds.
- And **Batch Size** 256: about 10 seconds.
- And **Epochs** 4: about 7 seconds.
- A 20 by 20 grid with two groups instead, with every setting as it comes: about 4 seconds.

These times are from a laptop (Core Ultra 7 155H) and leave out the drawing. They say nothing about how well the agent learns
with each setting, so compare the rewards too.

<details>
<summary><b>Read more:</b> memory and drawing</summary>

Training keeps pictures as bytes: a 64 by 64 color picture is 12 KB. SAC keeps each step with the next picture as well, so its
**Capacity** of steps decides the memory. One run can keep about 174,000 steps of this size; with more, it says
`replay.capacity_lowered`.

100 cameras of 64 by 64 took about 24 ms for each decision of all of them, with an RTX 4060 laptop. Shadows were a quarter of
it. See [train with a camera](../systems/sensors.md#train-with-a-camera).

</details>

## What you see

On a machine with 28 cores, in rounded numbers. Yours will differ.

- One process ran about 1,000 steps a second and reached the goal in about 25 seconds.
- The first run with workers measured for about 25 seconds, then trained in about 5.
- The next run started at once, at about 9,000 steps a second.

---

**Next:** [Multi-process training](../systems/multi-process.md) · [Ship a model](ship-a-model.md) ·
[When it does not learn](when-it-does-not-learn.md)
