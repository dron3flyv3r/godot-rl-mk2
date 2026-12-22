# GodotRL

Reinforcement learning for Godot: train, run and ship agents entirely inside the editor.

## Start

- [Basic setup](start/basic-setup.md): the steps every RL project takes, whatever the game.

## The game side

- [Agents](systems/agents.md): the node that sees, decides and acts.
- [Environments and episodes](systems/environments-and-episodes.md): start, end and reset an attempt.
- [Observations](systems/observations.md): what the agent sees.
- [Sensors](systems/sensors.md): nodes that observe for the agent.
- [Actions](systems/actions.md): what the agent can do.
- [Rewards](systems/rewards.md): what the agent learns to collect.

## Training

- [Behaviors and models](systems/behaviors-and-models.md): train, play yourself, or play a trained model.
- [Academy and training](systems/academy-and-training.md): run, watch and stop training.
- [Algorithms](systems/algorithms.md): PPO, A2C, SAC and your own.
- [Curriculum](systems/curriculum.md): from easy to hard, lesson by lesson.
- [Multi-process training](systems/multi-process.md): train on more cores.

## Going deeper

- [Networks and layers](systems/networks-and-layers.md): design the network in code.
- [Training loop and modules](systems/training-loop-and-modules.md): callbacks, modules and training from C#.
- [Editor and debugging](systems/editor-and-debugging.md): the GodotRL screen, Check scene and diagnostics.

## Guides

- [Game developer guide](gamedev/README.md): from an empty scene to a trained agent in your game.
- [Research guide](research/README.md): extend GodotRL or drive training from C#.
