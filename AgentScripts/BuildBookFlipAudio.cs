using System;
using System.Linq;
using Game.Animations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class BuildBookFlipAudio
    {
        #region Variables & Serialized Fields
        private const string ClipPath = "Assets/Main/Audio/page_book_flip.wav";
        private const string SoundPath = "Assets/Main/Audio/Events/BookPageFlip.asset";
        private const string PlayerPath = "Assets/Resources/Prefabs/Player.prefab";
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static string Build()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Configure book audio in Edit Mode.");
            AssetDatabase.ImportAsset(ClipPath, ImportAssetOptions.ForceUpdate);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null || clip.length <= 0f)
                throw new InvalidOperationException("Invalid page flip audio.");
            EventSound sound = AssetDatabase.LoadAssetAtPath<EventSound>(SoundPath);
            if (sound == null)
            {
                sound = ScriptableObject.CreateInstance<EventSound>();
                sound.clipSequence = new[] { clip };
                sound.volume = 0.65f;
                sound.pitch = 1f;
                sound.spatialBlend = 0f;
                sound.mods = Array.Empty<EventMod>();
                sound.mixerGroup = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Resources/Audio/Main.mixer")
                    .FindMatchingGroups("SFX").Single(group => group.name == "SFX");
                AssetDatabase.CreateAsset(sound, SoundPath);
            }
            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPath);
            int count;
            try
            {
                SpellBookAnimator[] books = player.GetComponentsInChildren<SpellBookAnimator>(true);
                count = books.Length;
                if (count == 0)
                    throw new InvalidOperationException("Player prefab has no spell book.");
                foreach (SpellBookAnimator book in books)
                    Configure(book, sound);
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
            Scene scene = SceneManager.GetActiveScene();
            foreach (SpellBookAnimator book in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SpellBookAnimator>(true)))
                if (new SerializedObject(book).FindProperty("_pageFlipSound").objectReferenceValue != sound)
                    Configure(book, sound);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene);
            Selection.activeObject = sound;
            return "Configured " + count + " book animator(s). " + Validate();
        }

        public static string Validate()
        {
            EventSound sound = AssetDatabase.LoadAssetAtPath<EventSound>(SoundPath);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (sound == null || clip == null || sound.clipSequence.Length != 1 || sound.clipSequence[0] != clip ||
                sound.spatialBlend != 0f || sound.mixerGroup == null || sound.mixerGroup.name != "SFX")
                throw new InvalidOperationException("Invalid page flip sound configuration.");
            SpellBookAnimator[] books = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath).GetComponentsInChildren<SpellBookAnimator>(true);
            if (books.Length == 0 || books.Any(book => new SerializedObject(book).FindProperty("_pageFlipSound").objectReferenceValue != sound))
                throw new InvalidOperationException("Book audio reference missing in prefab.");
            return "PASS: original page flip clip, 2D SFX routing, adjustable volume, wired Player prefab.";
        }
        #endregion

        #region Private Logic Methods
        private static void Configure(SpellBookAnimator book, EventSound sound)
        {
            SerializedObject data = new SerializedObject(book);
            data.FindProperty("_pageFlipSound").objectReferenceValue = sound;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(book);
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
