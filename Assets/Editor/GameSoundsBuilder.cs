using System.Collections.Generic;
using System.Linq;
using Game.Audio;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

public static class GameSoundsBuilder
{
    private const string AudioRoot = "Assets/Main/Audio";
    private const string EventsFolder = "Assets/Main/Audio/Events";
    private const string PlayerPrefab = "Assets/Resources/Prefabs/Player.prefab";
    private const string BeholderPrefab = "Assets/Main/Prefabs/Enemies/Beholder.prefab";

    private sealed class Spec
    {
        public string Name;
        public string[] Clips;
        public float Volume = 1f;
        public Vector2 Pitch = new(1f, 1f);
        public Vector2? VolumeRange;
        public bool Unscaled;
        public ClipSlice Slice;
        public float Spatial;
        public float MaxDistance = 30f;
        public string Field;
        public string Target = PlayerPrefab;
    }

    [MenuItem("Tools/Audio/Build Game Sounds")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(EventsFolder)) AssetDatabase.CreateFolder(AudioRoot, "Events");

        var specs = new List<Spec>
        {
            new() { Name = "Footstep", Clips = Folder("ConcreteWalk"), Volume = 0.4f, Pitch = new(0.92f, 1.08f), VolumeRange = new(0.3f, 0.45f), Field = "_footstep" },
            new() { Name = "FootstepWet", Clips = Folder("Wet Walk"), Volume = 0.45f, Pitch = new(0.92f, 1.08f), VolumeRange = new(0.35f, 0.5f), Field = "_footstepWet" },
            new() { Name = "Jump", Clips = File("73263__junggle__whooshsoft.wav"), Volume = 0.35f, Pitch = new(0.95f, 1.12f), Field = "_jump" },
            new() { Name = "Slide", Clips = File("slide.wav"), Volume = 0.5f, Pitch = new(0.95f, 1.08f), Field = "_slide" },
            new() { Name = "Land", Clips = Folder("ConcreteWalk"), Volume = 0.9f, Pitch = new(0.8f, 0.92f), VolumeRange = new(0.8f, 1f), Field = "_land" },
            new() { Name = "Ricochet", Clips = File("817959__jriches1__whoosh-away.mp3"), Volume = 0.7f, Pitch = new(0.95f, 1.1f), Field = "_ricochetSound" },
            new() { Name = "Trampoline", Clips = File("freesound_community-boing-2-44164.mp3"), Volume = 0.8f, Pitch = new(0.95f, 1.08f), Spatial = 1f, MaxDistance = 40f, Field = "_trampoline" },

            new() { Name = "FireCantrip", Clips = File("fireball.wav"), Volume = 0.4f, Pitch = new(0.94f, 1.1f), Field = "_fireCantrip" },
            new() { Name = "WindCantrip", Clips = File("wind_gale_main.wav"), Volume = 0.45f, Pitch = new(1.3f, 1.5f), Field = "_windCantrip" },
            new() { Name = "StoneCantrip", Clips = File("stone_cannon.wav"), Volume = 0.6f, Pitch = new(0.95f, 1.08f), Field = "_stoneCantrip" },
            new() { Name = "LightningCantrip", Clips = File("thunderstriker.wav"), Volume = 0.5f, Pitch = new(0.95f, 1.1f), Field = "_lightningCantrip" },

            new() { Name = "FireSpell", Clips = File("fireball_mainshot.wav"), Volume = 0.9f, Pitch = new(0.97f, 1.03f), Field = "_fireSpell" },
            new() { Name = "WindSpell", Clips = File("wind_gale_main.wav"), Volume = 0.8f, Pitch = new(0.97f, 1.05f), Field = "_windSpell" },
            new() { Name = "StoneSpell", Clips = File("stone_cannon.wav"), Volume = 0.85f, Pitch = new(0.72f, 0.8f), Field = "_stoneSpell" },
            new() { Name = "LightningTeleport", Clips = File("Thunderstriker_main.wav"), Volume = 0.9f, Pitch = new(0.97f, 1.03f), Field = "_lightningTeleport" },
            new() { Name = "StoneImpact", Clips = File("rock_bottom_fall.wav"), Volume = 1f, Pitch = new(0.95f, 1.05f), Spatial = 1f, MaxDistance = 60f, Field = "_stoneImpact" },
            new() { Name = "FireExplosion", Clips = File("fireball explosion.wav"), Volume = 0.9f, Pitch = new(0.94f, 1.06f), Spatial = 0.8f, MaxDistance = 50f, Field = "_fireExplosion" },
            new() { Name = "WindFade", Clips = File("73263__junggle__whooshsoft.wav"), Volume = 0.35f, Pitch = new(1.35f, 1.6f), Spatial = 0.8f, MaxDistance = 25f, Field = "_windFade",
                Slice = new ClipSlice { length = 0.35f, reverse = true, fadeIn = 0.08f, fadeOut = 0.03f } },
            new() { Name = "LightningFade", Clips = File("thunderstriker.wav"), Volume = 0.4f, Pitch = new(1.6f, 1.9f), Spatial = 0.8f, MaxDistance = 25f, Field = "_lightningFade",
                Slice = new ClipSlice { start = 0f, length = 0.45f, fromEnd = true, fadeIn = 0.02f, fadeOut = 0.2f } },
            new() { Name = "ChainJump", Clips = File("thunderstrike_new.wav"), Volume = 0.45f, Pitch = new(1.1f, 1.3f), Spatial = 0.7f, MaxDistance = 40f, Field = "_chainJump" },

            new() { Name = "Hitmarker", Clips = File("570335__user391915396__hitmarker-sound-effect.wav"), Volume = 0.55f, Pitch = new(0.97f, 1.04f), Unscaled = true, Field = "_hitmarker" },
            new() { Name = "Killmarker", Clips = File("570335__user391915396__hitmarker-sound-effect.wav"), Volume = 0.9f, Pitch = new(0.78f, 0.82f), Unscaled = true, Field = "_killmarker" },
            new() { Name = "Trickshot", Clips = File("570335__user391915396__hitmarker-sound-effect.wav"), Volume = 0.8f, Pitch = new(1.45f, 1.55f), Unscaled = true, Field = "_trickshot" },
            new() { Name = "ManaCrystal", Clips = File("dragon-studio-glass-breaking-511313.mp3"), Volume = 0.55f, Pitch = new(1f, 1.15f), Spatial = 0.6f, MaxDistance = 40f, Field = "_manaCrystal" },

            new() { Name = "RankUp", Clips = File("oxidvideos-page-flip-1-178322.mp3"), Volume = 0.7f, Pitch = new(0.95f, 1.08f), Unscaled = true, Field = "_rankUp" },
            new() { Name = "SaveSuccess", Clips = File("d20success.wav"), Volume = 0.9f, Unscaled = true, Field = "_saveSuccess" },
            new() { Name = "SaveFail", Clips = File("D20 Fail.wav"), Volume = 0.9f, Unscaled = true, Field = "_saveFail" },
            new() { Name = "SaveCritical", Clips = File("d20_critical_new.wav"), Volume = 1f, Unscaled = true, Field = "_saveCritical" },

            new() { Name = "BeholderCharge", Clips = File("beholder laser load.wav"), Volume = 0.8f, Spatial = 1f, MaxDistance = 45f, Field = "_chargeSound", Target = BeholderPrefab },
        };

        var created = new Dictionary<Spec, EventSound>();
        foreach (Spec spec in specs) created[spec] = CreateOrUpdate(spec);
        AssetDatabase.SaveAssets();

        int wired = Wire(PlayerPrefab, typeof(PlayerSounds), specs.Where(s => s.Target == PlayerPrefab), created, true);
        wired += Wire(BeholderPrefab, typeof(Beholder), specs.Where(s => s.Target == BeholderPrefab), created, false);
        AssetDatabase.SaveAssets();
        Debug.Log($"Game sounds: {created.Count} EventSound assets in {EventsFolder}, {wired} fields wired.");
    }

    private static EventSound CreateOrUpdate(Spec spec)
    {
        string path = $"{EventsFolder}/{spec.Name}.asset";
        var sound = AssetDatabase.LoadAssetAtPath<EventSound>(path);
        bool isNew = !sound;
        if (isNew) sound = ScriptableObject.CreateInstance<EventSound>();

        sound.clipSequence = spec.Clips.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c).ToArray();
        sound.volume = spec.Volume;
        sound.pitch = (spec.Pitch.x + spec.Pitch.y) * 0.5f;
        sound.spatialBlend = spec.Spatial;
        sound.minDistance = 2f;
        sound.maxDistance = spec.MaxDistance;
        sound.rolloffMode = AudioRolloffMode.Linear;

        var mods = new List<EventMod>();
        if (sound.clipSequence.Length > 1) mods.Add(new RandomIndex());
        if (spec.Slice != null) mods.Add(spec.Slice);
        if (!Mathf.Approximately(spec.Pitch.x, spec.Pitch.y)) mods.Add(new PitchRange { pitch = spec.Pitch });
        if (spec.VolumeRange.HasValue) mods.Add(new VolumeRange { vol = spec.VolumeRange.Value });
        if (spec.Unscaled) mods.Add(new IgnoreTimeScale());
        sound.mods = mods.ToArray();

        if (sound.clipSequence.Length == 0) Debug.LogWarning($"Game sounds: no clips found for {spec.Name}.");
        if (isNew) AssetDatabase.CreateAsset(sound, path);
        else EditorUtility.SetDirty(sound);
        return sound;
    }

    private static int Wire(string prefabPath, System.Type component, IEnumerable<Spec> specs, Dictionary<Spec, EventSound> sounds, bool addIfMissing)
    {
        if (!System.IO.File.Exists(prefabPath))
        {
            Debug.LogWarning($"Game sounds: prefab not found {prefabPath}.");
            return 0;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        int count = 0;
        try
        {
            Component target = root.GetComponentInChildren(component, true);
            if (!target && addIfMissing) target = root.AddComponent(component);
            if (!target)
            {
                Debug.LogWarning($"Game sounds: {component.Name} not found on {prefabPath}.");
                return 0;
            }

            var serialized = new SerializedObject(target);
            foreach (Spec spec in specs)
            {
                SerializedProperty property = serialized.FindProperty(spec.Field);
                if (property == null)
                {
                    Debug.LogWarning($"Game sounds: field {spec.Field} not found on {component.Name}.");
                    continue;
                }
                property.objectReferenceValue = sounds[spec];
                count++;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return count;
    }

    private static string[] File(string name) => new[] { $"{AudioRoot}/{name}" };

    private static string[] Folder(string name) =>
        AssetDatabase.FindAssets("t:AudioClip", new[] { $"{AudioRoot}/{name}" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p)
            .ToArray();
}
