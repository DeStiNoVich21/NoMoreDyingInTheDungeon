from pathlib import Path
import json
import subprocess
import sys
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / 'intro-video-tools'))
import imageio_ffmpeg
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
FFPROBE = ROOT / 'node_modules/@remotion/compositor-win32-x64-msvc/ffprobe.exe'
VIDEO = ROOT / 'out' / (sys.argv[1] if len(sys.argv) > 1 else 'fantasy-intro-1080p.mp4')
SUFFIX = '-v2' if 'v2' in VIDEO.stem else ''

def main():
    info = json.loads(subprocess.check_output([str(FFPROBE), '-v', 'error', '-show_format', '-show_streams', '-of', 'json', str(VIDEO)]))
    video = next(s for s in info['streams'] if s['codec_type'] == 'video')
    audio = next(s for s in info['streams'] if s['codec_type'] == 'audio')
    assert (video['width'], video['height']) == (1920, 1080)
    assert video['r_frame_rate'] == '30/1'
    assert audio['channels'] == 2
    assert abs(float(info['format']['duration']) - 59.6) < .1
    subprocess.run([FFMPEG, '-v', 'error', '-i', str(VIDEO), '-f', 'null', '-'], check=True)
    pcm = subprocess.check_output([FFMPEG, '-v', 'error', '-i', str(VIDEO), '-vn', '-f', 'f32le', '-ar', '48000', '-ac', '2', '-'])
    samples = np.frombuffer(pcm, dtype='<f4')
    peak = float(np.max(np.abs(samples)))
    assert .1 < peak < 1, f'Audio peak out of range: {peak}'
    sheet = Image.new('RGB', (960, 4 * 302), '#171717')
    draw = ImageDraw.Draw(sheet)
    for i, (second, label) in enumerate([(5, 'Kingdom'), (11.5, 'Paper rupture'), (17, 'Evil god'), (21.3, 'Page turn'), (27, 'Legendary party'), (37.3, 'Burning page'), (46, 'Surviving wizard'), (54, 'One last chance')]):
        path = ROOT / f'out/check-{i}.jpg'
        subprocess.run([FFMPEG, '-v', 'error', '-y', '-ss', str(second), '-i', str(VIDEO), '-frames:v', '1', '-vf', 'scale=480:270', str(path)], check=True)
        x, y = (i % 2) * 480, (i // 2) * 302
        sheet.paste(Image.open(path), (x, y+24))
        draw.text((x+10, y+7), f'{second:04.1f}s / {label}', fill='#eee4ce')
    sheet.save(ROOT / f'out/contact-sheet{SUFFIX}.jpg', quality=94)
    # The poster is a real frame from the completed video.
    subprocess.run([FFMPEG, '-v', 'error', '-y', '-ss', '5', '-i', str(VIDEO), '-frames:v', '1', str(ROOT / 'out/poster.jpg')], check=True)
    result = dict(video=VIDEO.name, width=video['width'], height=video['height'], fps=video['r_frame_rate'], seconds=float(info['format']['duration']), audioCodec=audio['codec_name'], audioChannels=audio['channels'], samplePeakDb=round(20*np.log10(peak), 2), bytes=VIDEO.stat().st_size, fullDecode='passed')
    (ROOT / f'out/verification{SUFFIX}.json').write_text(json.dumps(result, indent=2))
    print(json.dumps(result, indent=2))

if __name__ == '__main__':
    main()
