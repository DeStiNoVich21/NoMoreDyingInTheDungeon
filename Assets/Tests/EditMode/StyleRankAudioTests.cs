using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class StyleRankAudioTests
    {
        #region Variables & Serialized Fields
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int RankCount = 7;
        private ScriptableObject _settings;
        private AudioClip[] _clips;
        #endregion

        #region Unity Lifecycle
        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance(Type.GetType("Game.Audio.StyleRankAudioSettings, Assembly-CSharp", true));
            _clips = new AudioClip[RankCount];
            string[] fields = { "_dull", "_cunning", "_bold", "_arcane", "_spectacular", "_spellbound", "_sungByBards" };
            for (int rank = 0; rank < RankCount; rank++)
            {
                _clips[rank] = AudioClip.Create("Rank " + rank, 441, 1, 44100, false);
                _settings.GetType().GetField(fields[rank], Fields).SetValue(_settings, _clips[rank]);
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            if (_clips != null)
                foreach (AudioClip clip in _clips)
                    if (clip != null)
                        Object.DestroyImmediate(clip);
        }
        #endregion

        #region Public API
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), TestCase(4), TestCase(5), TestCase(6)]
        public void EachRankUsesItsOwnClip(int rank) => Assert.That(Call("GetClip", rank), Is.SameAs(_clips[rank]));

        [TestCase(-1), TestCase(7)]
        public void UnknownRanksHaveNoClip(int rank) => Assert.That(Call("GetClip", rank), Is.Null);

        [Test]
        public void OneVolumeSettingControlsAllRanks()
        {
            Call("SetVolumeDecibels", -6f);
            Assert.That((float)Property("Gain"), Is.EqualTo(0.501187f).Within(0.00001f));
            Call("SetVolumeDecibels", -80f);
            Assert.That((float)Property("Gain"), Is.Zero);
        }

        [Test]
        public void RankDropsCanBeDisabledWithoutDisablingRankUps()
        {
            _settings.GetType().GetField("_announceRankDrops", Fields).SetValue(_settings, false);
            Assert.That(Call("ShouldAnnounce", 3, 2), Is.True);
            Assert.That(Call("ShouldAnnounce", 2, 3), Is.False);
            Assert.That(Call("ShouldAnnounce", 2, 2), Is.False);
        }

        [Test]
        public void DullCanBeAnnouncedWhenRankFallsToZero()
        {
            _settings.GetType().GetField("_announceRankDrops", Fields).SetValue(_settings, true);
            Assert.That(Call("ShouldAnnounce", 0, 1), Is.True);
        }
        #endregion

        #region Private Logic Methods
        private object Call(string method, params object[] arguments) => _settings.GetType().GetMethod(method, Fields).Invoke(_settings, arguments);
        private object Property(string name) => _settings.GetType().GetProperty(name, Fields).GetValue(_settings);
        #endregion

        #region Event Handlers
        #endregion
    }
}
