"""Pack a finished intro MP4 for Windows playback without Unity VideoPlayer."""
import argparse
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile
import wave

ROOT = Path(__file__).resolve().parents[1]
FPS = 15
MAX_JPEG_BYTES = 512 * 1024


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("clip", type=Path, help="Final MP4 containing the complete audio mix")
    parser.add_argument("--ffmpeg", default="ffmpeg", help="Path to the FFmpeg executable")
    args = parser.parse_args()

    archive = ROOT / "Assets/StreamingAssets/Intro/FantasyIntro.frames"
    soundtrack = ROOT / "Assets/Resources/Audio/FantasyIntroAudio.wav"

    with tempfile.TemporaryDirectory() as scratch:
        temp = Path(scratch)
        subprocess.run(
            [args.ffmpeg, "-v", "error", "-i", str(args.clip), "-map", "0:v:0",
             "-vf", f"fps={FPS},scale=960:540", "-q:v", "4",
             str(temp / "frame-%05d.jpg")],
            check=True,
        )
        subprocess.run(
            [args.ffmpeg, "-v", "error", "-i", str(args.clip), "-map", "0:a:0",
             "-ac", "2", "-ar", "48000", "-c:a", "pcm_s16le", str(temp / "intro.wav")],
            check=True,
        )

        frames = sorted(temp.glob("frame-*.jpg"))
        if not 1 <= len(frames) <= 10000:
            raise ValueError("Unexpected intro frame count.")
        sizes = [frame.stat().st_size for frame in frames]
        if any(not 1 <= size <= MAX_JPEG_BYTES for size in sizes):
            raise ValueError("An intro JPEG exceeds the runtime frame size limit.")

        with wave.open(str(temp / "intro.wav"), "rb") as audio:
            audio_duration = audio.getnframes() / audio.getframerate()
        if abs(audio_duration - len(frames) / FPS) > 0.25:
            raise ValueError("The intro soundtrack and image sequence have different durations.")

        with (temp / "intro.frames").open("wb") as output:
            output.write(struct.pack("<4sIII", b"IFR1", FPS, len(frames), 0))
            offset = 16 + len(frames) * 8
            for size in sizes:
                output.write(struct.pack("<II", offset, size))
                offset += size
            for frame in frames:
                with frame.open("rb") as source:
                    shutil.copyfileobj(source, output)

        archive.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(temp / "intro.frames", archive)
        shutil.copyfile(temp / "intro.wav", soundtrack)
        print(f"Packed {len(frames)} frames and {audio_duration:.2f}s of stereo sound.")


if __name__ == "__main__":
    main()
