using System.Text.Json;
using Maldact.Common.Configuration.JsonConfiguration;
using Maldact.Core.Config;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Client.Indexing;

/// <summary>Stores the paths of the registered configuration files in <c>configIndex.json</c>.</summary>
public static class GlobalConfigurationIndexManager
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    
    // computed on every access because tests change the directory
    private static string StateFilePath => Path.Combine(IndexingInvariantManager.GetConfigDirectory(), "configIndex.json");

    /// <summary>Replaces the saved index.</summary>
    /// <param name="newState">The new index, or <see langword="null"/> to delete it.</param>
    public static void SetNewState(ConfigurationIndex? newState)
    {
        if (newState == null)
        {
            Clear();
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(StateFilePath)!);

        using var stream = new FileStream(StateFilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        JsonSerializer.Serialize(stream, newState, Options);
    }

    /// <summary>Loads the saved index.</summary>
    /// <returns>The index, or <see langword="null"/> if there is none or the file is malformed.</returns>
    public static ConfigurationIndex? GetCurrentState()
    {
        if (!File.Exists(StateFilePath)) return null;

        try
        {
            using var stream = new FileStream(StateFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return JsonSerializer.Deserialize<ConfigurationIndex>(stream, Options);
        }
        catch (JsonException)
        {
            return null; // treat a malformed file like a missing one
        }
    }
    
    /// <summary>Loads the registered server configuration.</summary>
    /// <returns>The configuration, or <see langword="null"/> if none is registered.</returns>
    /// <exception cref="FileNotFoundException">The registered file no longer exists.</exception>
    /// <exception cref="InvalidOperationException">The configuration is invalid.</exception>
    public static IConfigurationProvider<ServerConfiguration>? GetServerConfigurationProvider()
    {
        var state = GetCurrentState();
        return state?.ServerConfigurationPath != null ? new JsonConfigurationProvider<ServerConfiguration>(state.ServerConfigurationPath) : null;
    }

    /// <summary>Loads the registered model specification.</summary>
    /// <returns>The specification, or <see langword="null"/> if none is registered.</returns>
    /// <exception cref="FileNotFoundException">The registered file no longer exists.</exception>
    /// <exception cref="InvalidOperationException">The specification is invalid.</exception>
    public static IConfigurationProvider<ModelSpecification>? GetModelSpecificationProvider()
    {
        var state = GetCurrentState();
        return state?.ModelSpecificationPath != null ? new JsonConfigurationProvider<ModelSpecification>(state.ModelSpecificationPath) : null;
    }

    /// <summary>Loads the registered preprocessing contract.</summary>
    /// <returns>The contract, or <see langword="null"/> if none is registered.</returns>
    /// <exception cref="FileNotFoundException">The registered file no longer exists.</exception>
    /// <exception cref="InvalidOperationException">The contract is invalid.</exception>
    public static IConfigurationProvider<PreprocessingContract>? GetPreprocessingContractProvider()
    {
        var state = GetCurrentState();
        return state?.PreprocessingContractPath != null ? new JsonConfigurationProvider<PreprocessingContract>(state.PreprocessingContractPath) : null;
    }
    
    /// <summary>Loads the registered training configuration.</summary>
    /// <returns>The configuration, or <see langword="null"/> if none is registered.</returns>
    /// <exception cref="FileNotFoundException">The registered file no longer exists.</exception>
    /// <exception cref="InvalidOperationException">The configuration is invalid.</exception>
    public static IConfigurationProvider<TrainingConfiguration>? GetTrainingConfigurationProvider()
    {
        var state = GetCurrentState();
        return state?.TrainingConfigurationPath != null ? new JsonConfigurationProvider<TrainingConfiguration>(state.TrainingConfigurationPath) : null;
    }

    /// <summary>Checks whether a file contains a valid configuration.</summary>
    /// <typeparam name="TConfig">The expected type of configuration.</typeparam>
    /// <param name="filePath">The file to check.</param>
    /// <returns><see langword="false"/> if the file is missing, malformed, or fails validation.</returns>
    public static bool Verify<TConfig>(string filePath) where TConfig : class, new()
    {
        try
        {
            _ = new JsonConfigurationProvider<TConfig>(filePath);
        }
        catch (Exception)
        {
            return false;
        }

        return true;
    }
    
    /// <summary>Deletes the saved index.</summary>
    public static void Clear()
    {
        if (File.Exists(StateFilePath)) File.Delete(StateFilePath);
    }
}