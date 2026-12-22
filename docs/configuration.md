# Configuration

Maldact is controlled by four JSON files:

- [Preprocessing contract](#preprocessing-contract): input format and preprocessing steps
- [Model specification](#model-specification): algorithm, window, and hyperparameters
- [Training configuration](#training-configuration): epochs, batches, device, and tuning
- [Server configuration](#server-configuration): access keys

Field names and enum values are not case-sensitive. Comments and trailing commas are not allowed.

## Validation

`maldact config list` and `maldact status` check the top-level fields of the registered files. They do not check nested objects, or whether the files fit together. These rules must hold, or training fails:

- `inputDimension` of the model equals `finalReshaping.targetDimension` of the contract.
- `outputDimension` of the model equals the number of classes in the dataset.
- `inputDimension` and `inputSampleRate` of the contract match the recordings.
- Each preprocessing step has the options object for its type.

## Preprocessing contract

```json
{
  "inputDimension": 4,
  "inputSampleRate": 100.0,
  "pipeline": [
    { "type": "imputation", "imputation": { "method": "forwardFill" } },
    { "type": "smoothing", "smoothing": { "method": "movingAverage", "windowSize": 5 } },
    { "type": "normalization", "normalization": { "method": "zScore", "mean": 0.0, "stdDev": 2.5 } }
  ],
  "finalReshaping": { "method": "strict", "targetDimension": 4 }
}
```

| Field | Type | Description |
| --- | --- | --- |
| `inputDimension` | integer | **Required.** Number of channels in the raw data. |
| `inputSampleRate` | number | **Required.** Sample rate of the raw data, in Hz. |
| `pipeline` | array | Steps, in the order they run. Can be empty. |
| `finalReshaping` | object | **Required.** [Reshaping](#reshaping) after the last step. Use `strict` to only check the dimension. |

Each step has a `type` and an options object. The object has the same name as the type, except for `fourierTransform`, whose options are in `fft`.

A step sees the data as a stream of frames, each with one value per feature. All steps except `reshaping` and `fourierTransform` keep the number of features.

### imputation

Replaces NaN and infinite values.

| Option | Description |
| --- | --- |
| `method` | `forwardFill` repeats the feature's last valid value, or 0 if there is none yet. `zeroFill` uses 0. |

### smoothing

Averages over the most recent frames.

| Option | Description |
| --- | --- |
| `method` | `movingAverage` or `exponentialSmoothing`. |
| `windowSize` | **Required.** Number of frames to average, at least 2. |
| `gamma` | Weight of the newest value in exponential smoothing, from 0.0001 to 1. Defaults to 2 / (`windowSize` + 1). |

### normalization

| Option | Description |
| --- | --- |
| `method` | `minMax` maps `minBound` to 0 and `maxBound` to 1, without clipping. `zScore` subtracts `mean` and divides by `stdDev`. |
| `minBound`, `maxBound` | Bounds for `minMax`, shared by all features. |
| `mean`, `stdDev` | Statistics for `zScore`, shared by all features. |
| `featureMins`, `featureMaxes` | Like `minBound` and `maxBound`, but an array with one value per feature. Used instead of them if set. |
| `featureMeans`, `featureStdDevs` | Like `mean` and `stdDev`, but an array with one value per feature. Used instead of them if set. |

All values are optional. `dataset process` computes the missing ones for each feature from all training recordings, ignoring NaN and infinite values. It stores them in the contract inside `dataset.processed.json`, and `model train` copies that contract into the artifact, so the server scales data exactly as in training. Validation recordings are scaled with the same values, but do not influence them.

A feature that is constant in the training recordings always becomes 0.

> **Upgrading from 1.0.0:** that version computed missing values separately for each chunk of data, so the model saw differently scaled data on the server than in training. Datasets and models made that way are rejected. Run `dataset process` and `model train` again.

### rescaling

Applies a function to every value.

| Option | Description |
| --- | --- |
| `method` | `linear` computes `x * multiplier + offset`, `logarithmic` computes `sign(x) * ln(1 + abs(x))`, and `exponential` computes `e^x`. |
| `multiplier` | Factor for `linear`. Defaults to 1. |
| `offset` | Offset for `linear`. Defaults to 0. |

### fourierTransform

Replaces each frame with the spectrum of the window that ends there. The options object is named `fft`:

```json
{ "type": "fourierTransform", "fft": { "windowSize": 64, "numberOfFrequenciesToKeep": 16 } }
```

| Option | Description |
| --- | --- |
| `windowSize` | **Required.** Window length in frames, at least 2. The output is 0 until the first window is full. |
| `numberOfFrequenciesToKeep` | **Required.** Number of frequency bins to keep, starting from 0 Hz. At most `windowSize`. |
| `includePhase` | Adds the phase of each bin, in radians, after the magnitudes. Defaults to `false`. |

The output has `features × numberOfFrequenciesToKeep` features, or twice as many with `includePhase`.

### reshaping

Changes the number of features per frame.

| Option | Description |
| --- | --- |
| `method` | `strict` fails if the number would change. `truncateOrZeroFill` drops surplus features or adds zeros. `interpolation` interpolates linearly between neighboring features. |
| `targetDimension` | **Required.** Number of features to produce. |

### resampling

Changes the sample rate.

| Option | Description |
| --- | --- |
| `targetHz` | **Required.** New sample rate, in Hz. |
| `aggregationFunctionUsed` | How to combine frames when downsampling: `mean` (default), `min`, `max`, `first`, or `last`. Upsampling interpolates linearly. |

The contract's `inputSampleRate` must equal the dataset's `globalSampleRateHz`. Otherwise, `dataset process` fails.

> **Upgrading from 1.0.0:** Run `dataset process` again for datasets that were processed with a resampling step. Version 1.0.0 stored the wrong sample rate for them, so `model train` now rejects them.

## Model specification

```json
{
  "name": "classifier-gru-v1",
  "algorithm": "gru",
  "inputDimension": 4,
  "outputDimension": 2,
  "windowSize": 50,
  "windowStride": 25,
  "overlapPoolingMethod": "max",
  "gru": { "hiddenSize": 64, "numLayers": 2, "dropout": 0.2 }
}
```

| Field | Type | Description |
| --- | --- | --- |
| `name` | string | **Required.** Name of the model. |
| `algorithm` | string | **Required.** `gru`, `cnn`, or `treeEnsemble`. |
| `inputDimension` | integer | **Required.** Number of features after preprocessing. |
| `outputDimension` | integer | **Required.** Number of classes. |
| `windowSize` | integer | **Required.** Number of frames the model sees at once. |
| `windowStride` | integer | **Required.** Number of frames between the starts of consecutive windows. At most `windowSize` for GRU and CNN. |
| `overlapPoolingMethod` | string | How to combine the predictions of overlapping windows: `max` (default) or `average`. GRU and CNN only. |
| `gru`, `cnn`, or `tree` | object | **Required** for the selected algorithm. |

GRU and CNN models predict every frame. Tree ensembles predict once per window, so `windowStride` also sets the time resolution of their events.

GRU and CNN results are available once no later window covers them. A smaller stride gives each frame more context, but costs more computation.

### gru

| Option | Description |
| --- | --- |
| `hiddenSize` | **Required.** Size of the hidden state. |
| `numLayers` | **Required.** Number of stacked layers. |
| `dropout` | Dropout probability between stacked layers, from 0 to 1. Has no effect with one layer. |

### cnn

```json
{ "channelSizes": [32, 64], "kernelSize": 5, "stride": 1 }
```

| Option | Description |
| --- | --- |
| `channelSizes` | **Required.** Number of output channels of each convolutional layer. |
| `kernelSize` | **Required.** Kernel length, in frames. |
| `stride` | Has no effect yet. The network always uses a stride of 1. |

### tree

```json
{ "ensembleType": "randomForest", "numberOfTrees": 100, "maxDepth": 6 }
```

| Option | Description |
| --- | --- |
| `ensembleType` | **Required.** `randomForest`, or `xgBoost` for gradient-boosted trees. The latter are trained with LightGBM, not with the XGBoost library. |
| `numberOfTrees` | Number of trees per class. Defaults to 100. |
| `maxDepth` | Size of each tree, applied as a limit of 2^`maxDepth` leaves. Defaults to 6. |

One independent classifier is trained per class, each on all training windows. As with GRU and CNN models, events of different classes may overlap, and a window without an event simply gets a low probability for every class, so no background class is needed. A class whose training windows are all negative always gets a probability of 0.

Models trained with version 1.0.0 still load, but keep picking one class per window. Retrain them to get independent classes.

## Training configuration

```json
{
  "maxEpochs": 100,
  "batchSize": 32,
  "batchesPerEpoch": 500,
  "learningRate": 0.001,
  "patience": 10,
  "device": "cpu",
  "consolidationAlgorithms": "all",
  "maxTuningCycles": 100,
  "randomSeed": 42
}
```

| Field | Type | Description |
| --- | --- | --- |
| `maxEpochs` | integer | **Required.** Maximum number of epochs. |
| `batchSize` | integer | **Required.** Number of windows per batch. |
| `batchesPerEpoch` | integer | **Required.** Number of batches per epoch. Windows are picked at random from the training recordings. |
| `learningRate` | number | Learning rate of the Adam optimizer, from 0.000001 to 1. Defaults to 0.001. |
| `patience` | integer | Stop after this many epochs without a lower validation loss. Defaults to 10. |
| `device` | string | `cpu` (default) or `cuda`. Falls back to the CPU if CUDA is not available, which is always the case in the default build. |
| `consolidationAlgorithms` | string | [Consolidators](#consolidators) to try, separated by commas, or `all` (default). |
| `maxTuningCycles` | integer | Maximum number of consolidator candidates to evaluate. By default, all of them. |
| `randomSeed` | integer | Makes training of GRU and CNN models reproducible on the CPU, at the cost of loading data sequentially. |

Tree ensembles ignore `maxEpochs`, `learningRate`, `patience`, and `device`. They train once, on `batchSize × batchesPerEpoch` windows.

The weights with the lowest validation loss are kept, not those of the last epoch.

### Consolidators

The model outputs a probability per class and frame. A consolidator turns these into events. After training, Maldact runs the model on the validation recordings and keeps the consolidator with the best F1 score. A detected event counts as correct if it has the right class and an intersection over union of at least 0.5 with a labeled event.

| Name | An event starts when | An event ends when | Candidates |
| --- | --- | --- | --- |
| `basicAttention` | a frame reaches the threshold | several frames in a row are below it | 25 |
| `slidingWindowHysteresis` | the average over a sliding window reaches an upper threshold | it falls to a lower one | 80 |
| `exponentialHysteresis` | the exponential moving average reaches an upper threshold | it falls to a lower one | 80 |

Candidates are evaluated alternately, one from each algorithm.

## Server configuration

```json
{
  "serverId": "node-prague-01",
  "adminKeys": ["replace-with-a-long-random-key"],
  "userKeys": ["another-long-random-key"]
}
```

| Field | Type | Description |
| --- | --- | --- |
| `serverId` | string | **Required.** Name of the server. |
| `adminKeys` | array | **Required.** Keys that can do everything, including `server stop`. |
| `userKeys` | array | **Required.** Keys that can stream data and read and delete their own results. |
| `maxResultBacklogCount` | integer | Maximum number of results to keep. Defaults to 10000. **Not enforced yet.** |
| `maxResultRetentionMinutes` | integer | Maximum age of a result. Defaults to 60. **Not enforced yet.** |

A key can't be in both lists. Keys must not contain spaces.

Streams and results belong to the key. Give each client that streams at the same time its own key: a key can have only one active stream, and starting a new one discards the results of the previous one.
