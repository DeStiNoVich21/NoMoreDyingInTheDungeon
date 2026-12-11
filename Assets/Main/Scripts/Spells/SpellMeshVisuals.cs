using System;
using Game.Animations;
using Game.Combat;
using UnityEngine;

namespace Game.Spells
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class SpellMeshVisuals : MonoBehaviour
    {
        [Serializable]
        private struct ElementVisual
        {
            public DamageType Element;
            public Material Material;
            public GameObject Aura;
        }

        [SerializeField] private SpellSystem _spellSystem;
        [SerializeField] private ElementVisual[] _visuals = Array.Empty<ElementVisual>();

        [SerializeField] private ArmAnimator _armAnimator;

        private MeshRenderer _sphere;
        private GameObject _selectedAura;
        private GameObject _activeAura;
        private ParticleSystem[] _activeParticles = Array.Empty<ParticleSystem>();
        private bool _gestureActive;

        private void Awake()
        {
            _sphere = GetComponent<MeshRenderer>();

            foreach (ElementVisual visual in _visuals)
            {
                if (!visual.Aura) continue;
                visual.Aura.SetActive(false);

                foreach (ParticleSystem particles in visual.Aura.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = particles.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;

                    var trails = particles.trails;
                    trails.worldSpace = false;

                    if (particles.TryGetComponent(out ParticleSystemRenderer renderer) &&
                        renderer.renderMode == ParticleSystemRenderMode.Stretch)
                    {
                        renderer.cameraVelocityScale = 0f;
                        renderer.velocityScale = 0f;
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (_spellSystem)
                _spellSystem.ActiveChanged += ShowSpell;

            _gestureActive = _armAnimator && _armAnimator.IsShowingStyleGesture;
            ShowSpell(_spellSystem ? _spellSystem.Active : null, 0);
        }

        private void OnDisable()
        {
            if (_spellSystem)
                _spellSystem.ActiveChanged -= ShowSpell;

            DeactivateAura();
        }

        private void LateUpdate()
        {
            bool gestureActive = _armAnimator && _armAnimator.IsShowingStyleGesture;
            if (_gestureActive != gestureActive)
            {
                _gestureActive = gestureActive;
                _sphere.enabled = !_gestureActive && _sphere.sharedMaterial != null;
                if (_gestureActive)
                {
                    foreach (ParticleSystem particles in _activeParticles)
                        particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                else
                {
                    RefreshAura();
                }
            }

            if (!_gestureActive || !_activeAura) return;
            foreach (ParticleSystem particles in _activeParticles)
                if (particles.IsAlive(false)) return;

            DeactivateAura();
        }

        private void ShowSpell(BasicSpell spell, int _)
        {
            ElementVisual selected = default;
            if (spell)
            {
                foreach (ElementVisual visual in _visuals)
                {
                    if (visual.Element != spell.Element) continue;
                    selected = visual;
                    break;
                }
            }

            _sphere.sharedMaterial = selected.Material;
            _sphere.enabled = !_gestureActive && selected.Material != null;
            _selectedAura = selected.Aura;

            if (!_gestureActive)
                RefreshAura();
        }

        private void RefreshAura()
        {
            if (_activeAura != _selectedAura)
            {
                DeactivateAura();
                if (!_selectedAura) return;

                _activeAura = _selectedAura;
                _activeAura.SetActive(true);
                _activeParticles = _activeAura.GetComponentsInChildren<ParticleSystem>();
            }

            foreach (ParticleSystem particles in _activeParticles)
                if (!particles.isEmitting) particles.Play(false);
        }

        private void DeactivateAura()
        {
            if (_activeAura)
                _activeAura.SetActive(false);

            _activeAura = null;
            _activeParticles = Array.Empty<ParticleSystem>();
        }
    }
}
