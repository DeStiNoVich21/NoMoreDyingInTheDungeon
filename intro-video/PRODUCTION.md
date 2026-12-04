# Fantasy introduction

Approved format: 1920×1080, 30 fps, 59.6 seconds. The four panels follow reading order: kingdom, evil god, legendary party, surviving wizard.

Final export: `out/fantasy-intro-1080p.mp4`.

The narration uses British English Ryan Neural, slowed by 20% and lowered by 12 Hz, with EQ, compression and restrained room echo. A deliberate pause separates “They” and “failed”. The word “failed” is paired with the impact. The requested wording is “A legendary party of adventurers”. The background ambience and transition sounds were synthesized locally for this edit.

The original illustration remains unchanged. Panel crops are in `public`. Each scene has its own composition in Remotion Studio. Camera positions are in `src/Art.tsx`, transition effects in `src/PageTransitions.tsx`, and the editable timeline in `src/Composition.tsx`.

Preview: run `npm run dev` in this folder and select `FantasyIntro`.

Export: `npx remotion render src/index.ts FantasyIntro out/fantasy-intro-1080p.mp4 --codec=h264 --crf=18 --audio-codec=aac --audio-bitrate=320k --concurrency=4`.

Regeneration tools: `prepare_assets.py --voice` synthesizes narration (requires a network connection); `prepare_audio.py` prepares the mixed elements and timing metadata. Voice processing requires the local Python tools in the sibling `intro-video-tools` folder. Changes to narration duration require updating authored timeline values in `src/Composition.tsx` to match `src/timing.json`.
