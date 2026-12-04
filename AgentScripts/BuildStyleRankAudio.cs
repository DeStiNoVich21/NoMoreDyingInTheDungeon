using System;
using System.Linq;
using Game.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class BuildStyleRankAudio
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Audio/StyleRanks";
        private const string SettingsPath = Folder + "/StyleRankAudio.asset";
        private const string PlayerPath = "Assets/Resources/Prefabs/Player.prefab";
        private const string VoiceObjectName = "Style Rank Voice";
        private const int VoicePriority = 32;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static string Build()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Configure rank audio in Edit Mode.");
            AssetDatabase.Refresh();
            StyleRankAudioSettings settings = AssetDatabase.LoadAssetAtPath<StyleRankAudioSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<StyleRankAudioSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                string[] files = { "dull_style_rank.wav", "cunning_style_rank.wav", "bold_style_rank.wav",
                    "Arcane_style_rank.wav", "Spectacular_style_Rank.wav", "Spellbound_style_rank.wav", "Sung by Bards.wav" };
                string[] fields = { "_dull", "_cunning", "_bold", "_arcane", "_spectacular", "_spellbound", "_sungByBards" };
                SerializedObject serialized = new SerializedObject(settings);
                for (int rank = 0; rank < files.Length; rank++)
                {
                    string path = Folder + "/Clips/" + files[rank];
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                    sample.loadType = AudioClipLoadType.DecompressOnLoad;
                    sample.compressionFormat = AudioCompressionFormat.Vorbis;
                    sample.quality = 0.85f;
                    importer.defaultSampleSettings = sample;
                    importer.forceToMono = false;
                    importer.SaveAndReimport();
                    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null || clip.length <= 0f)
                        throw new InvalidOperationException("Invalid rank clip: " + path);
                    serialized.FindProperty(fields[rank]).objectReferenceValue = clip;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            AudioMixerGroup group = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Resources/Audio/Main.mixer")
                .FindMatchingGroups("Voices").Single(item => item.name == "Voices");
            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                Configure(player.GetComponentsInChildren<PlayerSounds>(true).Single(), settings, group);
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
            Scene scene = SceneManager.GetActiveScene();
            foreach (PlayerSounds sounds in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerSounds>(true)))
                if (new SerializedObject(sounds).FindProperty("_rankAnnouncer").objectReferenceValue == null)
                    Configure(sounds, settings, group);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene);
            Selection.activeObject = settings;
            return Validate();
        }

        public static string Validate()
        {
            StyleRankAudioSettings settings = AssetDatabase.LoadAssetAtPath<StyleRankAudioSettings>(SettingsPath);
            if (settings == null)
                throw new InvalidOperationException("Missing settings.");
            for (int rank = 0; rank <= 6; rank++)
                if (settings.GetClip(rank) == null || settings.GetClip(rank).length <= 0f)
                    throw new InvalidOperationException("Missing rank clip: " + rank);
            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            StyleRankAnnouncer announcer = player.GetComponentsInChildren<StyleRankAnnouncer>(true).Single();
            SerializedObject data = new SerializedObject(announcer);
            AudioSource source = data.FindProperty("_source").objectReferenceValue as AudioSource;
            if (data.FindProperty("_settings").objectReferenceValue != settings || source == null ||
                source.playOnAwake || source.spatialBlend != 0f || source.mute || source.outputAudioMixerGroup == null || source.outputAudioMixerGroup.name != "Voices")
                throw new InvalidOperationException("Invalid voice source or mixer routing.");
            PlayerSounds sounds = player.GetComponentsInChildren<PlayerSounds>(true).Single();
            if (new SerializedObject(sounds).FindProperty("_rankAnnouncer").objectReferenceValue != announcer)
                throw new InvalidOperationException("Rank events not connected.");
            return "PASS: 7 rank clips, shared volume gain=" + settings.Gain.ToString("F3") + ", prefab event wired, one unmuted 2D voice source routed to Voices.";
        }
        #endregion

        #region Private Logic Methods
        private static void Configure(PlayerSounds sounds, StyleRankAudioSettings settings, AudioMixerGroup group)
        {
            StyleRankAnnouncer announcer = sounds.GetComponentsInChildren<StyleRankAnnouncer>(true).SingleOrDefault();
            if (announcer == null)
            {
                GameObject voice = new GameObject(VoiceObjectName);
                voice.transform.SetParent(sounds.transform, false);
                announcer = voice.AddComponent<StyleRankAnnouncer>();
            }
            AudioSource source = announcer.GetComponent<AudioSource>();
            if (source == null)
                source = announcer.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.pitch = 1f;
            source.dopplerLevel = 0f;
            source.volume = settings.Gain;
            source.priority = VoicePriority;
            source.outputAudioMixerGroup = group;
            SerializedObject data = new SerializedObject(announcer);
            data.FindProperty("_settings").objectReferenceValue = settings;
            data.FindProperty("_source").objectReferenceValue = source;
            data.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject playerSounds = new SerializedObject(sounds);
            playerSounds.FindProperty("_rankAnnouncer").objectReferenceValue = announcer;
            playerSounds.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(sounds);
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
