# Changelog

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
