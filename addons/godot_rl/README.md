# GodotRL

Reinforcement learning for Godot: train, run and ship agents entirely inside the editor.

Needs Godot 4.8 or later, and the .NET build of Godot to train. A trained model also plays in the standard build and on
the web.

## Turn it on

1. Tick **GodotRL** in **Project > Project Settings > Plugins**.
2. If your project has no `.csproj` file yet, make one: **Project > Tools > C# > Create C# solution**.
3. Add these lines inside `<Project>` in the `.csproj` file:

<!-- snippet: install.csproj_core -->
```xml
<ItemGroup>
  <Compile Remove="addons/godot_rl/core/**" />
  <ProjectReference Include="addons/godot_rl/core/GodotRL.Core.csproj" />
</ItemGroup>
```
<!-- /snippet -->

4. Build the C# project with the **Build** button (the hammer at the top right of the editor).

## Learn

- [Game developer guide](https://github.com/dron3flyv3r/godot-rl-mk2/blob/main/docs/gamedev/README.md): start here.
- [Research guide](https://github.com/dron3flyv3r/godot-rl-mk2/blob/main/docs/research/README.md): extend GodotRL.

## Made with Claude

[Claude](https://claude.com), Anthropic's AI model, was used throughout the creation of this plugin: to write and review
code (C# and GDScript), tests and documentation, and to draw the store thumbnail, under the direction of the author.

The plugin itself contains no generative AI and calls no AI service. It trains small neural networks on your own
computer.

## License

MIT. See [LICENSE](LICENSE).
