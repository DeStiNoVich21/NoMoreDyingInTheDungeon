# MainMenu

Open `Assets/Scenes/MainMenu.unity`. It is the first enabled Build Settings scene. Start loads `SampleScene` after camera flight, wind swell and fade. Unity remains 6000.3.16f1; no packages were added.

## Designer controls
- `Assets/Main/UI/MainMenu/MainMenuStage.prefab`: camera, floor, lights, wind AudioSource, UI Document and controller. Move `Flight Target (move to tune Start)` to change the fly-in destination. All static objects are authored in Editor.
- `MainMenuConfiguration.asset`: transition duration, wind gain/pitch and the Russian UI string table. Fill `Credits Body` with the actual author names; no names were invented.
- `MainMenu.uxml` and `MainMenu.uss`: edit layout and hover/focus motion in UI Builder. White fill scales from the right; the selected button advances while its peers recede.
- `Noir/MenuFloorNoir.mat`: imported Temporal Slash NoirToon graph. `Texture Ink Threshold (Linear)` is exposed because SampleScene Floor.png is below the source graph's fixed 0.5 mask threshold; menu default is 0.025.
- `MenuFloorGameToon.mat`: optional floor material using the same Game/Toon shader as the existing arm/book. MainMenu uses Noir by default. Gameplay materials were not modified.
- `MainMenuPanelSettings.asset`: independent 1920×1080 reference scaling. Existing HUD settings remain unchanged.

## Validation
Run the scripts through the installed Unity Pipeline CLI, for example:
`unity command script eval --file Tests/MainMenu/FlightStateChecks.cs --caller plugin --skill create-ui`

State checks work in Edit or Play Mode. Interaction, Focus and Layout checks require MainMenu in Play Mode. `BeginFlightCheck.cs` and `FinishFlightCheck.cs` are paired diagnostics: begin temporarily sets duration=60s/fadeStart=0/timeScale=0; finish verifies camera motion/fade/wind, cancellation/restart, and restores duration=1.8s/fadeStart=0.3/timeScale=1. Run finish within 60 seconds.

Screenshots: `Temp/MainMenu/final-menu.png`, `settings.png`, `menu-4x3.png`. Reviewed successive lighting, mask and scrim changes. Verified 1920×1080 and 1280×960 layout. Existing OutlineFilter RenderGraph warnings are outside this change.

References read: Unity 6000.3 Panel Settings properties, USS properties reference and USS transitions. No Unity upgrade was made.

Regression coverage includes `Tests/MainMenu/DocumentLifecycleCheck.cs`: it disables UIDocument before the controller, checks safe teardown, rebuilds the document and verifies Settings still opens. The final cleanup uses the cached tree because UIDocument can clear its public root first.
