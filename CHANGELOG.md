# Changelog

## Unreleased

## 0.3.1

Two new tools on the Tools tab: one checks what your agent sees, the other tells you whether two models really play differently.

### New

- **Check what your agent sees.** **Observations** on the Tools tab reads a recording and says what looks wrong: a value that is not a number, never changes,
  is stuck at the end of its range or uses little of it. See [When it does not
  learn](docs/guides/when-it-does-not-learn.md#the-agent-does-not-see-what-it-needs).
- **Compare models.** **Play results** shows success rate, reward, length and actions of one or more recordings, and names a difference only when it is
  larger than luck explains. See [Compare two models](docs/guides/compare-two-models.md).
- **Record whole episodes.** **Stop after** in the Record dialog, and `RLRecordOptions.episodes`, end a recording after a number of episodes.
- **More for your own tools**: the results `BigNumber`, `Ranges`, `BarGroups` and `Shares`, histograms and colors in table cells,
  `[Input(StartsWith = 1)]`, and your own checks and measures in the two new tools. See [Write a tool](docs/guides/write-a-tool.md).

### Changed

- **Runs you turn off stay off** in the charts, also after a reload. One square beside **Filter runs** turns all of them off or on.
- **Recordings name the run their model is from**, so two that are both called `best` can be told apart. Older recordings still open. They
  show the values the network saw, not those of the game.

## 0.3.0

Agents can now learn from pictures: a grid of the things around them, or a camera.

### New

- **Grid sensors.** `RLGridSensor2D` and `RLGridSensor3D` show an agent which cells around it hold a wall, a coin or an enemy. They see
  bodies, areas, tile maps and grid maps, and also train headless and with workers. See [Add a grid
  sensor](docs/systems/sensors.md#add-a-grid-sensor).
- **Camera sensors.** `RLCameraSensor2D` and `RLCameraSensor3D` give an agent a small picture of the game, in color or grayscale, with its last
  pictures if you want. `get_picture()` gives you what the agent saw, to show it in the game. All cameras are drawn together. Training with one needs a window and runs in one process, and a decision is slow in a
  game without .NET. See [Add a camera](docs/systems/sensors.md#add-a-camera).
- **Image observations.** `RLObservationKey.image()` declares a picture of your own, with values from 0 to 1. Training keeps it as bytes, a
  quarter of the memory. See [Give it a picture](docs/systems/observations.md#give-it-a-picture).
- **Tools tab.** Every run and model has a toolbox. **Weights** shows how each layer's weights are spread, and **Training health** warns
  when a run goes wrong and says what to try. See [Look into a run or a model](docs/systems/editor-and-debugging.md#look-into-a-run-or-a-model).
- **See why an agent acts as it does.** **Record…** on the Tools tab plays a scene with your model and writes down what the agent saw and did.
  **Input attribution** then shows which part of the picture, or which observations, decided each action, and **Filters** what the image
  layers of a network react to. See [Why did the agent do that?](docs/guides/why-did-the-agent-do-that.md)
- **Play any model from the Models page**, also one the scene does not use yet, when the scene has agents of its behavior.
- **Your own tools.** One C# class adds an analysis or an export to the Tools tab, with options, charts, pictures, file buttons and, if
  you want, a page of your own. It can show on the Charts tab too. See [Write a tool](docs/guides/write-a-tool.md).
- **Sensors can share slow work.** `_prepare()` runs on every sensor before any of them writes, and `_needs_rendering()` says that a sensor
  reads drawn pixels. See [Share slow work between sensors](docs/systems/sensors.md#share-slow-work-between-sensors).

### Changed

- **Agents decide much faster in a game with .NET**, which now runs networks in C#, as training does: about 0.1 ms instead of 60 ms for a 64
  by 64 color picture, and 0.006 ms instead of 0.12 ms for a small network. Models need no new export. A game without .NET plays as
  before. See [Run a model yourself](docs/systems/behaviors-and-models.md#run-a-model-yourself).
- **Networks with image layers learn six to seven times as fast** (`RLConvNetwork`, `RLConv2D`), measured on a laptop with 16 cores. The
  result is the same for any number of cores.
- **All agents that decide in the same tick see the same moment.** Every agent now begins its episode before any of them observes.
- **Check scene** opens a window, and **Train headless** is greyed out, for a scene with a sensor that reads drawn pixels.
- **A run ends as failed when its steps cannot be used**, such as an action mask that allows no choice or an image outside 0 to 1. It names the
  problem and saves the model. With several cores the learner names it too, no worker is restarted, and other behaviors train on.
- **A checkpoint can be larger than 2 GB**, as one of a SAC run with **Save Replay** and pictures is. Checkpoints saved by older versions
  still load; an older version does not load new ones.
- The **Agent** dock shows an image as one line with its size.

### Fixed

- **The Output panel shows what a game started from the Train menu prints**, while it runs: progress, warnings, errors in red, and the lines
  of its workers. It stayed empty before.

### If you extend GodotRL in C#

- **The CPU function of an `OpKind.Map` or `OpKind.Binary` may now run on parts of a tensor from several threads.** Each output may depend
  only on the input at its own place. See [Write a layer](docs/guides/write-a-layer.md#9-go-down-a-level-ops).
- **Stored steps keep images as bytes.** Make the table of your own store with `StepTable.Stored`, and read observations with `ReadRow`,
  `ReadRows` or `Tensor`. Code that reads an image in place stops with `steps.images_as_bytes`. Nothing changes for observations without
  images.
- **`ObservationTransform.KeepsImages`** says that your transform leaves images alone, which saves a second check of them.
- The learner and its workers speak a new version of the wire protocol (7), so they must run the same version of the plugin.

## 0.2.2

### Fixed

- **A game exported from the .NET editor no longer crashes when it starts.** Versions 0.2.0 and 0.2.1 have this fault. Exports without .NET
  were not affected. Update the plugin and export the game again; models and scenes stay as they are.

## 0.2.1

Fixes for what gets in the way first: lost runs, silent crashes, and a setting with a misleading name.

**Read [Upgrading from 0.2.0](#upgrading-from-020) before you update a project.**

### New

- **Export without .NET.** Export a game with trained agents to the web, or to any other preset, straight from the .NET editor:
  **Project > Tools > GodotRL: Export without .NET…**. You no longer copy files to a second project. It needs the standard Godot of
  the same version. See [Ship your game, also to the web](docs/systems/behaviors-and-models.md#ship-your-game-also-to-the-web).
- **Checkpoints during a run.** A run saves one every 10 minutes, so you can resume it after a crash. Change the time in
  **Checkpoint Every** on the academy; 0 turns it off. **Keep Checkpoints** says how many of the newest are kept: 5.
- **Long-term checkpoints.** Every 90 minutes of training (**Long Term Every**), a run saves a checkpoint that is never deleted. Going on
  from one starts a new run and leaves the old one as it is.
- **A crash shows what the game printed.** When a game started with **Train** crashes or cannot start training, a dialog shows its last lines
  with the errors in red, and names the checkpoint to go on from. **Copy Output** copies the output. See
  [When a launch fails](docs/systems/editor-and-debugging.md#when-a-launch-fails).
- **A warning when no episode ends.** A run says so after 100,000 steps without one finished episode
  (`training.no_episode_ended`). **Check scene** mentions it too.
- **Scenes are brought up to date when you open them.** The editor moves values saved under an old name and asks you to save the
  scene. It moves Max Steps in this version.

### Changed

- **Max Steps is now Max Decisions** (`max_decisions`), because that is what it counts.
- **Time Scale counts only while something trains.** A scene you play for fun runs at normal speed, also with an academy in it. It now
  multiplies the game's own `Engine.time_scale` instead of replacing it.

### Fixed

- **Training starts on Windows.** Nothing in the **Train** menu worked there: Windows took the quotes out of the arguments a run is started
  with, so the game reported that the command line names no scene (`launch.no_scene`).
- A resumed run no longer counts the time before the resume twice.
- Run folder paths no longer mix `\` and `/` on Windows.
- `--rl-scene=res://train.tscn` works on the command line without extra quotes.
- A checkpoint that cannot be written, on a full disk for example, no longer ends the run. It gives a warning
  (`checkpoint.not_written`).
- Letters such as ø and é in the game's output no longer turn into question marks now and then.

### Upgrading from 0.2.0

- **Open and save each scene that sets Max Steps on an agent.** The value moves to Max Decisions by itself, and the Output
  panel names the scene. Games play an old scene with the right limit until then, but the next version no longer reads the
  old name. An instance of a scene you have not opened yet shows 0 in the Inspector.
- **Rename `max_steps` to `max_decisions` in your scripts.** The old name still works in a running game in this version. In an
  editor (`@tool`) script it always reads -1.
- **Animation tracks and tweens on `max_steps`** need the new name too. Opening the scene does not change them.
- **In an Agent dock section of your own, `state.max_steps` is now `state.max_decisions`.**
- **If you ran a game faster with the academy's Time Scale without training**, set `Engine.time_scale` yourself.

## 0.2.0

Agents can now train together and against each other. This version also reports many mistakes that used to go unnoticed.

**Read [Upgrading from 0.1.0](#upgrading-from-010) before you update a project.**

### New

- **Matches and teams.** Several agents play one match, alone or in teams (`RLTeam`). A match has a result, and an agent can
  sit out, join later, pause or hand over its role. See [Matches and teams](docs/systems/matches-and-teams.md).
- **Team training.** MA-POCA (`RLPocaConfig`) and MAPPO (`RLMappoConfig`) teach a team that shares its reward. Team sensors
  (`RLTeamSensor2D`, `RLTeamSensor3D`) let an agent see the others.
- **Self-play.** Add an `RLSelfPlay` node and agents train against older versions of themselves, with an Elo rating. The
  **Matches** tab shows the rating and the saved versions. You can play against a version, or export several as difficulty
  levels. See [Self-play](docs/systems/self-play.md).
- **Turn-based games.** Agents can decide only when asked, and `RLTurnOrder` gives them turns. See
  [Turn-based games](docs/systems/turn-based-games.md).
- **Start from a model.** `RLStartFromModel` begins a run with what an older model learned, even when the agent now sees more.
  See [Start from a trained model](docs/systems/start-from-a-model.md).
- **Several behaviors over several processes.** Behaviors that differ can train in the same multi-process run.
- **Spread Decisions.** A setting on the behavior, off by default. In a finished game with many agents, they take turns
  deciding instead of all deciding in one tick. See [Many agents in one scene](docs/guides/ship-a-model.md#many-agents-in-one-scene).
- **New documentation.** One page per system, and guides for whole examples. Start at [the overview](docs/README.md).

### Mistakes that are now reported

- A model whose choice options were renamed or reordered is refused (`binding.choice_options`). It used to play the wrong
  actions.
- An agent that writes its observations in another order than before stops deciding (`agent.observation_changed`).
- A value of the wrong size for its observation key is refused (`observation.bad_value`).
- `RL.add_reward()` and the other `RL` functions warn once when the node has no agent (`rl.no_agent`).
- **Check scene** fails when training itself breaks, not only when the scene does.

### Fixed

- `reward/<name>` charts count every episode, also those in which the source paid nothing.
- Two reward sources with the same name are added together. One of them used to be lost.
- Runs over several processes no longer count reward totals twice.
- A worker process no longer misses the learner's last message when a run ends. It could stop with a "lost its learner" error.
- GDScript reaches the optimizer through a typed variable: `ppo.Optimizer.LearningRate = 0.001`.
- A new `RLStreamSteps` has the same **Max Policy Lag** as an empty **Sync**: 8. It was 4.
- `training.callback_failed` no longer says that the run stopped. In a game, training goes on.
- The docs said that a run with workers does not always repeat. It does, when both **Workers** and **Copies Per Worker** are fixed. Our
  test had left the copies on **Auto**, which picked another number each time. See
  [Repeat a run with workers](docs/systems/multi-process.md#repeat-a-run-with-workers).

### Upgrading from 0.1.0

Build the C# project again after you replace the plugin. Then check these:

- **`RLArenaCopies`: `play_behavior` is now `play_behaviors`, a list.** A scene saved with 0.1.0 loses the value, and an empty
  list trains every behavior in the copies. Set it again if you used it. In code, `training_behavior` is now
  `training_behaviors`.
- **Enums have an `RL` prefix**, so they no longer clash with the names in your game. Change the name in your scripts; the
  values are the same.

  | 0.1.0 | 0.2.0 |
  |---|---|
  | `RLMetric.MetricFormat` | `RLMetric.RLMetricFormat` |
  | `RLMetric.Reduce` | `RLMetric.RLReduce` |
  | `RLMetric.MetricGroup` | `RLMetric.RLMetricGroup` |
  | `RLLessonGoal.Measure` | `RLLessonGoal.RLMeasure` |
  | `RLLessonGoal.Compare` | `RLLessonGoal.RLCompare` |
  | `RLNetwork.Sharing` | `RLNetwork.RLSharing` |
  | `RLConv1D.ConvPadding`, `RLConv2D.ConvPadding` | `RLConv1D.RLConvPadding`, `RLConv2D.RLConvPadding` |
  | `RLDiagnostic.Severity` | `RLDiagnostic.RLSeverity` |

  Editor extensions: `RLRunCard.Column` is now `RLRunCard.RLColumn`.
- **Models with renamed or reordered enum options no longer load.** Give the options their old names and order, or train again.
- **Reward charts can be lower than in 0.1.0**, because they count every episode. A lesson goal on a `reward/<name>` metric is
  harder to reach for the same reason, so lower its threshold if a lesson no longer ends.
- **Your own algorithms:** an Inspector group may not have the name of a setting (`codegen.group_named_like_a_setting`). The 0.1.0
  guide used `Group = "Optimizer"` for the setting `Optimizer`; use `"Optimization"`.

## 0.1.0

First public release.
