from pathlib import Path
import asyncio
import json
import shutil
import sys
import requests

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / 'intro-video-tools'))
PUBLIC = ROOT / 'public'
SAMPLES = ROOT / 'music-samples'
INSTRUMENTS = ['string_ensemble_1', 'french_horn', 'orchestral_harp', 'flute', 'choir_aahs', 'timpani', 'contrabass']

def download(url, target):
    if target.exists() and target.stat().st_size > 1000:
        return
    response = requests.get(url, timeout=90)
    response.raise_for_status()
    target.write_bytes(response.content)
    print('Downloaded', target.name, len(response.content), flush=True)

async def align():
    import edge_tts
    lines = json.loads((ROOT / 'narration.json').read_text(encoding='utf-8'))
    starts = [42, 373, 674, 925, 1172, 1445]
    chunks = [
        ['A long, long time ago,', 'a beautiful kingdom,', 'whose name is now remembered only by the gods,', 'flourished.'],
        ['But an evil god,', 'whose name must never be spoken,', 'sought to invade the realm', 'through a terrible ritual.'],
        ['A legendary party of adventurers', 'set out to stop the ritual', 'and save this beautiful world.'],
        ['They...', 'failed.', 'And became its sacrifices.'],
        ["Only the party’s wizard,", 'a descendant of a great hero of old,', 'survived by a miracle of the gods.'],
        ['Now he must escape the dungeon,', 'bring word of their failure...', 'and give the world one last chance.'],
    ]
    scenes = [[], [], [], []]
    scene_starts = [0, 349, 647, 1142]
    full = []
    for i, text in enumerate(lines):
        cache = ROOT / f'word-timing-{i+1}.json'
        if cache.exists():
            words = json.loads(cache.read_text())
        else:
            words = []
            voice = edge_tts.Communicate(text, 'en-GB-RyanNeural', rate='-20%', pitch='-12Hz', boundary='WordBoundary')
            async for message in voice.stream():
                if message['type'] == 'WordBoundary':
                    words.append({k: message[k] for k in ['offset', 'duration', 'text']})
            cache.write_text(json.dumps(words, indent=2))
        assert words, f'No word timing for line {i+1}'
        cursor = 0
        scene = min(i, 3) if i < 4 else 3
        if i == 3:
            scene = 2
        for phrase in chunks[i]:
            count = len(phrase.split())
            selected = words[cursor:cursor+count]
            assert len(selected) == count, (phrase, words)
            local_start = selected[0]['offset']/10000
            local_end = (selected[-1]['offset']+selected[-1]['duration'])/10000
            if i == 3:
                if cursor >= 1:
                    local_start += 750
                if cursor >= 1:
                    local_end += 750
            start_ms = starts[i]/30*1000 + local_start
            end_ms = starts[i]/30*1000 + local_end + 130
            record = dict(text=phrase, startMs=round(start_ms), endMs=round(end_ms), timestampMs=None, confidence=None)
            full.append(record)
            scenes[scene].append({**record, 'startMs': round(start_ms-scene_starts[scene]/30*1000), 'endMs': round(end_ms-scene_starts[scene]/30*1000)})
            cursor += count
        assert cursor == len(words), (i, cursor, len(words))
        print('Aligned line', i+1, len(words), flush=True)
    (ROOT / 'src/captions.json').write_text(json.dumps(scenes, indent=2, ensure_ascii=False), encoding='utf-8')
    def stamp(ms):
        h, remainder = divmod(round(ms), 3600000)
        m, remainder = divmod(remainder, 60000)
        s, remainder = divmod(remainder, 1000)
        return f'{h:02}:{m:02}:{s:02},{remainder:03}'
    (ROOT / 'out/fantasy-intro-v2.en.srt').write_text('\n\n'.join(f'{i+1}\n{stamp(c["startMs"])} --> {stamp(c["endMs"])}\n{c["text"]}' for i,c in enumerate(full))+'\n', encoding='utf-8')

def main():
    for i, name in enumerate(['kingdom', 'god', 'party', 'wizard'], 1):
        shutil.copy2(Path(r'C:\Users\user\Downloads\Telegram Desktop') / f'{i}.png', PUBLIC / f'{name}-v2.png')
    download('https://raw.githubusercontent.com/google/fonts/main/ofl/opensans/OpenSans%5Bwdth,wght%5D.ttf', PUBLIC / 'OpenSans-Variable.ttf')
    download('https://raw.githubusercontent.com/google/fonts/main/ofl/opensans/OFL.txt', PUBLIC / 'OpenSans-OFL.txt')
    SAMPLES.mkdir(exist_ok=True)
    for instrument in INSTRUMENTS:
        download(f'https://gleitz.github.io/midi-js-soundfonts/FluidR3_GM/{instrument}-mp3.js', SAMPLES / f'{instrument}.js')
    asyncio.run(align())

if __name__ == '__main__':
    main()
