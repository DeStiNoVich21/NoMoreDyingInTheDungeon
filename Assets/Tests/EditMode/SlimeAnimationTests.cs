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
    public sealed class SlimeAnimationTests
    {
        #region Variables & Serialized Fields
        private const string PrefabPath = "Assets/Main/Prefabs/Slime.prefab";
        private const string IdleState = "SlimeCubeIdle";
        private const string JumpState = "SlimeCubeJump";
        private const float Step = 0.05f;
        private const int CompletionSteps = 20;
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Scene _scene;
        private GameObject _slime;
        private Animator _animator;
        private Component _trampoline;
        private Component _movement;
        #endregion

        #region Unity Lifecycle
        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            _slime = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), _scene);
            _trampoline = _slime.GetComponent(Gameplay("Game.Gameplay.Trampoline"));
            _animator = _slime.GetComponent<Animator>();
            GameObject player = new GameObject("Bounce Test Player");
            SceneManager.MoveGameObjectToScene(player, _scene);
            _movement = player.AddComponent(Gameplay("Movement"));
            Invoke(_movement, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }
        #endregion

        #region Public API
        [Test]
        public void SlimeLoopsIdleWhenNobodyBounces()
        {
            InitializeSlime();
            Advance(CompletionSteps);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName(IdleState), Is.True);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).loop, Is.True);
        }

        [Test]
        public void SuccessfulBouncePlaysJumpThenReturnsToIdle()
        {
            InitializeSlime();
            Land();
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName(JumpState), Is.True);
            Assert.That((float)GetField(_movement, "_verticalVelocity"), Is.GreaterThan(0f));
            Advance(CompletionSteps);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName(IdleState), Is.True);
        }

        [Test]
        public void JumpDeformsTheModelWithoutMovingTheSurfaceCollider()
        {
            InitializeSlime();
            EditorCurveBinding binding = new EditorCurveBinding
            {
                path = "SlimeCube/Main",
                type = typeof(Transform),
                propertyName = "m_LocalScale.y"
            };
            Transform model = AnimationUtility.GetAnimatedObject(_slime, binding) as Transform;
            Assert.That(model, Is.Not.Null, "Jump curves must bind to the visible slime model.");
            Vector3 initialScale = model.localScale;
            BoxCollider surface = _slime.GetComponent<BoxCollider>();
            Bounds initialBounds = surface.bounds;
            Land();
            Advance(3);
            Assert.That(Vector3.Distance(model.localScale, initialScale), Is.GreaterThan(0.001f));
            Assert.That(surface.bounds.center, Is.EqualTo(initialBounds.center));
            Assert.That(surface.bounds.size, Is.EqualTo(initialBounds.size));
        }

        [Test]
        public void DuplicateContactDoesNotRestartJump()
        {
            InitializeSlime();
            Land();
            Advance(3);
            float before = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Invoke(_trampoline, "Bounce", _movement);
            Advance(2);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(before));
        }

        [Test]
        public void FrozenPlayerDoesNotPlayJump()
        {
            InitializeSlime();
            _movement.GetType().GetProperty("Frozen").SetValue(_movement, true);
            SetField(_movement, "_verticalVelocity", -10f);
            Invoke(_trampoline, "Bounce", _movement);
            Advance(2);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName(IdleState), Is.True);
        }

        [Test]
        public void ASecondLandingCanRestartAnActiveJump()
        {
            InitializeSlime();
            Land();
            Advance(4);
            float before = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Land();
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName(JumpState), Is.True);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.LessThan(before));
        }

        [Test]
        public void ATrampolineWithoutAnAnimatorStillBounces()
        {
            GameObject pad = new GameObject("Plain Trampoline");
            SceneManager.MoveGameObjectToScene(pad, _scene);
            Component trampoline = pad.AddComponent(Gameplay("Game.Gameplay.Trampoline"));
            Invoke(trampoline, "Awake");
            SetField(_movement, "_verticalVelocity", -10f);
            Invoke(trampoline, "Bounce", _movement);
            Assert.That((float)GetField(_movement, "_verticalVelocity"), Is.GreaterThan(0f));
        }
        #endregion

        #region Private Logic Methods
        private void InitializeSlime()
        {
            Assert.That(_animator, Is.Not.Null, "Slime prefab needs an explicitly wired Animator.");
            Assert.That(_animator.runtimeAnimatorController, Is.Not.Null);
            Invoke(_trampoline, "Awake");
            _animator.Rebind();
            _animator.Update(0f);
        }

        private void Land()
        {
            SetField(_movement, "_verticalVelocity", -10f);
            Invoke(_trampoline, "Bounce", _movement);
            Advance(2);
        }

        private void Advance(int steps)
        {
            for (int index = 0; index < steps; index++)
                _animator.Update(Step);
        }

        private static Type Gameplay(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static void Invoke(Component target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, InstanceMembers).Invoke(target, arguments);
        private static object GetField(Component target, string name) =>
            target.GetType().GetField(name, InstanceMembers).GetValue(target);
        private static void SetField(Component target, string name, object value) =>
            target.GetType().GetField(name, InstanceMembers).SetValue(target, value);
        #endregion

        #region Event Handlers
        #endregion
    }
}
