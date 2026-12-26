# Changelog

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

### Known issues

- A run over several processes does not always repeat, even with a fixed seed and layout. 0.1.0 has the same problem. Train in one
  process when you need the exact same model again. See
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
