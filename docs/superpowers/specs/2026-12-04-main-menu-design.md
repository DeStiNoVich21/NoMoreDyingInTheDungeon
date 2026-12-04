# MainMenu design
Approved in chat: separate MainMenu scene, Unity 6000.3.16f1 unchanged, load SampleScene.
UI Toolkit UXML/USS defines all static structure, four buttons: Start, Settings, Credits, Quit. UnifrakturCook title, Open Sans body. Black/white/crimson style matching reference without models.
Hover/focus: slight forward scale/translation, right-to-left white fill, other buttons recede and dim. Settings exposes existing mixer volumes and fullscreen. Credits text is editable in configuration (no invented author names).
Scene contains editable camera, fly target, floor, lights, wind source, UIDocument prefab. Reuse SampleScene skybox and floor texture. Import NoirToon graph and its two HLSL dependencies from Temporal-Slash, isolated menu material; preserve gameplay materials and shader references.
Start uses an unscaled camera flight, wind swell and fade; loads SampleScene only once, after fade. No runtime layout or geometry construction. Inspector configuration is a ScriptableObject. Existing serialized fields remain untouched.
Approaches: UXML/USS plus editor-authored scene selected because UI Toolkit was explicitly requested; uGUI and runtime-built layout rejected by user constraints.
