using Game.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Spells
{
    [RequireComponent(typeof(Collider))]
    public sealed class SpellUnlockTrigger : MonoBehaviour
    {
        public enum Action { Unlock, Lock, UnlockAll, LockAll }

        [SerializeField] private Action _action = Action.Unlock;
        [SerializeField, Tooltip("Какой спелл (по стихии). Не нужно для UnlockAll/LockAll.")]
        private DamageType _element = DamageType.Fire;
        [SerializeField, Tooltip("Сработать один раз и выключить объект.")] private bool _once = true;
        [SerializeField] private UnityEvent _onTriggered = new();

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var spells = other.GetComponentInParent<SpellSystem>();
            if (!spells) return;

            switch (_action)
            {
                case Action.Unlock: spells.SetUnlocked(_element, true); break;
                case Action.Lock: spells.SetUnlocked(_element, false); break;
                case Action.UnlockAll: spells.UnlockAll(); break;
                case Action.LockAll: spells.LockAll(); break;
            }

            _onTriggered.Invoke();
            if (_once) gameObject.SetActive(false);
        }
    }
}
