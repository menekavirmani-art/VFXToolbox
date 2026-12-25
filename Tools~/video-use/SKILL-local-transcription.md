
## Local transcription (no API key)

When no working ElevenLabs key is available, transcribe with local Whisper instead of asking for a key:

```bash
.venv/bin/python helpers/transcribe_local.py <video> [--language en] [--model small]
```

It writes the same `edit/transcripts/<name>.json` as `transcribe.py`, so `pack_transcripts.py` and `render.py` work unchanged. Run every helper with this repo's `.venv/bin/python`.

- No speaker labels or audio events, and some fillers may be missed. Confirm both with the user when they matter.
- Word ends can be marked early (0.16s seen in testing). Check cut points against the waveform or `silencedetect`, and pad the end of a kept phrase up to the following silence.
- Models other than `small` download on first use.
