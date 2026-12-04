# Cavern skybox

Material: `Assets/Main/Environment/CavernSky/CavernSkybox.mat`.
Panorama: `Assets/Main/Environment/CavernSky/CavernPanorama.png`.
Shader: `Game/Environment/Cavern Skybox`.

Assigned to SampleScene through Lighting / Environment / Skybox Material.

- Rock Tint: base rock color.
- Glow Color / Glow Strength: color and intensity of the bright cavern regions.
- Glow Detail Threshold: which details emit light.
- Glow Upper Height / Glow Height Softness: vertical extent of the glow in sky direction coordinates.
- Low Fog Color / Strength / Height / Spread: haze painted over the distant skybox.
- Exposure: overall brightness.
- Horizontal Rotation: panorama yaw, preserving the existing Rotation values.
- Vertical Offset: shifts the whole panorama up/down without tilting it.
  Positive values raise the image; negative values lower it. Current value is
  0.08. Vertical sampling clamps at the image borders rather than wrapping.
  The previous Vertical Rotation property is retained hidden for serialization
  compatibility and reset to 0. Fog/glow height masks remain aligned to world height.

The `Cavern Atmosphere Glow` prefab contains a Bloom Volume and a nested
`Cavern Low Fog` prefab with three editable planes. Its cloud materials are
the `Cavern_RedFog_*` variants in the same asset folder. Their colors are
independent of the skybox color. Adjust Transform Y to change the physical
fog layer height. No objects are generated at runtime.

A skybox is a distant background; it has no parallax and does not fill the
level with volumetric fog. The separate planes provide the visible low layer.

Original red materials and the disabled original fog root are preserved.
Scene restore point before this change: `Temp/RedFogBackup/SampleScene.before-cavern.unity`.

## Artwork provenance

Generated with the built-in ImageGen tool. Grayscale artwork allows changing
the lighting palette in Unity without generating another panorama.

Final generation prompt:

Create a production game skybox texture: full seamless 360 degree equirectangular spherical panorama, EXACT 2:1 landscape aspect ratio, ideally 4096x2048. Monochrome grayscale only so color tint can be applied in Unity shader. Environment: enormous enclosed underground cavern, dark fantasy painterly realistic stylized rock, dense tall needle-like stalagmites in far distance, layered twisted stone vault overhead, deep black shadowy roof at zenith. Camera centered inside cavern, no nearby objects or foreground obstruction. The horizon/lower walls contain luminous pale gray mist and softly lit cavern openings, transitioning into dark rocky floor at nadir. Mood and structure inspired by an icy blue glowing cavern, but all pixels neutral grayscale. Brightest region is a low band around horizon and just below it, dark ceiling occupies upper half. Avoid sky, stars, sun, text, frames, water, lava, characters, platforms or UI. Equirectangular longitude wraps left/right seamlessly; zenith/nadir correct spherical distortion. This is a new panoramic skybox asset, not a perspective concept illustration. Save the output image for use in Unity project.
