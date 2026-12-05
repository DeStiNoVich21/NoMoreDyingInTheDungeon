using Game.Core;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>Подобран кристалл маны — для звука, эффекта и очков стиля (в воздухе +30).</summary>
    public readonly struct ManaCrystalEvent
    {
        public readonly Vector3 Point;
        public readonly int Slots;
        public readonly bool InAir;
        public ManaCrystalEvent(Vector3 point, int slots, bool inAir)
        {
            Point = point;
            Slots = slots;
            InAir = inAir;
        }
    }

    /// <summary>
    /// Кристалл маны: триггер, при касании игроком даёт ячейки и сбрасывает откаты, затем выключается.
    /// Вернуть его при откате уровня — повесь ResettableObject.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ManaCrystal : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("Сколько ячеек даёт. Большие кристаллы — больше.")]
        private int _slots = 1;
        [SerializeField, Tooltip("Сбросить откаты всех спеллов.")]
        private bool _resetCooldowns = true;
        [SerializeField, Min(0f), Tooltip("Через сколько секунд появится снова. 0 — только при откате уровня.")]
        private float _respawnTime;

        public event System.Action Collected;

        private int _pickups;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var system = other.GetComponentInParent<SpellSystem>();
            if (!system || system.Movement.Frozen) return;

            system.Mana.Add(_slots);
            if (_resetCooldowns) system.ResetCooldowns();
            EventBus.Raise(new ManaCrystalEvent(transform.position, _slots, system.Movement.IsInAir));
            Collected?.Invoke();

            gameObject.SetActive(false);
            int pickup = ++_pickups;
            if (_respawnTime > 0f) system.StartCoroutine(Respawn(pickup));
        }

        private System.Collections.IEnumerator Respawn(int pickup)
        {
            yield return new WaitForSeconds(_respawnTime);
            if (this && pickup == _pickups) gameObject.SetActive(true);
        }
    }
}
