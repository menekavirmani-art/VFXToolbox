"""Transcribe a video locally with faster-whisper, in the JSON shape the other helpers read.

Free fallback for transcribe.py: no API key, audio never leaves the machine.
Differences from Scribe: no speaker labels, no audio events, fillers may be dropped.

Usage:
    python helpers/transcribe_local.py <video> [--edit-dir DIR] [--model small]
                                       [--language en] [--audio-track N]
"""

from __future__ import annotations

import argparse
import json
import os
import sys
import tempfile
import time
import wave
from pathlib import Path

os.environ.setdefault("HF_HUB_DISABLE_XET", "1")  # plain HTTPS downloads: fewer hosts to allow

import numpy as np

from transcribe import extract_audio, peak_dbfs, transcript_path

# A verbatim-style prompt nudges Whisper to keep fillers.
PROMPT = "Umm, let me think, uh, like, hmm... Okay, so, um, here's what I'm, uh, thinking."


def load_wav(path: Path) -> np.ndarray:
    """16 kHz mono PCM as float32. Avoids faster-whisper's PyAV decoder, which some av releases break."""
    with wave.open(str(path), "rb") as w:
        return np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float32) / 32768


def main() -> None:
    ap = argparse.ArgumentParser(description="Transcribe a video locally with Whisper")
    ap.add_argument("video", type=Path)
    ap.add_argument("--edit-dir", type=Path)
    ap.add_argument("--model", default="small", help="tiny, base, small, medium, large-v3-turbo")
    ap.add_argument("--language", help="ISO code, e.g. en. Omit to auto-detect.")
    ap.add_argument("--audio-track", type=int, default=0)
    args = ap.parse_args()

    video = args.video.resolve()
    if not video.exists():
        sys.exit(f"video not found: {video}")
    edit_dir = (args.edit_dir or video.parent / "edit").resolve()
    out = transcript_path(edit_dir, video, args.audio_track)
    if out.exists():
        print(f"cached: {out.name}")
        return

    from faster_whisper import WhisperModel

    with tempfile.TemporaryDirectory() as tmp:
        wav = Path(tmp) / "a.wav"
        extract_audio(video, wav, args.audio_track)
        if peak_dbfs(wav) < -60:
            sys.exit(f"track {args.audio_track} is silent")
        audio = load_wav(wav)
        model = WhisperModel(args.model, device="cpu", compute_type="int8")
        t0 = time.time()
        # The English filler prompt would bias other languages, so only use it for English.
        lang = args.language or model.transcribe(audio)[1].language
        segments, info = model.transcribe(
            audio, language=lang, word_timestamps=True, vad_filter=True,
            initial_prompt=PROMPT if lang == "en" else None)
        words = [{"text": w.word.strip(), "type": "word", "start": round(float(w.start), 3),
                  "end": round(float(w.end), 3), "speaker_id": "speaker_0"}
                 for s in segments for w in (s.words or [])]

    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({"language_code": lang, "text": " ".join(w["text"] for w in words),
                               "words": words}, indent=2, ensure_ascii=False))
    print(f"saved: {out} ({len(words)} words, {info.duration:.0f}s audio in {time.time() - t0:.0f}s)")


if __name__ == "__main__":
    main()
