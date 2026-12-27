# GodotRL

Reinforcement learning for Godot: train, run and ship agents entirely inside the editor.

![Training a sample in the editor: the Train menu, then live charts until the goal is reached](docs/images/training.gif)

Reinforcement learning (RL) teaches a program by trial and error: it tries actions, gets a reward when they go well, and
slowly learns to pick the actions that earn the most reward. With GodotRL you add an agent node to your game, write what
it sees, what it can do and what it is rewarded for, and train it from the editor's **Train** menu. No Python and no
outside tools are needed.

- Agents in 2D and 3D (`RLAgent2D`, `RLAgent3D`), with sensors that see for them.
- Training with PPO, A2C or SAC, many copies of a scene at once, and curricula that teach a hard task in easy lessons.
- Teams that learn together, and self-play against older versions, with a rating and difficulty levels to export.
- Live charts while training, and a page of past runs to compare.
- Trained models play in the standard build of Godot and on the web.

| Two teams that learned by self-play | A pusher that learned to clear its way |
|---|---|
| ![Two teams of two play football, and one scores](docs/images/football.gif) | ![A ball shoves a crate through loose props onto a green pad](docs/images/crate-push.gif) |

## Requirements

- Godot 4.8 or later.
- The .NET build of Godot to train. Training runs in C#. A trained model also plays in the standard build and on the web.

## Install

1. Get the plugin, in one of these ways:
   - **From the Godot Asset Store:** download the zip and unzip it into your project folder (the one with
     `project.godot`). The files land in `addons/godot_rl`.
   - **From GitHub:** open the [latest release](https://github.com/dron3flyv3r/godot-rl-mk2/releases/latest), download
     **Source code (zip)** and copy its `addons/godot_rl` folder into your project's `addons` folder. The **Code** button
     of the repository gives you the development version instead, which can hold unfinished work.
   - **As a git submodule:** see [below](#install-as-a-git-submodule).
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
[Ship a model](docs/guides/ship-a-model.md#ship-it) shows which parts to copy.

### Install as a git submodule

The plugin sits in the `addons/godot_rl` folder of its repository, so the repository cannot be the `addons/godot_rl`
folder of your project itself. Put it beside your game and link the folder. On Linux or macOS, in your project folder:

```sh
git submodule add https://github.com/dron3flyv3r/godot-rl-mk2.git plugin/godot-rl-mk2
git -C plugin/godot-rl-mk2 checkout v0.3.0
touch plugin/.gdignore
mkdir -p addons
ln -s ../plugin/godot-rl-mk2/addons/godot_rl addons/godot_rl
```

`.gdignore` keeps Godot from importing the plugin a second time. Tell the C# build the same: add this line to the
`<ItemGroup>` of step 4.

<!-- snippet: install.csproj_submodule -->
```xml
<Compile Remove="plugin/**" />
```
<!-- /snippet -->

Commit the link and `.gdignore` with the submodule. On Windows, git makes the link only with symbolic links turned on
(Developer Mode and `git config core.symlinks true`); copying the folder is simpler there.

The `checkout` line picks the newest release. To update, run `git -C plugin/godot-rl-mk2 fetch --tags`, check out the tag
of the new release in the same way, build the C# project again, and commit.

## Learn

- [Your first agent](docs/guides/first-agent.md): start here. From an empty scene to a trained agent.
- [Basic setup](docs/start/basic-setup.md): the steps every project takes, whatever the game.
- [All pages](docs/README.md): one page per system, with the basics, the advanced parts and the full reference, and guides
  for whole examples and for extending GodotRL.
- [Changelog](CHANGELOG.md): what is new, and what to change when you update.

The docs on this page's branch describe the development version. For those of a release, choose its tag in the branch menu.

## Help and ideas

Found a bug, or missing something? [Open an issue](https://github.com/dron3flyv3r/godot-rl-mk2/issues/new/choose).

## Made with Claude

[Claude](https://claude.com), Anthropic's AI model, was used throughout the creation of this plugin: to write and review
code (C# and GDScript), tests and documentation, and to draw the store thumbnail, under the direction of the author.

The plugin itself contains no generative AI and calls no AI service. It trains small neural networks on your own
computer.

## License

MIT. See [LICENSE](LICENSE).
