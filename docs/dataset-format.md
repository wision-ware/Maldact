# Dataset format

A dataset is a directory with binary recordings and a manifest named `dataset.json`.

## Recordings

A recording is a file of 32-bit floating-point numbers (IEEE 754, little-endian) without a header. Values are stored frame by frame. With two channels `a` and `b`, the file contains `a0 b0 a1 b1 a2 b2 …`.

All recordings of a dataset must have the same channels and sample rate. An incomplete frame at the end of a file is ignored.

With NumPy, write an array of shape `(frames, channels)` like this:

```python
data.astype("<f4").tofile("recording.bin")
```

`maldact stream` sends data in the same format.

## Manifest

```json
{
  "datasetName": "Signal_Analysis_v1",
  "globalSampleRateHz": 100.0,
  "classes": ["Active", "Anomaly"],
  "trainingStreams": [
    {
      "fileName": "monday.bin",
      "durationMs": 120000,
      "events": [
        { "class": "Active", "startMs": 5000, "endMs": 48000 },
        { "class": "Anomaly", "startMs": 42000, "endMs": 43500 }
      ]
    }
  ],
  "crossValidationStreams": [
    {
      "fileName": "tuesday.bin",
      "durationMs": 60000,
      "events": [
        { "class": "Active", "startMs": 5000, "endMs": 50000 }
      ]
    }
  ]
}
```

Unlike in the configuration files, field names are case-sensitive.

| Field | Description |
| --- | --- |
| `datasetName` | Name of the dataset. |
| `globalSampleRateHz` | Sample rate of all recordings, in Hz. |
| `classes` | Names of all classes. Their number must equal `outputDimension` in the model specification. Avoid spaces, because `results query --filter` doesn't support them. |
| `trainingStreams` | Recordings to train on. At least one. |
| `crossValidationStreams` | Recordings for early stopping and for tuning the consolidator. At least one. |

Each recording has these fields:

| Field | Description |
| --- | --- |
| `fileName` | Path of the file, relative to the manifest. |
| `durationMs` | Length of the recording, in milliseconds. It must match the file: training reads windows from anywhere in this range. |
| `events` | Labeled events. Leave it out if there are none. |

Each event has a `class` from the list above, and a `startMs` and `endMs` relative to the start of the recording. Events can overlap, also with events of the same class. An event must end within the recording.

Every training recording must be longer than the model's window.

## Processed datasets

`maldact dataset process` writes a new directory, `processed` by default. It has the same layout, with preprocessed recordings and a manifest named `dataset.processed.json` that includes the preprocessing contract. `maldact model train` accepts only processed datasets, and copies the contract into the deployment artifact.

Process the dataset again whenever you change the contract.
