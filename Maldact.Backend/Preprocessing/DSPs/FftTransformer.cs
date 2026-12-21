using Maldact.Core.Streaming;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Replaces each timestep with the frequency spectrum of the window that ends there.</summary>
/// <remarks>
/// For each input feature, the output holds the magnitudes of the lowest frequency bins, followed by their phases
/// if enabled. Timesteps before the first full window are filled with zeros.
/// </remarks>
public class FftTransformer : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    /// <inheritdoc />
    public int OutputDimension { get; }

    private readonly int _windowSize;
    private readonly int _frequenciesToKeep;
    private readonly bool _includePhase;
    
    private readonly float[][] _featureBuffers;
    private readonly Complex32[] _reusableFftBuffer; 
    
    private int _bufferPosition;
    private int _bufferCount;

    /// <summary>Creates a transformer.</summary>
    /// <param name="inputDimension">Number of features per timestep.</param>
    /// <param name="windowSize">Window length, in timesteps.</param>
    /// <param name="frequenciesToKeep">
    /// Number of frequency bins to keep, starting from 0 Hz. Must not exceed <paramref name="windowSize"/>.
    /// </param>
    /// <param name="includePhase">Whether to output phases, in radians, in addition to magnitudes.</param>
    public FftTransformer(int inputDimension, int windowSize, int frequenciesToKeep, bool includePhase)
    {
        _windowSize = windowSize;
        _frequenciesToKeep = frequenciesToKeep;
        _includePhase = includePhase;
        InputDimension = inputDimension;
        
        OutputDimension = inputDimension * _frequenciesToKeep * (_includePhase ? 2 : 1);
        
        _reusableFftBuffer = new Complex32[_windowSize];
        _featureBuffers = new float[InputDimension][];
        
        for (int i = 0; i < InputDimension; i++)
        {
            _featureBuffers[i] = new float[_windowSize];
        }
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);
        
        output.Clear(); 

        int outFeaturesPerInput = _frequenciesToKeep * (_includePhase ? 2 : 1);

        for (int t = 0; t < timeSteps; t++)
        {
            int inOffset = t * InputDimension;
            int outOffsetTime = t * OutputDimension;

            for (int f = 0; f < InputDimension; f++)
            {
                _featureBuffers[f][_bufferPosition] = input[inOffset + f];
            }

            _bufferCount = Math.Min(_bufferCount + 1, _windowSize);

            if (_bufferCount == _windowSize)
            {
                for (int f = 0; f < InputDimension; f++)
                {
                    for (int i = 0; i < _windowSize; i++)
                    {
                        int index = (_bufferPosition + 1 + i) % _windowSize;
                        _reusableFftBuffer[i] = new Complex32(_featureBuffers[f][index], 0f);
                    }

                    Fourier.Forward(_reusableFftBuffer, FourierOptions.Matlab);

                    int finalOutOffset = outOffsetTime + (f * outFeaturesPerInput);
                    
                    for (int k = 0; k < _frequenciesToKeep; k++)
                    {
                        output[finalOutOffset + k] = _reusableFftBuffer[k].Magnitude;
                        
                        if (_includePhase)
                        {
                            output[finalOutOffset + _frequenciesToKeep + k] = _reusableFftBuffer[k].Phase;
                        }
                    }
                }
            }

            _bufferPosition = (_bufferPosition + 1) % _windowSize;
        }
    }
}
