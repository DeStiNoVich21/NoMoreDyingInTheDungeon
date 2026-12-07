# Fantasy introduction

Approved format: 1920×1080, 30 fps, 59.6 seconds. The four panels follow reading order: kingdom, evil god, legendary party, surviving wizard.

Current export: `out/fantasy-intro-v2-1080p.mp4`. Previous export is preserved as `out/fantasy-intro-1080p.mp4`.

Revision 2 replaces all artwork with the user's `1.png` through `4.png` (golden 16:9 illustrations). English phrase subtitles use the locally bundled Open Sans font with speech-derived timestamps. The fourth drawing's red crosses appear on “failed”. The original orchestral score “The Last Witness” follows the scene transitions and ducks under narration. See `MUSIC-CREDITS.md` for sample and font attribution.

The narration uses British English Ryan Neural, slowed by 20% and lowered by 12 Hz, with EQ, compression and restrained room echo. A deliberate pause separates “They” and “failed”. The word “failed” is paired with the impact. The requested wording is “A legendary party of adventurers”. The background ambience and transition sounds were synthesized locally for this edit.

The original illustrations remain unchanged. Revision 2 source copies are `public/*-v2.png`. Each scene has its own composition in Remotion Studio. Camera positions are in `src/Art.tsx`, transition effects in `src/PageTransitions.tsx`, and the editable timeline in `src/Composition.tsx`.

Preview: run `npm run dev` in this folder and select `FantasyIntro`.

Export: `npx remotion render src/index.ts FantasyIntro out/fantasy-intro-v2-1080p.mp4 --codec=h264 --crf=18 --audio-codec=aac --audio-bitrate=320k --concurrency=4`.

Revision preparation: `python prepare_revision.py` copies the four images, downloads Open Sans and soundfont samples, and prepares phrase captions using word timing from the same TTS voice/settings. `python compose_music.py` renders the original music to `public/fantasy-score.wav` and writes `score-events.json`. `out/fantasy-intro-v2.en.srt` is the separate subtitle file. `out/the-last-witness.wav` is the separate instrumental master.

Verification: `python verify_output.py fantasy-intro-v2-1080p.mp4` decodes the full export, checks dimensions/duration/stereo/audio peaks, and extracts a contact sheet from the actual MP4.

Revision 2 verified: 1920×1080, 30 fps, 59.605 seconds, AAC stereo, 40,308,783 bytes. Full audio/video decode passed; sample peak -4.07 dBFS. All four source PNG copies match the supplied files byte-for-byte; all 20 subtitle cues fit their scenes. TypeScript validation passed. Contact sheet: `out/contact-sheet-v2.jpg`.

Regeneration tools: `prepare_assets.py --voice` synthesizes narration (requires a network connection); `prepare_audio.py` prepares the mixed elements and timing metadata. Voice processing requires the local Python tools in the sibling `intro-video-tools` folder. Changes to narration duration require updating authored timeline values in `src/Composition.tsx` to match `src/timing.json`.

Windows runtime export: run `python pack_unity_intro.py out/fantasy-intro-v2-1080p.mp4` from this directory with FFmpeg on PATH. This updates the frame archive and standalone soundtrack that ship with the Unity project. Keep the original MP4 up to date for the VideoPlayer fallback.
