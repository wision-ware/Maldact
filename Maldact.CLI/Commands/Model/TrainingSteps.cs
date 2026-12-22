namespace Maldact.CLI.Commands.Model;

/// <summary>The steps of loading configurations and data before training.</summary>
public enum PreparationStep { LoadingDataset, CreatingDataLoader }

/// <summary>The steps of saving a trained model.</summary>
public enum SavingStep { WritingArtifact }
