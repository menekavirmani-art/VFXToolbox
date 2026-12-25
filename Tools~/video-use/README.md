# video-use: local transcription

Adds free, offline speech transcription to [video-use](https://github.com/browser-use/video-use), a video editing skill for Claude Code.

- `transcribe_local.py` goes in video-use's `helpers/` folder. It needs `faster-whisper` and ffmpeg.
- `SKILL-local-transcription.md` is appended to video-use's `SKILL.md`, so the agent knows to use it.

The trailing `~` in `Tools~` keeps Unity from importing this folder.
