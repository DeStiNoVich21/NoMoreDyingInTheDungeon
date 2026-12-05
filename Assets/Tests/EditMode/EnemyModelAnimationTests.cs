using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class EnemyModelAnimationTests
    {
        #region Variables & Serialized Fields
        private const string PrefabFolder = "Assets/Main/Prefabs/Enemies/";
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Step = 0.05f;
        private const int FinishSteps = 25;
        private Scene _scene;
        private GameObject _enemy;
        private Animator _animator;
        private Component _modelAnimator;
        #endregion

        #region Unity Lifecycle
        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (MonoBehaviour hazard in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                bool projectile = hazard.GetType() == Gameplay("Game.Enemies.EnemyProjectile");
                if ((!projectile && hazard.GetType() != Gameplay("Game.Enemies.EnemyHazard")) ||
                    GetField(hazard, "_owner") as GameObject != _enemy) continue;
                string materialField = projectile ? "_ownedMaterial" : "_material";
                Material material = (Material)GetField(hazard, materialField);
                SetField(hazard, materialField, null);
                if (material != null) Object.DestroyImmediate(material);
                Object.DestroyImmediate(hazard.gameObject);
            }
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
        }
        #endregion

        #region Public API
        [TestCase("Shroom", "MushroomTexture")]
        [TestCase("Crystalite", "BugShieldTexture")]
        [TestCase("Beholder", "EyeTexture")]
        [TestCase("Skeleton Archer", "SkeletonTexture")]
        public void ModelUsesTexturedMeshAndLoopsIdle(string prefab, string texture)
        {
            Initialize(prefab);
            Assert.That(_animator.applyRootMotion, Is.False);
            SkinnedMeshRenderer renderer = _enemy.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sharedMaterial.mainTexture.name, Is.EqualTo(texture));
            Vector3[] initialVertices = SampleMesh(renderer);
            Advance(5);
            CollectionAssert.AreNotEqual(initialVertices, SampleMesh(renderer), "Idle must animate the imported skeleton.");
            Advance(FinishSteps);
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            Assert.That(state.IsName("Idle"), Is.True);
            Assert.That(state.loop, Is.True);
            Assert.That(state.normalizedTime, Is.GreaterThan(1f));
        }

        [Test]
        public void ShroomSporeAttackPlaysJumpThenReturnsToIdle()
        {
            Initialize("Shroom");
            TriggerSpores();
            Advance(3);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Attack"), Is.True);
            Assert.That((bool)_modelAnimator.GetType().GetProperty("Acting").GetValue(_modelAnimator), Is.True);
            Advance(FinishSteps);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
        }

        [Test]
        public void ShroomCooldownDoesNotRestartItsJump()
        {
            Initialize("Shroom");
            TriggerSpores();
            Advance(4);
            float before = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Invoke(_enemy.GetComponent(Gameplay("Game.Enemies.Shroom")), "Tick");
            Advance(1);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(before));
        }

        [Test]
        public void ShroomResetCancelsAttackAndRestoresIdle()
        {
            Initialize("Shroom");
            TriggerSpores();
            Advance(3);
            Invoke(_enemy.GetComponent(Gameplay("Game.Enemies.Shroom")), "OnResetState");
            Advance(3);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            Assert.That((bool)_modelAnimator.GetType().GetProperty("Acting").GetValue(_modelAnimator), Is.False);
        }
        [Test]
        public void SkeletonAnimatesBeforeReleasingAnArrowThenReturnsToIdle()
        {
            Component skeleton = PrepareSkeleton();
            Invoke(skeleton, "Tick");
            Advance(3);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Attack"), Is.True);
            Assert.That(OwnedArrowCount(), Is.Zero);
            SetField(skeleton, "_shootAt", Time.time);
            LogAssert.Expect(LogType.Error, "Destroy may not be called from edit mode! Use DestroyImmediate instead.\nDestroying an object in edit mode destroys it permanently.");
            Invoke(skeleton, "Tick");
            Assert.That(OwnedArrowCount(), Is.EqualTo(1));
            Advance(FinishSteps);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SkeletonCancelsPendingShotOnLostSightOrReset(bool reset)
        {
            Component skeleton = PrepareSkeleton();
            Invoke(skeleton, "Tick");
            Advance(3);
            if (reset) Invoke(skeleton, "OnResetState");
            else
            {
                Component vision = _enemy.GetComponent(Gameplay("Game.Enemies.EnemyVision"));
                vision.GetType().GetProperty("CanSee").SetValue(vision, false);
                Invoke(skeleton, "Tick");
            }
            Advance(3);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            Assert.That((float)GetField(skeleton, "_shootAt"), Is.LessThan(0f));
            Assert.That(OwnedArrowCount(), Is.Zero);
        }
        #endregion

        #region Private Logic Methods
        private Component PrepareSkeleton()
        {
            Initialize("Skeleton Archer");
            Component skeleton = _enemy.GetComponent(Gameplay("Game.Enemies.SkeletonArcher"));
            Invoke(skeleton, "Awake");
            skeleton.GetType().BaseType.GetProperty("State").SetValue(skeleton, Enum.Parse(Gameplay("Game.Enemies.Awareness"), "Combat"));
            Component vision = _enemy.GetComponent(Gameplay("Game.Enemies.EnemyVision"));
            vision.GetType().GetProperty("CanSee").SetValue(vision, true);
            vision.GetType().GetProperty("LastSeenPosition").SetValue(vision, Vector3.forward);
            return skeleton;
        }

        private int OwnedArrowCount()
        {
            int count = 0;
            foreach (MonoBehaviour item in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (item.GetType() == Gameplay("Game.Enemies.EnemyProjectile") && GetField(item, "_owner") as GameObject == _enemy) count++;
            return count;
        }
        private void Initialize(string prefab)
        {
            _enemy = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + prefab + ".prefab"), _scene);
            _animator = _enemy.GetComponentInChildren<Animator>();
            Assert.That(_animator, Is.Not.Null, "Enemy prefab must contain its animated model.");
            _modelAnimator = _enemy.GetComponentInChildren(Gameplay("Game.Animations.ModelAnimator"));
            Invoke(_enemy.GetComponent(Gameplay("HealthComponent")), "Awake");
            Invoke(_enemy.GetComponent(Gameplay("Game.Enemies.EnemyMotor")), "Awake");
            _animator.Rebind();
            _animator.Update(0f);
            if (_modelAnimator != null)
            {
                Invoke(_modelAnimator, "Awake");
                Invoke(_modelAnimator, "PlayIdle");
            }
        }

        private void TriggerSpores()
        {
            Component shroom = _enemy.GetComponent(Gameplay("Game.Enemies.Shroom"));
            Invoke(shroom, "Awake");
            shroom.GetType().BaseType.GetProperty("State").SetValue(shroom, Enum.Parse(Gameplay("Game.Enemies.Awareness"), "Combat"));
            Component vision = _enemy.GetComponent(Gameplay("Game.Enemies.EnemyVision"));
            vision.GetType().GetProperty("CanSee").SetValue(vision, true);
            vision.GetType().GetProperty("LastSeenPosition").SetValue(vision, Vector3.forward);
            // The existing runtime-only spore effect removes its primitive collider with Destroy.
            LogAssert.Expect(LogType.Error, "Destroy may not be called from edit mode! Use DestroyImmediate instead.\nDestroying an object in edit mode destroys it permanently.");
            Invoke(shroom, "Tick");
        }

        private static Vector3[] SampleMesh(SkinnedMeshRenderer renderer)
        {
            Mesh mesh = new Mesh();
            renderer.BakeMesh(mesh);
            Vector3[] vertices = mesh.vertices;
            Object.DestroyImmediate(mesh);
            return vertices;
        }

        private void Advance(int steps)
        {
            for (int index = 0; index < steps; index++)
            {
                _animator.Update(Step);
                if (_modelAnimator != null) Invoke(_modelAnimator, "Update");
            }
        }

        private static Type Gameplay(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static void Invoke(Component target, string name) => target.GetType().GetMethod(name, Members).Invoke(target, null);
        private static object GetField(Component target, string name) => target.GetType().GetField(name, Members).GetValue(target);
        private static void SetField(Component target, string name, object value) => target.GetType().GetField(name, Members).SetValue(target, value);
        #endregion

        #region Event Handlers
        #endregion
    }
}
