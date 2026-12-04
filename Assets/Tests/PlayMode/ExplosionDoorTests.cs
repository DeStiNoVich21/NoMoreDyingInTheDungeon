using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class ExplosionDoorTests
    {
        #region Variables & Serialized Fields
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Radius = 4f;
        private static readonly Vector3 Origin = new Vector3(0f, 1000f, 0f);
        private GameObject _root;
        #endregion

        #region Unity Lifecycle
        [SetUp]
        public void SetUp() => _root = new GameObject("Explosion door tests");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }
        #endregion

        #region Public API
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ExplosionActivatesNearbyDestructibleExactlyOnce(bool mimic, bool breakable)
        {
            Component target = CreateTarget(breakable, Origin + Vector3.right * 2f, Vector3.one);
            GameObject extraCollider = Create("Second collider", target.transform.position);
            extraCollider.transform.SetParent(target.transform);
            extraCollider.AddComponent<BoxCollider>();
            UnityEvent reaction = (UnityEvent)GetField(target, breakable ? "_onBroken" : "_onOpened");
            int reactions = 0;
            UnityAction listener = () => reactions++;
            reaction.AddListener(listener);
            try
            {
                Detonate(mimic);
                Assert.That(reactions, Is.EqualTo(1));
                if (!breakable)
                    Assert.That((bool)target.GetType().GetProperty("IsOpen").GetValue(target), Is.True);
            }
            finally
            {
                reaction.RemoveListener(listener);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExplosionUsesColliderSurfaceAndLeavesDistantDoorClosed(bool mimic)
        {
            Component touching = CreateTarget(false, Origin + Vector3.right * 5f, new Vector3(4f, 1f, 1f));
            Component distant = CreateTarget(false, Origin + Vector3.left * 6f, Vector3.one);
            Detonate(mimic);
            Assert.That((bool)touching.GetType().GetProperty("IsOpen").GetValue(touching), Is.True);
            Assert.That((bool)distant.GetType().GetProperty("IsOpen").GetValue(distant), Is.False);
        }

        [Test]
        public void ProjectileWithoutExplosionDoesNotOpenDoor()
        {
            Component door = CreateTarget(false, Origin + Vector3.right, Vector3.one);
            Detonate(false, 0f);
            Assert.That((bool)door.GetType().GetProperty("IsOpen").GetValue(door), Is.False);
        }
        #endregion

        #region Private Logic Methods
        private GameObject Create(string name, Vector3 position)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(_root.transform);
            item.transform.position = position;
            return item;
        }

        private Component CreateTarget(bool breakable, Vector3 position, Vector3 size)
        {
            GameObject item = Create("Destructible", position);
            item.AddComponent<BoxCollider>().size = size;
            Component target = item.AddComponent(Gameplay("Game.Interactables." + (breakable ? "DashBreakable" : "DashDoor")));
            if (!breakable)
                SetField(target, "_mode", Enum.Parse(Gameplay("Game.Interactables.DashDoor+OpenMode"), "SlideUp"));
            return target;
        }

        private void Detonate(bool mimic, float radius = Radius)
        {
            Physics.SyncTransforms();
            GameObject source = Create("Explosion source", Origin);
            if (mimic)
            {
                Component chest = source.AddComponent(Gameplay("Game.Interactables.MimicChest"));
                SetField(chest, "_radius", radius);
                SetField(chest, "_launch", 0f);
                Component health = source.GetComponent(Gameplay("HealthComponent"));
                health.GetType().GetMethod("SetHealth").Invoke(health, new object[] { 0f });
            }
            else
            {
                Component projectile = source.AddComponent(Gameplay("Game.Spells.Projectile"));
                object settings = Activator.CreateInstance(Gameplay("Game.Spells.ProjectileSettings"));
                settings.GetType().GetField("ExplosionRadius").SetValue(settings, radius);
                settings.GetType().GetField("HitMask").SetValue(settings, (LayerMask)Physics.DefaultRaycastLayers);
                settings.GetType().GetField("Type").SetValue(settings, Enum.Parse(Gameplay("Game.Combat.DamageType"), "Fire"));
                SetField(projectile, "_settings", settings);
                projectile.GetType().GetMethod("Explode", Members).Invoke(projectile, new object[] { Origin });
            }
        }

        private static Type Gameplay(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object GetField(Component target, string name) => target.GetType().GetField(name, Members).GetValue(target);
        private static void SetField(Component target, string name, object value) => target.GetType().GetField(name, Members).SetValue(target, value);
        #endregion

        #region Event Handlers
        #endregion
    }
}
