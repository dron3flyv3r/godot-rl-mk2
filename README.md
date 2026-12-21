# GodotRL

Reinforcement learning for Godot: train, run and ship agents entirely inside the editor.

Reinforcement learning (RL) teaches a program by trial and error: it tries actions, gets a reward when they go well, and
slowly learns to pick the actions that earn the most reward. With GodotRL you add an agent node to your game, write what
it sees, what it can do and what it is rewarded for, and train it from the editor's **Train** menu. No Python and no
outside tools are needed.

- Agents in 2D and 3D (`RLAgent2D`, `RLAgent3D`), with sensors that see for them.
- Training with PPO, A2C or SAC, many copies of a scene at once, and curricula that teach a hard task in easy lessons.
- Live charts while training, and a page of past runs to compare.
- Trained models play in the standard build of Godot and on the web.

## Requirements

- Godot 4.8 or later.
- The .NET build of Godot to train. Training runs in C#. A trained model also plays in the standard build and on the web.

## Install

1. Copy the `addons/godot_rl` folder into your project's `addons` folder.
2. Turn the plugin on: **Project > Project Settings > Plugins**, tick **GodotRL**. A **GodotRL** tab appears at the top
   of the editor, and a **Train** menu at the top right.
3. If your project has no `.csproj` file yet, make one: **Project > Tools > C# > Create C# solution**.
4. Open the `.csproj` file in a text editor and add these lines inside `<Project>`. They build the training core as a
   library of its own, always optimized.

<!-- snippet: install.csproj_core -->
```xml
<ItemGroup>
  <Compile Remove="addons/godot_rl/core/**" />
  <ProjectReference Include="addons/godot_rl/core/GodotRL.Core.csproj" />
</ItemGroup>
```
<!-- /snippet -->

5. Build the C# project with the **Build** button (the hammer at the top right of the editor).

A game that only plays a trained model needs no .NET, also on the web.
[Shipping a model](docs/gamedev/11-shipping-a-model.md#7-ship-to-any-platform-including-the-web) shows which parts to copy.

## Learn

- [Game developer guide](docs/gamedev/README.md): start here. From an empty scene to a trained agent in your game.
- [Research guide](docs/research/README.md): extend GodotRL (algorithms, layers, value kinds, callbacks, modules, editor
  views) or drive training from C#.

## License

MIT. See [LICENSE](LICENSE).
