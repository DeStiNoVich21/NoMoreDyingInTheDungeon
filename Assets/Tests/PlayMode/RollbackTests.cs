using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class RollbackTests
    {
        // Gameplay is currently in the predefined Assembly-CSharp, which asmdefs cannot reference.
        private static Type Gameplay(string name) =>
            Type.GetType(name + ", Assembly-CSharp", throwOnError: true);

        private static Type Rollback(string name) => Gameplay("Game.Gameplay.Rollback." + name);

        private GameObject _root;
        private Component _service;
        private Component _health;
        private Component[] _sections;
        private GameObject[] _targets;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = new GameObject("Rollback Test");
            GameObject player = Create("Player", _root.transform);
            _health = player.AddComponent(Gameplay("HealthComponent"));
            Component movement = player.AddComponent(Gameplay("Movement"));
            Transform sectionRoot = Create("Sections", _root.transform).transform;
            _sections = new Component[3];
            _targets = new GameObject[3];

            for (int index = 0; index < _sections.Length; index++)
            {
                GameObject section = Create("Section " + index, sectionRoot);
                section.transform.position = new Vector3(index * 20f, 100f, 0f);
                _sections[index] = section.AddComponent(Rollback("SectionCheckpoint"));
                section.GetComponent<BoxCollider>().isTrigger = true;
                Rigidbody body = section.GetComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                _targets[index] = Create("Target", section.transform);
                _targets[index].AddComponent(Rollback("ResettableObject"));
            }

            _service = _root.AddComponent(Rollback("RollbackService"));
            SetField(_service, "_player", movement);
            SetField(_service, "_sectionsRoot", sectionRoot);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NextCheckpointCanActivateAfterDeath()
        {
            Reach(1);
            Die();
            yield return WaitForRespawn();
            Reach(2);
            Assert.That(Property("ActiveSection"), Is.SameAs(_sections[2]));
        }

        [UnityTest]
        public IEnumerator RespawnKeepsEarlierContentAndResetsCurrentAndLaterSections()
        {
            Reach(1);
            foreach (GameObject target in _targets)
                target.SetActive(false);

            Die();
            yield return WaitForRespawn();

            Assert.That(_targets[0].activeSelf, Is.False);
            Assert.That(_targets[1].activeSelf, Is.True);
            Assert.That(_targets[2].activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator RespawnDespawnsTrackedProjectile()
        {
            GameObject projectile = Create("Projectile", _root.transform);
            Component transient = projectile.AddComponent(Rollback("TransientObject"));
            transient.GetType().GetMethod("Bind").Invoke(transient, new object[] { _service });

            Die();
            yield return WaitForRespawn();
            Assert.That(projectile == null, Is.True);
        }

        [UnityTest]
        public IEnumerator FallsSpendHealthAndLethalFallRestoresIt()
        {
            FieldInfo current = _health.GetType().GetField("currentHealth");
            MethodInfo fall = _service.GetType().GetMethod("Fall");

            fall.Invoke(_service, new object[] { 25f });
            yield return WaitForRespawn();
            Assert.That(current.GetValue(_health), Is.EqualTo(75f));

            fall.Invoke(_service, new object[] { 75f });
            for (int frame = 0; frame < 10 && (int)Property("RespawnCount") < 2; frame++)
                yield return null;

            Assert.That(Property("RespawnCount"), Is.EqualTo(2));
            Assert.That(current.GetValue(_health), Is.EqualTo(100f));
        }

        private void Reach(int index) =>
            _service.GetType().GetMethod("ReachCheckpoint").Invoke(_service, new object[] { _sections[index] });

        private void Die()
        {
            object manual = Enum.Parse(Rollback("DeathCause"), "Manual");
            _service.GetType().GetMethod("Die").Invoke(_service, new[] { manual, (object)false });
        }

        private IEnumerator WaitForRespawn()
        {
            for (int frame = 0; frame < 10 && (int)Property("RespawnCount") == 0; frame++)
                yield return null;

            yield return null;
            Assert.That(Property("RespawnCount"), Is.EqualTo(1));
        }

        private object Property(string name) => _service.GetType().GetProperty(name).GetValue(_service);

        private static void SetField(Component target, string name, Object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static GameObject Create(string name, Transform parent)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent);
            return gameObject;
        }
    }
}
