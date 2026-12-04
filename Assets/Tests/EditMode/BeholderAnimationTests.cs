using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class BeholderAnimationTests
    {
        #region Variables & Serialized Fields
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Tolerance = 0.02f;
        private Scene _scene;
        private GameObject _root;
        private Component _beholder;
        private Animator _animator;
        private float _duration;
        #endregion

        #region Unity Lifecycle
        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            _root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Main/Prefabs/Enemies/Beholder.prefab"), _scene);
            _animator = _root.GetComponentInChildren<Animator>();
            Assert.That(_animator, Is.Not.Null, "Beholder needs the animated Eye model.");
            _beholder = _root.GetComponent(Gameplay("Game.Enemies.Beholder"));
            Invoke(_root.GetComponent(Gameplay("HealthComponent")), "Awake");
            Invoke(_root.GetComponent(Gameplay("Game.Enemies.EnemyMotor")), "Awake");
            SetField("_chargeSound", null);
            Invoke(_beholder, "Awake");
            _duration = (float)GetField("_chargeTime");
            _animator.Rebind();
            _animator.Update(0f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_beholder != null)
            {
                LineRenderer beam = (LineRenderer)GetField("_beam");
                if (beam != null && beam.sharedMaterial != null) Object.DestroyImmediate(beam.sharedMaterial);
            }
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
        }
        #endregion

        #region Public API
        [Test]
        public void ChargeAnimationUsesTheGameplayChargeDuration()
        {
            Charge(true);
            _animator.Update(_duration * 0.5f);
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            Assert.That(state.IsName("Attack"), Is.True);
            Assert.That(state.normalizedTime, Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void ContinuedChargeDoesNotRestartTheAnimation()
        {
            Charge(true);
            _animator.Update(_duration * 0.5f);
            Charge(true);
            _animator.Update(_duration * 0.1f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(0.6f).Within(Tolerance));
        }

        [Test]
        public void InterruptedChargeReturnsToIdleAndResumesRemainingCharge()
        {
            Charge(true);
            Charge(false);
            _animator.Update(0.2f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            SetField("_charge", 0.35f);
            Charge(true);
            _animator.Update(_duration * 0.1f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(0.45f).Within(Tolerance));
        }

        [Test]
        public void ResetStopsChargingAndRestoresIdleSpeed()
        {
            Charge(true);
            Invoke(_beholder, "OnResetState");
            _animator.Update(0.2f);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            Assert.That(_animator.speed, Is.EqualTo(1f));
            Assert.That((float)_beholder.GetType().GetProperty("Charge").GetValue(_beholder), Is.Zero);
        }
        #endregion

        #region Private Logic Methods
        private void Charge(bool charging)
        {
            _beholder.GetType().GetMethod("SetCharging", Members).Invoke(_beholder, new object[] { charging });
            // Apply Animator.Play before measuring elapsed time in the manually stepped Editor test.
            _animator.Update(0f);
        }
        private object GetField(string name) => _beholder.GetType().GetField(name, Members).GetValue(_beholder);
        private void SetField(string name, object value) => _beholder.GetType().GetField(name, Members).SetValue(_beholder, value);
        private static void Invoke(Component target, string method) => target.GetType().GetMethod(method, Members).Invoke(target, null);
        private static Type Gameplay(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        #endregion

        #region Event Handlers
        #endregion
    }
}
