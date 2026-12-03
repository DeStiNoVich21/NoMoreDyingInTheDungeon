using UnityEngine;
using UnityEngine.Events;

namespace Game.Spells
{
    /// <summary>
    /// Особый объект для молнии (громоотвод, катушка, кристалл): снаряд молнии в него перекидывается,
    /// как во врага, и продолжает цепь дальше. OnStruck — для дверей, ловушек, механизмов.
    /// </summary>
    public sealed class LightningConductor : MonoBehaviour
    {
        [SerializeField, Tooltip("Молния тянется к нему при поиске следующей цели цепи.")]
        private bool _attractsChain = true;

        public UnityEvent OnStruck = new();

        public bool AttractsChain => _attractsChain && isActiveAndEnabled;

        internal void Strike() => OnStruck?.Invoke();
    }
}
