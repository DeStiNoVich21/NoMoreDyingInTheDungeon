using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;
using ButtonAttribute = Sirenix.OdinInspector.ButtonAttribute;
using Random = UnityEngine.Random;

[CreateAssetMenu(fileName = "EventSound", menuName = "AudioEvents")]
public class EventSound : SerializedScriptableObject
{
    public AudioClip[] clipSequence;

    // Базовые настройки звука. Работают ВСЕГДА, без модов -
    // самый простой способ настроить звук для человека, который
    // не хочет разбираться с системой модов.
    [Title("Basic Settings")]
    [Range(0f, 1f), Tooltip("Базовая громкость звука.")]
    public float volume = 1f;

    [Range(-3f, 3f), Tooltip("Базовый питч (высота тона) звука.")]
    public float pitch = 1f;

    [Title("Distance (слышимость)")]
    [Tooltip("На каком расстоянии от источника звук ещё звучит на 100% громкости.")]
    [Range(0f, 50f)]
    public float minDistance = 1f;

    [Tooltip("На каком расстоянии звук полностью затухает и становится не слышен.")]
    [Range(0.1f, 300f)]
    public float maxDistance = 30f;

    [Tooltip("Как громкость падает с расстоянием между minDistance и maxDistance.\n" +
             "Linear - падает равномерно (проще всего понять и настроить на слух).\n" +
             "Logarithmic - падает как в реальной жизни (быстро возле minDistance).")]
    public AudioRolloffMode rolloffMode = AudioRolloffMode.Linear;

    [Range(0f, 1f)]
    [Tooltip("0 = звук не зависит от позиции (как музыка в плеере), 1 = полностью 3D-звук с направлением и затуханием.")]
    public float spatialBlend = 1f;

    [Title("Routing")]
    [Tooltip("Опционально: через какую AudioMixerGroup проигрывать звук (для общих настроек громкости категорий, эффектов и т.п.).")]
    public AudioMixerGroup mixerGroup;

    [Title("Advanced (Mods)")]
    // Было: [SerializeReference,SubclassSelector] public EventMod[] mods;
    // TypeSelector - собственный аналог SubclassSelector, см. TypeSelectorAttribute.cs / TypeSelectorDrawer.cs
    // Моды применяются ПОСЛЕ базовых Volume/Pitch выше и могут их
    // переопределить (например VolumeRange задаст случайное значение
    // вместо базового). Если моды не нужны - оставьте массив пустым,
    // и будут использованы просто Volume/Pitch сверху.
    [SerializeReference, TypeSelector] public EventMod[] mods;

    [Button]
    public void TestSound()
    {
        if (clipSequence == null || clipSequence.Length == 0)
        {
            Debug.LogWarning($"{name}: Clip Sequence is empty. Assign audio clips before Test Sound.", this);
            return;
        }
        var instance = new EventSoundInstance(this);
        instance.Init();

        EditorAudioSource.Play(instance);
    }

    [Button("Stop Test Sound")]
    public void StopTestSound()
    {
        EditorAudioSource.Stop();
    }


    public T GetMode<T>()  where T : EventMod
    {
        for (int i = 0; i < mods.Length; i++)
        {
            if (mods[i] is T)
            {
                return (T)mods[i];
            }
        }

        return default;
    }
}

public interface EventMod
{
    public void Execute(EventSoundInstance @event);
}
public interface ISoundData { }

[System.Serializable]   
public class EventSoundInstance
{
    public EventSound asset;
    public AudioClip clip;
    public AudioMixerGroup mixer;
    public float pitch,volume;

    // Дистанция/routing переносятся из ассета "как есть" - для них
    // модов пока не предусмотрено, они всегда берутся из EventSound.
    public float minDistance;
    public float maxDistance;
    public AudioRolloffMode rolloffMode;
    public float spatialBlend;

    public AudioClip[] sequence;
    public ISoundData[] data;
    public bool ignoreTimeScale;
    private Dictionary<Type, ISoundData> _data;
    
    public void SetData<T>(T data) where T : ISoundData
    {
        _data ??= new Dictionary<Type, ISoundData>();
        _data[typeof(T)] = data;
    }
    
    public void SetDataRange(params ISoundData[] data)
    {
        for (int i = 0; i < data.Length; i++)
        {
            SetData(data[i]);
        }
    }

    public bool TryGetData<T>(out T data) where T : ISoundData
    {
        if (_data != null && _data.TryGetValue(typeof(T), out var d))
        {
            data = (T)d;
            return true;
        }

        data = default;
        return false;
    }
    public EventSoundInstance(EventSound asset,params ISoundData[] data)
    {
        this.asset = asset;
        this.data = data;
        // Стартуем с базовых Volume/Pitch, настроенных прямо на ассете.
        // Если моды (VolumeRange/PitchRange) есть в списке - они
        // переопределят эти значения при Init().
        pitch = asset.pitch;
        volume = asset.volume;
        minDistance = asset.minDistance;
        maxDistance = asset.maxDistance;
        rolloffMode = asset.rolloffMode;
        spatialBlend = asset.spatialBlend;
        sequence = asset.clipSequence;
        clip = null;
        mixer = asset.mixerGroup;
        
        for (int i = 0; i < this.data.Length; i++)
        {
            SetData(data[i]);
        }
    }

    public EventSoundInstance()
    {
        this.asset = null;
        pitch = 1f;
        volume = 1f;
        minDistance = 1f;
        maxDistance = 30f;
        rolloffMode = AudioRolloffMode.Linear;
        spatialBlend = 1f;
        clip = null;
        mixer = null;
    }

    public AudioClip Init()
    {
        if (asset.mods != null)
        {
            foreach (var mod in asset.mods)
                mod?.Execute(this);
        }

        // Если ни один мод не выбрал клип (например, mods пуст) - берём
        // первый клип из последовательности, чтобы TestSound() и рантайм
        // не молчали просто потому, что забыли добавить
        // PlayIndex/RandomIndex/PlayOrdered в mods.
        if (clip == null && sequence != null && sequence.Length > 0)
            clip = sequence[0];

        return clip;
    }
}
[System.Serializable]
public class PlayOrdered : EventMod
{
    public int index;

    public void Execute(EventSoundInstance e)
    {
        e.clip = e.sequence[index++];

        if (index == e.sequence.Length)
            index = 0;
    }
}

// ==========================================================================
// Замена ObjectAudioMaterial:
// Вместо конкретного (недостающего) класса ObjectAudioMaterial используем
// интерфейс. Любой ScriptableObject/класс, который умеет отдавать
// последовательность клипов по строке-взаимодействию, подходит.
// ==========================================================================
public interface IAudioMaterialProvider
{
    AudioClip[] GetSequence(string interaction);
}

// Готовая база на случай, если хотите просто унаследоваться и добавить
// список клипов на каждый материал через инспектор.
public abstract class AudioMaterialSO : ScriptableObject, IAudioMaterialProvider
{
    public abstract AudioClip[] GetSequence(string interaction);
}

// Пример простейшей реализации (можно удалить/заменить своей):
// [CreateAssetMenu(menuName = "AudioEvents/Simple Audio Material")]
// public class SimpleAudioMaterialSO : AudioMaterialSO
// {
//     [System.Serializable]
//     public struct Entry { public string interaction; public AudioClip[] clips; }
//     public Entry[] entries;
//
//     public override AudioClip[] GetSequence(string interaction)
//     {
//         foreach (var e in entries)
//             if (e.interaction == interaction)
//                 return e.clips;
//         return Array.Empty<AudioClip>();
//     }
// }

public struct MaterialData : ISoundData
{
    public IAudioMaterialProvider material;
    public string interaction;
}

public class SoundByMaterial : EventMod
{
    public void Execute(EventSoundInstance e)
    {
        if (!e.TryGetData(out MaterialData md))
            return;

        if (md.material == null)
            return;

        e.sequence = md.material.GetSequence(md.interaction);
    }
}

[System.Serializable]
public class PlayIndex : EventMod
{
    [HideInInspector] public int index;
    public void Execute(EventSoundInstance e)
    {
        e.clip = e.sequence[index];
    }
}
[System.Serializable]
public class ClipSlice : EventMod
{
    [Tooltip("Начало куска, сек. При From End — отступ от конца клипа.")] public float start;
    [Tooltip("Длина куска, сек. 0 — до конца.")] public float length;
    public bool fromEnd;
    public bool reverse;
    [Tooltip("Плавное появление, сек.")] public float fadeIn;
    [Tooltip("Плавное затухание, сек.")] public float fadeOut = 0.05f;

    [NonSerialized] private AudioClip _source;
    [NonSerialized] private AudioClip _result;

    public void Execute(EventSoundInstance e)
    {
        AudioClip clip = e.clip ? e.clip : e.sequence != null && e.sequence.Length > 0 ? e.sequence[0] : null;
        if (!clip) return;
        if (clip != _source || !_result)
        {
            _source = clip;
            _result = Slice(clip);
        }
        e.clip = _result ? _result : clip;
    }

    private AudioClip Slice(AudioClip clip)
    {
        int channels = clip.channels;
        var data = new float[clip.samples * channels];
        if (!clip.GetData(data, 0)) return null;

        int frequency = clip.frequency;
        int total = clip.samples;
        int from = Mathf.Clamp(Mathf.RoundToInt(start * frequency), 0, total - 1);
        int count = length > 0f ? Mathf.RoundToInt(length * frequency) : total;
        if (fromEnd) from = Mathf.Max(0, total - from - (length > 0f ? count : 0));
        count = Mathf.Clamp(count, 1, total - from);

        var output = new float[count * channels];
        int fadeInFrames = Mathf.RoundToInt(fadeIn * frequency);
        int fadeOutFrames = Mathf.RoundToInt(fadeOut * frequency);
        for (int frame = 0; frame < count; frame++)
        {
            int source = from + (reverse ? count - 1 - frame : frame);
            float gain = 1f;
            if (fadeInFrames > 0 && frame < fadeInFrames) gain = frame / (float)fadeInFrames;
            if (fadeOutFrames > 0 && frame > count - fadeOutFrames) gain = Mathf.Min(gain, (count - frame) / (float)fadeOutFrames);
            for (int c = 0; c < channels; c++)
                output[frame * channels + c] = data[source * channels + c] * gain;
        }

        var result = AudioClip.Create(clip.name + " (Slice)", count, channels, frequency, false);
        result.SetData(output, 0);
        return result;
    }
}

[System.Serializable]
public class IgnoreTimeScale : EventMod
{
    public void Execute(EventSoundInstance e) => e.ignoreTimeScale = true;
}

[System.Serializable]
public class RandomIndex : EventMod
{
    public void Execute(EventSoundInstance e)
    {
        if (e.sequence == null || e.sequence.Length == 0) return;
        int index = Random.Range(0, e.sequence.Length);
        e.clip = e.sequence[index];
    }
}
[System.Serializable]
public class PitchRange : EventMod
{
    [NaughtyAttributes.MinMaxSlider(-3,3)]
    public Vector2 pitch;

    public void Execute(EventSoundInstance e)
    {
        e.pitch = Random.Range(pitch.x, pitch.y);
    }
}


[System.Serializable]
public class VolumeRange : EventMod
{
    [FormerlySerializedAs("pitch")] [NaughtyAttributes.MinMaxSlider(0,1)]
    public Vector2 vol;

    public void Execute(EventSoundInstance e)
    {
        e.volume = Random.Range(vol.x, vol.y);
    }
}

[System.Serializable]
public class MixClips : EventMod
{
    public int[] mixClips;
    public void Execute(EventSoundInstance e)
    {
        var sequence = e.asset.clipSequence;
        if (mixClips.Length == 1)
        {
            e.clip = sequence[mixClips[0]];
            return;
        }

        var clips = new AudioClip[mixClips.Length];
        for (int i = 0; i < mixClips.Length; i++)
        {
            int id = mixClips[i];
            if (id < 0 || id >= sequence.Length)
                continue;
            clips[i] = sequence[mixClips[i]];
        }
        e.clip = AudioMixerUtility.Mix(clips);
    }
}


public class AudioMixerUtility
{
    public static AudioClip Mix(AudioClip a, AudioClip b)
    {
        int channels = a.channels;
        int frequency = a.frequency;
        int length = Mathf.Max(a.samples, b.samples);

        float[] dataA = new float[a.samples * channels];
        float[] dataB = new float[b.samples * channels];
        float[] result = new float[length * channels];

        a.GetData(dataA, 0);
        b.GetData(dataB, 0);

        for (int i = 0; i < result.Length; i++)
        {
            float sA = i < dataA.Length ? dataA[i] : 0f;
            float sB = i < dataB.Length ? dataB[i] : 0f;

            result[i] = Mathf.Clamp(sA + sB, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Mixed", length, channels, frequency, false);
        clip.SetData(result, 0);

        return clip;
    }

    public static AudioClip Mix(params AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
            return null;

        if (clips.Length == 1)
            return clips[0];

        int channels = clips[0].channels;
        int frequency = clips[0].frequency;

        foreach (AudioClip c in clips)
        {
            if (c.channels != channels || c.frequency != frequency)
                throw new System.Exception("Все клипы должны иметь одинаковые channels и frequency!");
        }

        int maxSamples = 0;
        foreach (AudioClip c in clips)
            if (c.samples > maxSamples)
                maxSamples = c.samples;

        float[] result = new float[maxSamples * channels];

        float[] temp = null;

        foreach (AudioClip c in clips)
        {
            int sampleCount = c.samples * channels;

            if (temp == null || temp.Length < sampleCount)
                temp = new float[sampleCount];

            c.GetData(temp, 0);

            for (int i = 0; i < sampleCount; i++)
            {
                result[i] += temp[i];
            }
        }

        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] > 1f) result[i] = 1f;
            else if (result[i] < -1f) result[i] = -1f;
        }

        AudioClip mixed = AudioClip.Create(
            "Mixed_" + clips.Length,
            maxSamples,
            channels,
            frequency,
            false
        );

        mixed.SetData(result, 0);
        return mixed;
    }
}

public static class EditorAudioPlayer
{
#if UNITY_EDITOR
    private static MethodInfo _playPreviewClipMethod;
    private static MethodInfo _stopAllPreviewClipsMethod;
    private static bool _methodsResolved;

    /// <summary>
    /// Проигрывает клип вне Play Mode через внутренний UnityEditor.AudioUtil.
    /// ВАЖНО: в актуальных версиях Unity метод называется PlayPreviewClip и
    /// НЕ принимает pitch - это ограничение самого Unity API, а не наше.
    /// EditorAudioSource applies pitch/volume to a temporary PCM clip for Edit Mode.
    /// </summary>
    public static void Play(AudioClip clip)
    {
        if (clip == null) return;

        ResolveMethods();

        if (_playPreviewClipMethod == null)
        {
            Debug.LogWarning("EditorAudioPlayer: не найден метод предпрослушки в UnityEditor.AudioUtil для этой версии Unity. " +
                              "Название/сигнатура метода снова поменялись - см. EditorAudioPlayer.cs.");
            return;
        }

        _stopAllPreviewClipsMethod?.Invoke(null, null);
        _playPreviewClipMethod.Invoke(null, new object[] { clip, 0, false });
    }

    public static void Stop()
    {
        ResolveMethods();
        _stopAllPreviewClipsMethod?.Invoke(null, null);
    }

    private static void ResolveMethods()
    {
        if (_methodsResolved) return;
        _methodsResolved = true;

        var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        if (audioUtil == null)
        {
            Debug.LogWarning("EditorAudioPlayer: тип UnityEditor.AudioUtil не найден.");
            return;
        }

        // Актуальная сигнатура: PlayPreviewClip(AudioClip clip, int startSample, bool loop)
        _playPreviewClipMethod = audioUtil.GetMethod(
            "PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public,
            null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) },
            null
        );

        _stopAllPreviewClipsMethod = audioUtil.GetMethod(
            "StopAllPreviewClips",
            BindingFlags.Static | BindingFlags.Public,
            null,
            Type.EmptyTypes,
            null
        );
    }
#endif
}

public static class EditorAudioSource
{
    static AudioSource source;
#if UNITY_EDITOR
    private static AudioClip previewClip;
    private const string PreviewCacheKey = "WrongHousePal.EventSoundPreviewCache";

    // AudioUtil is intended for imported audio. An in-memory clip may report
    // playing without reaching the device on some Editor audio backends.
    private static AudioClip ImportPreview(AudioClip pcm)
    {
        string folder = "Assets/EventSoundPreview_" + Guid.NewGuid().ToString("N");
        string path = folder + "/preview.wav";
        SessionState.SetString(PreviewCacheKey, folder);
        System.IO.Directory.CreateDirectory(folder);
        var data = new float[pcm.samples * pcm.channels];
        if (!pcm.GetData(data, 0)) return null;
        using (var stream = new System.IO.BinaryWriter(System.IO.File.Create(path)))
        {
            int bytes = data.Length * 2;
            stream.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); stream.Write(36 + bytes);
            stream.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); stream.Write(16);
            stream.Write((short)1); stream.Write((short)pcm.channels); stream.Write(pcm.frequency);
            stream.Write(pcm.frequency * pcm.channels * 2); stream.Write((short)(pcm.channels * 2)); stream.Write((short)16);
            stream.Write(System.Text.Encoding.ASCII.GetBytes("data")); stream.Write(bytes);
            foreach (float value in data) stream.Write((short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 32767f));
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
    // AudioUtil accepts neither pitch nor gain, so preview the processed PCM.
    // The authored clip and import settings remain untouched.
    public static AudioClip CreatePreviewClip(EventSoundInstance e)
    {
        if (e == null || e.clip == null) return null;
        float pitch = Mathf.Clamp(e.pitch, -3f, 3f);
        if (Mathf.Abs(pitch) < .001f) return null;
        AudioClip input = e.clip;
        int frames = Mathf.CeilToInt(input.samples / Mathf.Abs(pitch));
        long samples = (long)frames * input.channels;
        if (samples > 30000000 || samples <= 0)
        {
            Debug.LogWarning("EventSound preview is too long at this pitch. Increase pitch or use a shorter clip.");
            return null;
        }
        float[] original = new float[input.samples * input.channels];
        if (!input.GetData(original, 0))
        {
            Debug.LogWarning("EventSound preview needs readable audio data. Use Decompress On Load for this clip.");
            return null;
        }
        float[] output = new float[(int)samples];
        float gain = Mathf.Clamp01(e.volume);
        for (int frame = 0; frame < frames; frame++)
        {
            float position = Mathf.Min(frame * Mathf.Abs(pitch), input.samples - 1);
            if (pitch < 0f) position = input.samples - 1 - position;
            int left = Mathf.FloorToInt(position);
            int right = Mathf.Min(left + 1, input.samples - 1);
            float blend = position - left;
            for (int channel = 0; channel < input.channels; channel++)
                output[frame * input.channels + channel] = gain * Mathf.Lerp(
                    original[left * input.channels + channel], original[right * input.channels + channel], blend);
        }
        var result = AudioClip.Create(input.name + " (EventSound Preview)", frames, input.channels, input.frequency, false);
        result.hideFlags = HideFlags.HideAndDontSave;
        result.SetData(output, 0);
        return result;
    }

    private static void ReleasePreview()
    {
        EditorAudioPlayer.Stop();
        if (previewClip != null) UnityEngine.Object.DestroyImmediate(previewClip);
        previewClip = null;
        string cache = SessionState.GetString(PreviewCacheKey, "");
        if (!string.IsNullOrEmpty(cache))
        {
            SessionState.EraseString(PreviewCacheKey);
            AssetDatabase.DeleteAsset(cache);
        }
    }

    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterPreviewCleanup()
    {
        AssemblyReloadEvents.beforeAssemblyReload += ReleasePreview;
        EditorApplication.quitting += ReleasePreview;
        EditorApplication.playModeStateChanged += _ => ReleasePreview();
    }
#endif

    public static void Play(EventSoundInstance e)
    {
        if (e == null || e.clip == null)
        {
            Debug.LogWarning("EditorAudioSource: клип null - проверьте clipSequence/mods на EventSound.");
            return;
        }

#if UNITY_EDITOR
        // Inspector audition must not depend on a gameplay camera/listener/mixer.
        ReleasePreview();
        previewClip = CreatePreviewClip(e);
        if (previewClip != null)
        {
            var imported = ImportPreview(previewClip);
            if (imported == null)
            {
                Debug.LogError("EventSound: failed to import preview WAV.", e.asset);
                return;
            }
            EditorAudioPlayer.Play(imported);
            Debug.Log($"EventSound Test: '{e.asset?.name}', clip='{e.clip.name}', pitch={e.pitch:F3}, volume={e.volume:F3}, duration={previewClip.length:F2}s. Preview uses 2D audio without the gameplay mixer.", e.asset);
        }
        return;
#else

        // В Play Mode - обычный AudioSource, здесь pitch/volume/дистанция уже работают как надо.
        if (source == null)
        {
            var go = new GameObject("EditorAudioPreview");
            go.hideFlags = HideFlags.HideAndDontSave;
            source = go.AddComponent<AudioSource>();
        }

        source.Stop();
        source.clip = e.clip;
        source.pitch = Mathf.Clamp(e.pitch, -3f, 3f);
        source.volume = e.volume;
        source.outputAudioMixerGroup = e.mixer;
        source.spatialBlend = 0f; // превью всегда 2D
        source.minDistance = e.minDistance;
        source.maxDistance = e.maxDistance;
        source.rolloffMode = e.rolloffMode;

        source.timeSamples = source.pitch < 0f ? e.clip.samples - 1 : 0;
        source.Play();
#endif
    }

    // Полный стоп тестового звука, запущенного кнопкой TestSound -
    // используется кнопкой "Stop Test Sound" в EventSound.
    // Останавливает и Play Mode превью (AudioSource), и Edit Mode
    // превью (через AudioUtil.StopAllPreviewClips).
    public static void Stop()
    {
#if UNITY_EDITOR
        ReleasePreview();
#endif
        if (source != null)
            source.Stop();
    }
}
 
// Замена Sirenix.OdinInspector.SubclassSelector.
// Работает поверх обычного [SerializeReference] средствами чистого Unity API,
// без зависимости от Odin. Используется так:
//
//   [SerializeReference, TypeSelector] public EventMod[] mods;
//
// Рисующий его PropertyDrawer лежит в TypeSelectorDrawer.cs — этот файл
// должен находиться в папке "Editor" (или в asmdef, помеченной как Editor-only),
// т.к. использует UnityEditor API.
public class TypeSelectorAttribute : PropertyAttribute
{
}

