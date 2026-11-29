# Dice Roller

The standalone DiceRollerTest scene demonstrates a physics-driven d20 in Unity 6 / URP.
Enter Play Mode and click **Roll d20** or click the die. The readout updates when the die settles.

To use the die in another scene, drag in **Prefabs/D20Roller** and place it above a floor collider.
Call `Game.Dice.DiceRoller.Roll()` from a button or a gameplay component. Listen to the
`Rolled` event in code or assign a listener to **On Rolled** in the Inspector.
Use `IsRolling` to check whether a roll is in progress. For direct clicks, provide an Input
System EventSystem and add a PhysicsRaycaster to the camera viewing the die.

The value is read from the upper face. The included d20 face values correspond to the original
number texture. The test scene contains a tray and colliders for keeping the die in view.

Source meshes, artwork and face tooling by Adam Myhre, imported from
[Unity-Baldurs-Gate-Dice-Roller](https://github.com/adammyhre/Unity-Baldurs-Gate-Dice-Roller/tree/36cb333).
See LICENSE.txt (The Unlicense). The demo uses the available upstream model and textures
with a new tray and UI because the upstream RollerPrefab refers to an unavailable tray mesh,
font and component.
