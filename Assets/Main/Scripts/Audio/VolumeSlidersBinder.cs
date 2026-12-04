using UnityEngine;
using UnityEngine.UI;

namespace Game.Audio
{
    /// <summary>Binds optional settings-menu sliders to <see cref="VolumeSettings"/>.</summary>
    public sealed class VolumeSlidersBinder : MonoBehaviour
    {
        [SerializeField] private Slider _master;
        [SerializeField] private Slider _music;
        [SerializeField] private Slider _sfx;

        private void OnEnable()
        {
            Bind(_master, VolumeSettings.Master);
            Bind(_music, VolumeSettings.Music);
            Bind(_sfx, VolumeSettings.Sfx);
        }

        private void OnDisable()
        {
            if (_master) _master.onValueChanged.RemoveAllListeners();
            if (_music) _music.onValueChanged.RemoveAllListeners();
            if (_sfx) _sfx.onValueChanged.RemoveAllListeners();
        }

        public void ExitGame() => Application.Quit();

        private static void Bind(Slider slider, string parameter)
        {
            if (!slider) return;
            slider.SetValueWithoutNotify(VolumeSettings.Get(parameter));
            slider.onValueChanged.AddListener(v => VolumeSettings.Set(parameter, v));
        }
    }
}
