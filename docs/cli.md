# Command reference

Add `--help` to any command to see its options.

| Command | Purpose |
| --- | --- |
| [`config`](#config) | Register configuration files |
| [`dataset process`](#dataset-process) | Preprocess a dataset |
| [`model train`](#model-train) | Train a model |
| [`server`](#server) | Start, inspect, or stop a server |
| [`connect`, `disconnect`, `status`](#connect-disconnect-status) | Manage the connection to a server |
| [`stream`](#stream) | Send data to the server |
| [`results`](#results) | Query detected events |

Results are written to standard output, progress and errors to standard error. Commands return 0 on success and 1 on failure, with these exceptions:

- `stream` also returns 0 if it is cancelled.
- `status` also returns 0 if the server can't be reached.
- `config get` also returns 0 if no file is registered.
- `results delete` returns 1 even if it succeeds.

Registered files and the current connection are saved in `~/.maldact`, or `%APPDATA%\Maldact` on Windows.

## config

Registers configuration files, so that you don't have to pass them to every command.

```bash
maldact config set model-specification model.json    # register a file
maldact config set model-specification null          # remove it
maldact config get model-specification               # print its path
maldact config list                                  # show all files and whether they are valid
```

The types are `preprocessing-contract`, `model-specification`, `training-configuration`, and `server-configuration`. `config set` rejects invalid files. It saves only the path, so later changes to the file take effect.

## dataset process

```
maldact dataset process <directory> [options]
```

Preprocesses a [dataset](dataset-format.md) for training.

| Option | Description |
| --- | --- |
| `-c`, `--contract <file>` | Preprocessing contract to use instead of the registered one. |
| `-o`, `--output <directory>` | Where to write the result. Defaults to `processed` in the dataset directory. |
| `-p`, `--parallelism <n>` | Maximum number of recordings to process at once. Defaults to the number of processors. |

## model train

```
maldact model train <processed dataset> <artifact.zip> [options]
```

Trains a model, tunes a consolidator, and saves both as a deployment artifact.

| Option | Description |
| --- | --- |
| `--model-spec <file>` | Model specification to use instead of the registered one. |
| `--train-config <file>` | Training configuration to use instead of the registered one. |
| `--metrics-log <file>` | Save the loss of every epoch and the score of every consolidator candidate as JSON. |

## server

### server start

```
maldact server start <control port> <streaming port> <artifact.zip> [--config <file>]
```

Serves a model and shows a dashboard. Press **Q** and confirm to stop. All results are lost when the server stops.

`--config` selects a server configuration to use instead of the registered one.

The server accepts connections from the same machine only. To use it from another machine, forward both ports, keeping the streaming port the same on both ends:

```bash
ssh -L 5000:127.0.0.1:5000 -L 5001:127.0.0.1:5001 user@server
```

### server status

Shows the metrics of the [connected](#connect-disconnect-status) server: uptime, active streams, stored results, and estimated memory. `-o`, `--output <file>` saves them as JSON instead.

### server stop

Stops the connected server. Requires an admin key.

## connect, disconnect, status

```bash
maldact connect 127.0.0.1 5000 my-access-key
maldact status
maldact disconnect
```

`connect` logs in to the server's control port and saves the address and key for later commands. The key is saved in plain text.

`status` shows the registered configuration files, the saved connection, and the server's metrics if it can be reached.

`disconnect` deletes the saved connection.

### Connecting without a saved connection

`status`, `server status`, `server stop`, `stream`, and all `results` commands can take the connection as options instead. They then neither read nor change the saved one, so scripts and parallel jobs don't affect each other.

| Option | Description |
| --- | --- |
| `--host <host>` | Host name or IP address of the server. |
| `--port <port>` | The server's control port. Defaults to 5000. |
| `--key <key>` | Access key. |

```bash
maldact stream -f recording.bin --host 127.0.0.1 --port 5000 --key my-access-key
maldact results query --host 127.0.0.1 --port 5000 --key my-access-key
```

`--host` and `--key` must be given together. Other users of the machine may be able to see the key in the process list while a command runs.

## stream

```
maldact stream [-f <file>] [-t <time>]
```

Sends [raw 32-bit floats](dataset-format.md#recordings) to the server, from a file or standard input, until the input ends. It then waits until the server has processed the data, so a `results query` right after it finds all results. If the server can't finish, `stream` fails.

| Option | Description |
| --- | --- |
| `-f`, `--file <file>` | File to send. |
| `-t <time>` | [Time](#times) of the first frame. Defaults to the current time. |

```bash
maldact stream -f recording.bin
./read-sensor | maldact stream
```

> **PowerShell:** Older versions corrupt binary data in pipes. Use `-f` instead.

Data is sent in blocks of 64 KiB, so slow live input is delayed until a block is full. For example, two channels at 100 Hz fill a block in 82 seconds.

Each key can have one active stream. Starting a new one discards the results of the previous one. Results stay available after the stream ends.

## results

These commands use the results of the key that you are connected with, or of the one given by [`--key`](#connecting-without-a-saved-connection).

```bash
maldact results latest                 # event with the latest start time
maldact results query                  # all events
maldact results get <id> <id>          # events by ID
maldact results delete <id> <id>       # delete events by ID
```

Each event is printed on one line, however long, so the output can be piped to other tools:

```
[S<start> - E<end> | C<centroid>] ID <id> SCORE <score> RESULT <class>
```

The centroid is the average time of the event's frames, weighted by their probabilities. The score is their mean probability.

`results delete` currently prints "No output to parse from the command execution buffer" even though it deletes the events. Check with `results query`.

### results query

| Option | Description |
| --- | --- |
| `-m`, `--min <time>` | Only events that start at or after this [time](#times). |
| `-x`, `--max <time>` | Only events that start at or before this time. |
| `-f`, `--filter <class>` | Only events of this class. Repeat the option for several classes: `-f Left -f Right`. |

`--min` and `--max` currently work only with dates, and only for streams that were started with a date or without `-t`.

`results query delete` is meant to delete all matching events, but currently fails with "Unknown command". Use `results delete` instead.

## Times

A time is one of:

- a date and time, such as `2026-01-31T12:00:00Z`
- an offset from the start of the stream, as a number of milliseconds (`1500`) or as `hh:mm:ss` (`00:01:30`)

The time given to `stream` decides which kind the results have. Dates and offsets can't be compared, so a query must use the same kind.
