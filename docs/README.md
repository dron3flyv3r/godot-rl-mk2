# GodotRL

Reinforcement learning for Godot: train, run and ship agents entirely inside the editor.

> [!NOTE]
> These pages describe the development version, which can be ahead of the newest release. The
> [changelog](../CHANGELOG.md) lists what is not released yet. For the docs of a release, choose its tag in the branch menu on
> GitHub.

## Start

- [Basic setup](start/basic-setup.md): the steps every RL project takes, whatever the game.

## The game side

- [Agents](systems/agents.md): the node that sees, decides and acts.
- [Environments and episodes](systems/environments-and-episodes.md): start, end and reset an attempt.
- [Matches and teams](systems/matches-and-teams.md): several agents, who wins, and who plays when.
- [Turn-based games](systems/turn-based-games.md): agents that decide when it is their turn.
- [Observations](systems/observations.md): what the agent sees.
- [Sensors](systems/sensors.md): rays, grids, cameras and other nodes that observe for the agent.
- [Actions](systems/actions.md): what the agent can do.
- [Rewards](systems/rewards.md): what the agent learns to collect.

## Training

- [Behaviors and models](systems/behaviors-and-models.md): train, play yourself, or play a trained model.
- [Academy and training](systems/academy-and-training.md): run, watch and stop training.
- [Algorithms](systems/algorithms.md): PPO, A2C, SAC, two for teams, and your own.
- [Curriculum](systems/curriculum.md): from easy to hard, lesson by lesson.
- [Self-play](systems/self-play.md): learn by playing against older versions.
- [Start from a trained model](systems/start-from-a-model.md): begin a new run with an old skill.
- [Multi-process training](systems/multi-process.md): train on more cores.

## Going deeper

- [Networks and layers](systems/networks-and-layers.md): design the network in code.
- [Training loop and modules](systems/training-loop-and-modules.md): callbacks, modules and training from C#.
- [Editor and debugging](systems/editor-and-debugging.md): the GodotRL screen, Check scene and diagnostics.

## Guides: make a game learn

- [Your first agent](guides/first-agent.md): from an empty scene to a trained agent.
- [Design the rewards of a game](guides/design-the-rewards.md): reward areas, penalties and what the agent makes of them.
- [Teach in lessons](guides/teach-in-lessons.md): a task that is too hard at first.
- [Train two sides](guides/train-two-sides.md): hiders against a seeker, and then you play against it.
- [Train faster](guides/train-faster.md): more copies, more cores, cheap pictures, and a fair test of the result.
- [When it does not learn](guides/when-it-does-not-learn.md): find out what is wrong and fix it.
- [Why did the agent do that?](guides/why-did-the-agent-do-that.md): record it, and see what each decision was based on.
- [Compare two models](guides/compare-two-models.md): is the new one different, or was it luck?
- [Design a network](guides/design-a-network.md): images, memory and modules of your own.
- [Ship a model](guides/ship-a-model.md): play a trained agent in the finished game.

## Guides: extend GodotRL

- [How GodotRL works](guides/how-godotrl-works.md): its parts, and how it finds what you add.
- [Write an algorithm](guides/write-an-algorithm.md): your own loss, config and training step.
- [Write a layer](guides/write-a-layer.md): from its settings to playing it without .NET.
- [Write a value kind](guides/write-a-value-kind.md): observe a type of your own from C#.
- [Write an Academy module](guides/write-a-module.md): steer a whole training run.
- [Write a tool](guides/write-a-tool.md): your own analysis or export on the Tools tab.
- [Extend the editor](guides/extend-the-editor.md): your own numbers on the GodotRL screen.
- [Test an extension](guides/test-an-extension.md): the conformance kits and the real path.

## Reference

- [Diagnostic codes](reference/diagnostic-codes.md): every message, what it means and how to fix it.
- [Multiple processes](reference/multiple-processes.md): how a learner and its workers talk.
