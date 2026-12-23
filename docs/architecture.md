# Architecture

## Projects

| Project | Contents |
| --- | --- |
| `Maldact.Core` | Interfaces, data types, and configuration classes shared by all projects |
| `Maldact.Common` | JSON configuration loading and sample rate calculations |
| `Maldact.Backend` | Preprocessing, training, inference, and the server |
| `Maldact.Client` | Client library and per-user settings |
| `Maldact.CLI` | The `maldact` command-line tool |
| `Maldact.Tests` | Unit and integration tests, load and memory benchmarks |

## Command-line tool

Each command of `Maldact.CLI` gets its services through its constructor. `Composition/` registers them and defines the command tree.

Commands don't write to the console themselves. The view classes in `Rendering/` do, and long operations report their progress to them through `IProgress<T>`. To fail, a command throws an exception. `ErrorHandler` in `Errors/` prints it to standard error and returns exit code 1. Expected errors are thrown as `CliException`.

Code that a client with another interface would need too belongs to `Maldact.Client`. For example, the `stream` command opens its input, but `FloatStreamReader` turns the bytes into blocks of values and `MaldactClient.SendAllAsync` sends them.

## Inference pipeline

Each stream has its own `InferenceEngine` with three stages:

1. **Preprocessing** (`IDataPreprocessor`) runs the steps of the preprocessing contract.
2. **Raw inference** (`IRawInferenceEngine`) collects frames until a window is full, runs the model, and outputs a probability per class. GRU and CNN models output one prediction per frame and merge overlapping windows. Tree ensembles output one prediction per window.
3. **Consolidation** (`IResultConsolidator`) turns the probabilities into events.

All stages keep state between calls, so an engine can't be shared between streams.

Data moves through the stages in a `PipelineChunk`, which holds a block of frames in a pooled buffer. A chunk goes through the states `Initial`, `Preprocessing`, `Inferred`, and `Consolidated`. Every step that changes the data gets a new buffer, and the old one returns to the pool. Spans of an earlier buffer must therefore not be used after the chunk has advanced.

The server reads 64 frames at a time. While one chunk is being processed, the next one is received.

## Deployment artifact

An artifact is a zip file with:

| File | Contents |
| --- | --- |
| `model_spec.json` | Model specification |
| `preprocessing_contract.json` | Preprocessing contract |
| `consolidator_config.json` | Parameters of the tuned consolidator |
| `weights.bin` | Trained parameters, as a TorchSharp state or an ML.NET model |

## Server

`ServerRuntime` listens on two ports. The control port takes text commands, the streaming port takes data. Both use TLS with a self-signed certificate that is created at every start.

Each access key has at most one `StreamingSlot`, which holds the state of its stream and its results. The slot is reserved by the `stream` command, becomes active when the data connection opens, and inactive when it closes. The next `stream` command replaces it.

## Network protocol

### Control connection

The client sends one command per line, encoded as UTF-8 and at most 8192 bytes long. The syntax is that of a command line.

| Command | Purpose |
| --- | --- |
| `authenticate <key>` | Log in. Required once per connection, before any other command. |
| `status` | Get the server's metrics as JSON. |
| `stream` | Reserve a stream. |
| `results latest` | Get the event with the latest start time. |
| `results get <id>…` | Get events by ID. |
| `results delete <id>…` | Delete events by ID. Currently responds with an error even if it succeeds. |
| `results query [--min <time>] [--max <time>] [--filter <class>…]` | Get matching events. |
| `results query delete [--min <time>] [--max <time>] [--filter <class>…]` | Delete matching events. Currently responds with an error even if it succeeds. |
| `stop` | Stop the server. Requires an admin key. |

The response starts with a status line: `OK`, `STREAM`, or `ERROR`, optionally followed by a colon and a message. Longer output follows as a payload:

```
OK
[PAYLOAD START]
[S4020 ms - E10030 ms | C7020 ms] ID a04315a898764af591daa84c7db15939 SCORE 0.993352 RESULT Right
[PAYLOAD END]
```

### Data connection

A successful `stream` command returns the streaming port and a token:

```
STREAM: PORT 5001 TOKEN 0f8fad5b-d9cb-469f-a165-70867728950e
```

The client opens a TLS connection to that port and sends a 32-byte header within 10 seconds:

| Bytes | Contents |
| --- | --- |
| 0–15 | Token, in the byte order of .NET's `Guid.ToByteArray` |
| 16 | Kind of start time: 0 for a date in UTC, 1 for an offset |
| 17–24 | Start time in ticks of 100 ns, as a little-endian 64-bit integer. Dates count from 0001-01-01. |
| 25–31 | Unused |

After the header, the client sends frames as little-endian 32-bit floats. At the end, it sends the TLS message `close_notify`, keeps the TCP connection open, and waits. The server processes the remaining data, saves the results, and answers with one line, `OK` or `ERROR: <message>`, before it closes the connection. If the connection ends without this line, some of the data may not have been processed.

A client that closes the whole connection right after sending can lose data. The server's TLS session tickets are then still unread, so the system resets the connection, and the server drops what it hasn't processed.
