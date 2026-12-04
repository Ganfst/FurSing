namespace FurSing.App.ViewModels;

/// <summary>Resultado de <see cref="GuideRules.Evaluate"/>.</summary>
public sealed record GuideSnapshot(GuideState State, GuideStep CurrentStep, PrimaryAction PrimaryAction);
