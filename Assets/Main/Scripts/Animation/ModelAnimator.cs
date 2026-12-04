using Game.Enemies;
using UnityEngine;

namespace Game.Animations
{
    public sealed class ModelAnimator : MonoBehaviour
    {
        [SerializeField, Tooltip("Пусто — ищется в детях.")] private Animator _animator;
        [SerializeField, Tooltip("Стейт покоя, крутится по кругу.")] private string _idle = "Idle";
        [SerializeField, Tooltip("Стейт действия (атака), после него — обратно в покой.")] private string _action = "Attack";
        [SerializeField, Min(0f)] private float _fade = 0.08f;
        [SerializeField, Range(0.1f, 1f), Tooltip("На какой доле действия возвращаемся в покой.")] private float _actionExit = 0.95f;
        [SerializeField, Min(0.1f), Tooltip("Скорость проигрывания действия.")] private float _actionSpeed = 1f;

        [Header("Покой от скорости")]
        [SerializeField, Tooltip("Пусто — ищется в родителях. Покой ускоряется, пока враг движется.")] private EnemyMotor _motor;
        [SerializeField, Min(0.1f)] private float _referenceSpeed = 4f;
        [SerializeField, Min(1f)] private float _maxIdleSpeed = 2.2f;

        private int _idleHash;
        private int _actionHash;
        private bool _acting;
        private bool _frozen;

        public bool Acting => _acting;
        public float ActionProgress { get; private set; }

        private void Awake()
        {
            if (!_animator) _animator = GetComponentInChildren<Animator>(true);
            if (!_motor) _motor = GetComponentInParent<EnemyMotor>();
            _idleHash = Resolve(_idle);
            _actionHash = Resolve(_action);
        }

        private void OnEnable() => PlayIdle();

        public void PlayIdle()
        {
            _acting = false;
            ActionProgress = 0f;
            if (!_animator || _idleHash == 0) return;
            _animator.speed = _frozen ? 0f : 1f;
            _animator.CrossFadeInFixedTime(_idleHash, _fade, 0);
        }

        public void PlayAction()
        {
            if (!_animator || _actionHash == 0 || _frozen) return;
            _acting = true;
            ActionProgress = 0f;
            _animator.speed = _actionSpeed;
            _animator.CrossFadeInFixedTime(_actionHash, _fade, 0, 0f);
        }

        public void Freeze(bool frozen, float idleTime = 0f)
        {
            _frozen = frozen;
            if (!_animator) return;
            if (frozen)
            {
                _acting = false;
                if (_idleHash != 0) _animator.Play(_idleHash, 0, idleTime);
                _animator.Update(0f);
                _animator.speed = 0f;
                return;
            }

            _animator.speed = 1f;
            PlayIdle();
        }

        private void Update()
        {
            if (!_animator || _frozen) return;
            AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);

            if (_acting)
            {
                if (info.shortNameHash != _actionHash) return;
                ActionProgress = info.normalizedTime;
                if (info.normalizedTime >= _actionExit && !_animator.IsInTransition(0)) PlayIdle();
                return;
            }

            if (info.shortNameHash == _idleHash && !info.loop && info.normalizedTime >= 1f)
                _animator.Play(_idleHash, 0, info.normalizedTime % 1f);

            float speed = _motor ? new Vector3(_motor.Velocity.x, 0f, _motor.Velocity.z).magnitude : 0f;
            _animator.speed = Mathf.Lerp(1f, _maxIdleSpeed, Mathf.Clamp01(speed / _referenceSpeed));
        }

        private int Resolve(string state)
        {
            if (!_animator || string.IsNullOrEmpty(state)) return 0;
            int hash = Animator.StringToHash(state);
            if (_animator.HasState(0, hash)) return hash;
            Debug.LogWarning($"ModelAnimator: в контроллере нет стейта '{state}'.", this);
            return 0;
        }
    }
}
