using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text.Json;
using Maldact.Backend.ML.ModelParameters;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Packaging;


/// <summary>
/// Saves and loads deployment artifacts: zip files with a trained model and everything needed to run it.
/// </summary>
/// <remarks>
/// An artifact contains <c>model_spec.json</c>, <c>preprocessing_contract.json</c>, <c>consolidator_config.json</c>
/// and <c>weights.bin</c>.
/// </remarks>
public static class ArtifactManager
{
    private const string WeightsFileName = "weights.bin";
    private const string SpecFileName = "model_spec.json";
    private const string ContractFileName = "preprocessing_contract.json";
    private const string ConsolidatorFileName = "consolidator_config.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Writes an artifact to a zip file, replacing any existing file.</summary>
    /// <param name="artifact">The artifact to save.</param>
    /// <param name="outputZipPath">Path of the zip file.</param>
    /// <exception cref="ValidationException">The model specification or preprocessing contract is invalid.</exception>
    public static async Task CreateDeploymentZipAsync(DeploymentArtifact artifact, string outputZipPath)
    {
        ValidateDto(artifact.Specification);
        ValidateDto(artifact.Contract);

        if (File.Exists(outputZipPath)) File.Delete(outputZipPath);

        await using var fileStream = new FileStream(outputZipPath, FileMode.Create, FileAccess.Write);
        using var archive = new ZipArchive(fileStream, ZipArchiveMode.Create);

        await WriteJsonEntryAsync(archive, SpecFileName, artifact.Specification);
        await WriteJsonEntryAsync(archive, ContractFileName, artifact.Contract);
        await WriteJsonEntryAsync(archive, ConsolidatorFileName, artifact.ConsolidatorConfiguration);

        // trained weights barely compress
        var weightsEntry = archive.CreateEntry(WeightsFileName, CompressionLevel.NoCompression);
        await using var weightsStream = weightsEntry.Open();
        await weightsStream.WriteAsync(artifact.Parameters.ToBytes());
    }

    /// <summary>Loads an artifact from a zip file.</summary>
    /// <param name="zipFilePath">Path of the zip file.</param>
    /// <exception cref="FileNotFoundException">The zip file does not exist.</exception>
    /// <exception cref="InvalidDataException">A file is missing from the artifact.</exception>
    /// <exception cref="ValidationException">The model specification or preprocessing contract is invalid.</exception>
    public static async Task<DeploymentArtifact> LoadDeploymentZipAsync(string zipFilePath)
    {
        if (!File.Exists(zipFilePath))
            throw new FileNotFoundException($"Deployment artifact not found at {zipFilePath}");

        await using var fileStream = new FileStream(zipFilePath, FileMode.Open, FileAccess.Read);
        using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read);

        var spec = await ReadJsonEntryAsync<ModelSpecification>(archive, SpecFileName);
        ValidateDto(spec);

        var contract = await ReadJsonEntryAsync<PreprocessingContract>(archive, ContractFileName);
        ValidateDto(contract);

        var consolidatorParams = await ReadJsonEntryAsync<ConsolidatorConfiguration>(archive, ConsolidatorFileName);

        var weightsEntry = archive.GetEntry(WeightsFileName) 
                           ?? throw new InvalidDataException($"Missing {WeightsFileName} in artifact.");
        
        await using var weightsStream = weightsEntry.Open();
        using var ms = new MemoryStream((int)weightsEntry.Length);
        await weightsStream.CopyToAsync(ms);
        var rawBytes = ms.ToArray();

        IModelParameters parameters = spec.Algorithm switch
        {
            ModelSpecification.AlgorithmType.Gru or ModelSpecification.AlgorithmType.Cnn 
                => new TorchModelParameters(rawBytes),
            
            ModelSpecification.AlgorithmType.TreeEnsemble 
                => new TreeModelParameters(rawBytes),
            
            _ => throw new NotImplementedException($"Unsupported algorithm type: {spec.Algorithm}")
        };

        return new DeploymentArtifact
        {
            Specification = spec,
            Contract = contract,
            Parameters = parameters,
            ConsolidatorConfiguration = consolidatorParams
        };
    }

    private static async Task WriteJsonEntryAsync<T>(ZipArchive archive, string entryName, T payload)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        await using var stream = entry.Open();
        await JsonSerializer.SerializeAsync(stream, payload, JsonOptions);
    }

    private static async Task<T> ReadJsonEntryAsync<T>(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName) 
                    ?? throw new InvalidDataException($"Missing {entryName} in artifact.");
        
        await using var stream = entry.Open();
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions) 
               ?? throw new InvalidDataException($"Failed to deserialize {entryName}.");
    }

    /// <summary>Throws if an object violates its data annotations.</summary>
    private static void ValidateDto(object dto)
    {
        var context = new ValidationContext(dto, serviceProvider: null, items: null);
        var validationResults = new List<ValidationResult>();
        
        var isValid = Validator.TryValidateObject(dto, context, validationResults, validateAllProperties: true);

        if (isValid) return;
        var errors = string.Join(" | ", validationResults.Select(r => r.ErrorMessage));
        throw new ValidationException($"Artifact Integrity Check Failed for {dto.GetType().Name}: {errors}");
    }
}