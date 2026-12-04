# Fantasy intro production plan

**Goal:** Produce the approved horizontal narrated introduction from the supplied four-panel illustration.

**Approved design:** 1920×1080, four panels in reading order, slow camera drift, fast wormhole paper rupture into the evil god, page turn into the adventurers, burning paper into the surviving wizard. English narration uses “A legendary party of adventurers”. Low male storyteller delivery; local synthesis is an accepted available fallback. Keep the source artwork unchanged.

**Architecture:** Standalone Remotion project in `intro-video`, separate from Unity assets and scenes. Audio and cropped source panels are local files. Timing follows measured narration. Deliver a playable preview and an MP4 because the requested deliverable is an edited video.

## Tasks
- [x] Prepare four panel crops, corrected narration, and measured voice files.
- [x] Scaffold the video project and open Studio before editing its composition.
- [x] Author separately editable scenes, camera moves, rupture, page turn, burn, and sound bed.
- [x] Inspect representative frames and transition frames; verify voice timing and complete audio/video render.

## Checks
No accidental neighboring panel borders in crops. Main subjects remain visible at 16:9. Transition timings do not cut speech. Final voice sentence finishes before fade out. Confirm the output decodes, has stereo audio, and is 1920×1080.

## Production ledger
- User approved the proposed storyboard and corrected narration; requested replacement of “renowned band” with “legendary party”.
- All work is an artifact production task; no Unity runtime code or serialized assets are modified.
- British Ryan Neural voice successfully generated; local voice fallback was unnecessary.
- Voice is processed with EQ, compression, restrained room echo; deliberate 0.75 second pause inserted after “They” without changing the clip duration.
- TypeScript check passed. Studio preview and representative transition frames inspected.
- Independent read-only review found no significant storyboard, narration, or timing discrepancies. Final MP4 verification pending render completion.
- Final render completed: 48,846,284 bytes, 1920×1080, 30 fps, 59.605 seconds, AAC stereo. Full decode passed; sample peak -5.66 dBFS. Eight-frame contact sheet extracted from the actual MP4 for visual verification.
