# Tutorial

This tutorial trains a model on generated data and uses it to find events in a stream. It takes a few minutes and needs no GPU. You need `maldact` on your path and Python 3.

## 1. Create a dataset

Save this script as `make_dataset.py` and run it in an empty directory. It writes two labeled recordings with two channels at 100 Hz. The first channel is high during `Left` events, the second during `Right` events.

```python
# make_dataset.py
import json, os, random
from array import array

RATE_HZ = 100
random.seed(1)
os.makedirs("dataset", exist_ok=True)

def record(name, seconds, events):
    """Writes a recording and returns its manifest entry. Events are (class, start_ms, end_ms)."""
    samples = array("f")
    for frame in range(seconds * RATE_HZ):
        t = frame * 1000 / RATE_HZ
        active = {c for c, start, end in events if start <= t < end}
        for channel in ("Left", "Right"):
            samples.append((5.0 if channel in active else 0.0) + random.gauss(0, 0.2))
    with open(f"dataset/{name}", "wb") as f:
        samples.tofile(f)
    return {
        "fileName": name,
        "durationMs": seconds * 1000,
        "events": [{"class": c, "startMs": s, "endMs": e} for c, s, e in events],
    }

manifest = {
    "datasetName": "tutorial",
    "globalSampleRateHz": RATE_HZ,
    "classes": ["Left", "Right"],
    "trainingStreams": [record("train.bin", 60, [
        ("Left", 5000, 12000), ("Right", 18000, 25000), ("Left", 32000, 40000), ("Right", 45000, 52000)])],
    "crossValidationStreams": [record("validate.bin", 40, [
        ("Right", 4000, 10000), ("Left", 16000, 22000), ("Right", 28000, 34000)])],
}
with open("dataset/dataset.json", "w") as f:
    json.dump(manifest, f, indent=2)
```

```bash
python3 make_dataset.py
```

## 2. Write the configuration files

`contract.json` describes the raw data and how to preprocess it:

```json
{
  "inputDimension": 2,
  "inputSampleRate": 100.0,
  "pipeline": [
    { "type": "imputation", "imputation": { "method": "forwardFill" } },
    { "type": "smoothing", "smoothing": { "method": "movingAverage", "windowSize": 5 } }
  ],
  "finalReshaping": { "method": "strict", "targetDimension": 2 }
}
```

`model.json` describes the model:

```json
{
  "name": "tutorial-gru",
  "algorithm": "gru",
  "inputDimension": 2,
  "outputDimension": 2,
  "windowSize": 50,
  "windowStride": 25,
  "gru": { "hiddenSize": 16, "numLayers": 1, "dropout": 0.0 }
}
```

`training.json` describes the training run:

```json
{
  "maxEpochs": 5,
  "batchSize": 16,
  "batchesPerEpoch": 50,
  "learningRate": 0.01,
  "randomSeed": 42
}
```

`server.json` lists the access keys:

```json
{
  "serverId": "tutorial-server",
  "adminKeys": ["admin-key"],
  "userKeys": ["user-key"]
}
```

Register the files, so that the following commands find them:

```bash
maldact config set preprocessing-contract contract.json
maldact config set model-specification model.json
maldact config set training-configuration training.json
maldact config set server-configuration server.json
maldact config list
```

`config list` should show every file as `VERIFIED`. This means that the file could be read and its top-level fields are valid. [Configuration](configuration.md#validation) lists what is not checked.

## 3. Process the dataset and train

```bash
maldact dataset process dataset
maldact model train dataset/processed artifact.zip
```

The first command writes preprocessed recordings to `dataset/processed`. The second trains the model, tunes the consolidator on the validation recording, and writes `artifact.zip`.

## 4. Start the server

```bash
maldact server start 5000 5001 artifact.zip
```

The server shows a dashboard and runs until you press **Q** and confirm.

## 5. Stream data and read the results

In a second terminal, log in and stream the validation recording:

```bash
maldact connect 127.0.0.1 5000 user-key
maldact stream -t 0 -f dataset/validate.bin
maldact results query
```

`-t 0` makes the server report times as offsets from the start of the stream. Without it, the first frame gets the current time, which suits live data.

The output has one line per detected event. With the dataset above, it should show three events close to the labels:

```
[S4020 ms - E10030 ms | C7020 ms] ID a04315a898764af591daa84c7db15939 SCORE 0.993352 RESULT Right
```

The parts are the start, end, and centroid of the event, its ID, its mean probability, and its class.

When you are done, `maldact disconnect` deletes the saved connection.

## Next steps

- Describe your own recordings: [Dataset format](dataset-format.md)
- Choose a model and preprocessing: [Configuration](configuration.md)
- Look up a command: [Command reference](cli.md)
