namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>What a launcher needs to know about the run besides one worker's own arguments: the scene, the project folder and the physics rate.</summary>
public sealed record WorkerLaunchContext(string Scene, string Project, int PhysicsTicksPerSecond);
