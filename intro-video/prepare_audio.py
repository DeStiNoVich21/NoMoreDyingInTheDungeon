from pathlib import Path
import json
import subprocess
import wave
import sys
import numpy as np
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parent
PUBLIC = ROOT / 'public'
BIN = ROOT / 'node_modules/@remotion/compositor-win32-x64-msvc'
sys.path.insert(0, str(ROOT.parent / 'intro-video-tools'))
import imageio_ffmpeg
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
FFPROBE = str(BIN / 'ffprobe.exe')
RATE = 48000
FPS = 30

def duration(path):
    result = subprocess.check_output([FFPROBE, '-v', 'error', '-show_entries', 'format=duration', '-of', 'json', str(path)])
    return float(json.loads(result)['format']['duration'])

def save(name, data):
    stereo = np.column_stack([data, data]) if data.ndim == 1 else data
    with wave.open(str(PUBLIC / name), 'wb') as output:
        output.setnchannels(2)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes((np.clip(stereo, -0.98, 0.98) * 32767).astype('<i2').tobytes())

def filtered_noise(rng, count, cutoff):
    return sosfilt(butter(2, cutoff, fs=RATE, output='sos'), rng.normal(0, 1, count))

def main():
    lengths = []
    for i in range(1, 7):
        destination = PUBLIC / f'narration-{i}.wav'
        subprocess.run([FFMPEG, '-hide_banner', '-loglevel', 'error', '-y', '-i', str(PUBLIC / f'voice-{i}.mp3'),
                        '-af', 'highpass=f=75,lowpass=f=6200,acompressor=threshold=0.15:ratio=2.5:attack=12:release=160,aecho=0.8:0.88:72|131:0.10|0.045,loudnorm=I=-18:TP=-3:LRA=7',
                        '-ar', str(RATE), '-ac', '2', str(destination)], check=True)
        if i == 4:
            with wave.open(str(destination), 'rb') as source:
                spoken = np.frombuffer(source.readframes(source.getnframes()), dtype='<i2').reshape(-1, 2).copy()
            splice = round(.58 * RATE)
            pause = round(.75 * RATE)
            fade = round(.008 * RATE)
            spoken[splice-fade:splice] = (spoken[splice-fade:splice] * np.linspace(1, 0, fade)[:, None]).astype('<i2')
            spoken[splice:splice+fade] = (spoken[splice:splice+fade] * np.linspace(0, 1, fade)[:, None]).astype('<i2')
            paced = np.concatenate([spoken[:splice], np.zeros((pause, 2), dtype='<i2'), spoken[splice:]])[:len(spoken)]
            save(destination.name, paced.astype(np.float64) / 32768)
        lengths.append(int(np.ceil(duration(destination) * FPS)))
    kingdom = 42 + lengths[0] + 30
    god = 24 + lengths[1] + 33
    failure_at = 27 + lengths[2] + 36
    party = failure_at + lengths[3] + 45
    wizard_second_at = 30 + lengths[4] + 30
    wizard = wizard_second_at + lengths[5] + 105
    total = kingdom + god + party + wizard
    timing = dict(fps=FPS, voiceFrames=lengths, kingdom=kingdom, god=god, party=party,
                  wizard=wizard, failureAt=failure_at, wizardSecondAt=wizard_second_at,
                  total=total, ruptureAt=kingdom-12, turnAt=kingdom+god-27,
                  burnAt=kingdom+god+party-48)
    (ROOT / 'src/timing.json').write_text(json.dumps(timing, indent=2))
    rng = np.random.default_rng(7026)
    seconds = total / FPS
    t = np.arange(round(seconds * RATE), dtype=np.float64) / RATE
    # Quiet suspended fifths and filtered air leave space for the storyteller.
    drone = np.zeros_like(t)
    for frequency, level in [(55, .018), (82.4069, .012), (110, .008), (164.8138, .004), (220, .002)]:
        drone += level * np.sin(2 * np.pi * frequency * t + .2 * np.sin(2 * np.pi * .07 * t))
    air = filtered_noise(rng, len(t), 450) * .026
    envelope = np.minimum(t / 3, 1) * np.clip((seconds - t) / 4, 0, 1)
    dread = np.clip((t - kingdom / FPS) / 5, 0, 1)
    drone += dread * .009 * np.sin(2 * np.pi * 58.27 * t)
    left = (drone + air) * envelope
    right = (drone + np.roll(air, 1900)) * envelope
    save('ambience.wav', np.column_stack([left, right]))

    t = np.arange(int(2.2 * RATE)) / RATE
    noise = filtered_noise(rng, len(t), 4200)
    env = np.exp(-t * 5)
    tear = .31 * noise * env + .25 * np.sin(2*np.pi*(90*t + 90*(1-np.exp(-t*5)))) * np.exp(-t*7)
    save('rupture.wav', tear)

    t = np.arange(int(1.25 * RATE)) / RATE
    turn = filtered_noise(rng, len(t), 2400) * .22 * np.sin(np.pi*np.minimum(t/1.1, 1))**2 * np.exp(-t*2)
    save('page-turn.wav', turn)

    t = np.arange(int(4.0 * RATE)) / RATE
    fire = filtered_noise(rng, len(t), 2400) * .12
    for _ in range(85):
        start = rng.integers(0, len(t)-1800)
        fire[start:start+1800] += rng.normal(0, .15, 1800) * np.exp(-np.arange(1800)/170)
    fire *= np.minimum(t/.15, 1) * np.clip((4-t)/1.4, 0, 1)
    save('burn.wav', fire)

    t = np.arange(int(3.5 * RATE)) / RATE
    impact = .25 * np.sin(2*np.pi*(42*t + 12*(1-np.exp(-t*7)))) * np.exp(-t*2)
    impact += .12 * filtered_noise(rng, len(t), 1400) * np.exp(-t*6)
    save('failure.wav', impact)
    print(json.dumps(timing, indent=2))
    print('Duration', seconds)

if __name__ == '__main__':
    main()
