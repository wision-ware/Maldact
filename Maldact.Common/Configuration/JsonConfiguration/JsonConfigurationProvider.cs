using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Maldact.Core.Config;

namespace Maldact.Common.Configuration.JsonConfiguration;

/// <summary>Loads a configuration object from a JSON file, validates it, and writes changes back.</summary>
/// <typeparam name="TConfig">The configuration type.</typeparam>
/// <remarks>
/// Property names are matched case-insensitively and enums are read by name. Comments and trailing commas are not
/// accepted. Validation covers the data annotations of the top-level object; nested objects are not checked
/// recursively.
/// </remarks>
public sealed class JsonConfigurationProvider<TConfig> : IConfigurationProvider<TConfig> 
    where TConfig: class, new()
{
    private readonly string _filePath;
    private readonly object _stateLock = new();
    
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }, 
        PropertyNameCaseInsensitive = true
    };
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }, 
        WriteIndented = true
    };

    /// <inheritdoc />
    public TConfig Config { get; private set; }
    
    /// <summary>Loads and validates the configuration at <paramref name="filePath"/>.</summary>
    /// <param name="filePath">Path to the JSON file.</param>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file contains the JSON literal <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The JSON is malformed, or the configuration fails validation.
    /// </exception>
    public JsonConfigurationProvider(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be null or empty.", nameof(filePath));

        _filePath = filePath;
        Config = LoadConfig();
    }

    private TConfig LoadConfig()
    {
        if (!File.Exists(_filePath))
            throw new FileNotFoundException($"CRITICAL: Config file missing at {_filePath}");

        try
        {
            // let other processes keep the file open while we read it
            using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            
            var configInstance = JsonSerializer.Deserialize<TConfig>(stream, ReadOptions) 
                                 ?? throw new InvalidDataException("Configuration file was empty or contained invalid JSON.");

            ValidateState(configInstance, _filePath);
            return configInstance;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Failed to parse JSON configuration at {_filePath}.", ex);
        }
    }
    
    /// <inheritdoc />
    public void Update(TConfig config)
    {
        if (config == null) throw new ArgumentNullException(nameof(config));

        ValidateState(config, "Update Payload");

        lock (_stateLock)
        {
            Config = config;
        }
    }

    /// <inheritdoc />
    public void Flush()
    {
        lock (_stateLock)
        {
            var tempPath = _filePath + ".tmp";
            
            // write to a temporary file first, so a crash mid-write can't corrupt the original
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, Config, WriteOptions);
            }
            
            File.Move(tempPath, _filePath, overwrite: true);
        }
    }

    /// <summary>Throws if <paramref name="config"/> violates its data annotations.</summary>
    /// <param name="config">The configuration to check.</param>
    /// <param name="source">Where the configuration came from, for the error message.</param>
    private static void ValidateState(TConfig config, string source)
    {
        var validationContext = new ValidationContext(config);
        var validationResults = new List<ValidationResult>();

        if (!Validator.TryValidateObject(config, validationContext, validationResults, validateAllProperties: true))
        {
            var errors = string.Join(Environment.NewLine, validationResults.Select(r => $"- {r.ErrorMessage}"));
            throw new InvalidOperationException($"Configuration validation failed for [{source}]:\n{errors}");
        }
    }
}