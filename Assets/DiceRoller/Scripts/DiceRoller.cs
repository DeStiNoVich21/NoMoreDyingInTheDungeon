using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Game.Dice
{
    /// <summary>Rolls a physical die and reports the number on its upper face.</summary>
    [RequireComponent(typeof(DiceSides), typeof(Rigidbody), typeof(Collider))]
    public sealed class DiceRoller : MonoBehaviour, IPointerClickHandler
    {
        [Header("Dice physics")]
        [SerializeField, Min(0f), Tooltip("Начальный импульс по горизонтали.")]
        private float _rollForce = 2.2f;
        [SerializeField, Min(0f), Tooltip("Начальный крутящий импульс.")]
        private float _torque = 2f;
        [SerializeField, Min(0.1f), Tooltip("Максимальное время ожидания остановки.")]
        private float _maxRollTime = 3f;
        [Header("Presentation")]
        [SerializeField, Tooltip("Необязательная подпись результата.")]
        private Text _resultLabel;
        [SerializeField, Tooltip("Вызывается один раз после броска.")]
        private UnityEvent<int> _onRolled = new();

        private Rigidbody _body;
        private DiceSides _sides;
        private Vector3 _origin;
        private float _elapsed;

        /// <summary>Reports the face value after a roll has completed.</summary>
        public event Action<int> Rolled;

        /// <summary>Indicates that the die is still rolling.</summary>
        public bool IsRolling { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _sides = GetComponent<DiceSides>();
            _origin = _body.position;
            _body.isKinematic = true;
        }

        private void OnDisable()
        {
            if (!IsRolling) return;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.isKinematic = true;
            IsRolling = false;
        }

        public void SetOrigin(Vector3 position) => _origin = position;

        /// <summary>Starts a new roll if the die is available.</summary>
        public void Roll()
        {
            if (IsRolling || !isActiveAndEnabled) return;

            _elapsed = 0f;
            IsRolling = true;
            if (_resultLabel) _resultLabel.text = "Rolling…";
            _body.position = _origin;
            _body.rotation = Random.rotationUniform;
            _body.isKinematic = false;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;

            Vector2 direction = Random.insideUnitCircle.normalized;
            _body.AddForce(new Vector3(direction.x, 1.5f, direction.y) * _rollForce,
                ForceMode.Impulse);
            _body.AddTorque(Random.onUnitSphere * _torque, ForceMode.Impulse);
        }

        /// <summary>Starts a roll when clicked by an EventSystem physics raycaster.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Roll();
        }

        /// <summary>
        /// Set by DiceStage when the die lives in its own physics scene: the stage simulates it and calls
        /// <see cref="Step"/>, so rolls keep going while the world's time scale is zero.
        /// </summary>
        public bool ManualStepping { get; set; }

        private void FixedUpdate()
        {
            if (!ManualStepping) Step(Time.fixedDeltaTime);
        }

        /// <summary>Advances roll completion by one physics step.</summary>
        public void Step(float deltaTime)
        {
            if (!IsRolling) return;

            _elapsed += deltaTime;
            if (_elapsed >= _maxRollTime || (_elapsed > 0.3f && _body.IsSleeping()))
                CompleteRoll();
        }

        private void CompleteRoll()
        {
            int result = _sides.GetMatch();
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.isKinematic = true;
            IsRolling = false;
            if (_resultLabel) _resultLabel.text = $"d20 · {result}";
            _onRolled.Invoke(result);
            Rolled?.Invoke(result);
        }
    }
}
