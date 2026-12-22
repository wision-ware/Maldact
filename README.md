# Maldact

**MAchine Learning DAta Classification Tool**

Maldact detects labeled events in multichannel time series, such as sensor recordings. You describe your data and model in JSON files, train on labeled recordings, and get a single deployment file. A server then runs that file on live streams or recorded files and returns each event with its class, start, end, and score.

- **Models:** GRU and 1D convolutional networks (TorchSharp), random forests and gradient-boosted trees (ML.NET).
- **Preprocessing:** imputation, smoothing, normalization, rescaling, resampling, FFT, and reshaping. The same steps run in training and on the server.
- **Interface:** one command-line tool, `maldact`, for everything from processing a dataset to querying results.

## How it works

```
raw recordings ──► dataset process ──► model train ──► artifact.zip ──► server start
                                                                            ▲   │
                                                     maldact stream ────────┘   └────► maldact results
```

1. `dataset process` runs your recordings through the preprocessing pipeline.
2. `model train` trains the model, then tunes the **consolidator**, the part that turns per-frame probabilities into events. It saves everything the server needs in one zip file.
3. `server start` loads that file. Clients stream raw data to it and query the detected events.

Four JSON files control this:

| File | Describes | Used by |
| --- | --- | --- |
| [Preprocessing contract](docs/configuration.md#preprocessing-contract) | Input format and preprocessing steps | `dataset process` |
| [Model specification](docs/configuration.md#model-specification) | Algorithm, window, and hyperparameters | `model train` |
| [Training configuration](docs/configuration.md#training-configuration) | Epochs, batches, device, and tuning | `model train` |
| [Server configuration](docs/configuration.md#server-configuration) | Access keys | `server start` |

## Installation

Release binaries are self-contained and need no other software.

To build from source, install the .NET 10 SDK and run:

```bash
dotnet publish Maldact.CLI -c Release -o out
./out/maldact --help
```

The projects target .NET 8, so running this build also needs the .NET 8 runtime.

## Quick start

These commands assume that you have a dataset and the four configuration files. The [tutorial](docs/getting-started.md) goes through the same steps with generated data and complete example files.

```bash
# Register the configuration files, so that later commands find them
maldact config set preprocessing-contract contract.json
maldact config set model-specification model.json
maldact config set training-configuration training.json
maldact config set server-configuration server.json
maldact config list

# Preprocess the dataset, then train a model
maldact dataset process ./dataset
maldact model train ./dataset/processed ./artifact.zip

# Serve the model: control port 5000, streaming port 5001
maldact server start 5000 5001 ./artifact.zip
```

In a second terminal:

```bash
maldact connect 127.0.0.1 5000 my-access-key
maldact stream -f recording.bin
maldact results query
```

In scripts and CI, pass the files with `--contract`, `--model-spec`, `--train-config`, and `--config` instead of registering them, because the registration is shared by all processes of a user. For the same reason, pass `--host`, `--port`, and `--key` to the client commands instead of running `connect`.

## Documentation

- [Tutorial](docs/getting-started.md): from generated data to detected events
- [Dataset format](docs/dataset-format.md): recordings and the `dataset.json` manifest
- [Configuration](docs/configuration.md): every field of the four JSON files
- [Command reference](docs/cli.md): every command and option
- [Architecture](docs/architecture.md): projects, inference pipeline, and network protocol

## Known limitations

These are gaps in version 1.0.0, not intended behavior.

**Training**

- A `resampling` step makes training fail or misaligns the labels, because the processed manifest keeps the original sample rate. Resample recordings before you import them.
- `batchesPerEpoch` must be set, and `consolidationAlgorithms` must not be `none`. Otherwise, training fails, in the second case only after the model has been trained.
- Tree ensembles need at least two classes. Windows without an event are labeled as the first class, and `randomSeed` does not reach the tree trainer.
- The CNN `stride` is required but has no effect.
- The default build contains only the CPU version of LibTorch, so `"device": "cuda"` falls back to the CPU without a message.

**Server and client**

- The server accepts connections from the same machine only. To use it remotely, forward both ports, for example with SSH.
- The client accepts any TLS certificate, so it does not verify which server it is talking to. It also saves the access key in plain text.
- Results are kept in memory until they are deleted, the same key starts a new stream, or the server stops. `maxResultBacklogCount` and `maxResultRetentionMinutes` are not enforced yet.
- An event that is still open when the stream ends is not reported.
- `maldact stream` sends data in blocks of 64 KiB, so events in slow live data are reported late. Two channels at 100 Hz fill a block in 82 seconds.

**Commands**

- `results delete` deletes the events, but then reports an error.
- `results query delete` fails with "Unknown command". Use `results delete` instead.
- `results query --min` and `--max` work only with dates, not with offsets in milliseconds.
- Class names that contain spaces can't be used in `results query --filter`.
- Some server errors are reported as "No output to parse from the command execution buffer", for example when a user key runs `server stop`.

## Development

```bash
dotnet build -c Release
dotnet test -c Release --filter "Category!=SaturationStress&Category!=IsolationProfiling"
```

The filter leaves out the long-running load and memory benchmarks.

To generate the API documentation, install Doxygen and Graphviz, then run `doxygen` in `docs`.

## Academic context

Maldact was developed as a bachelor's thesis at the [Faculty of Mathematics and Physics](https://www.mff.cuni.cz/en), Charles University, for scientists at the Department of Space Physics, Institute of Atmospheric Physics of the Czech Academy of Sciences. It aims to make it easy to train and serve time-series models from the command line, without the overhead of enterprise serving frameworks.
