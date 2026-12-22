namespace Maldact.CLI.Commands.Server;

/// <summary>The steps of starting a server.</summary>
public enum ServerStartStep { LoadingConfiguration, LoadingCertificate, LoadingArtifact, CreatingInferenceEngine, BindingListeners }
