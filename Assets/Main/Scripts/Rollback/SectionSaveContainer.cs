using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class SectionSaveContainer : MonoBehaviour, IResettable
    {
        private const string LiveName = "[Live]";
        private const string TemplateName = "[Template]";

        private Transform _live;
        private Transform _template;

        public int ResetOrder => -1000;

        public event Action<GameObject> Respawned;

        public GameObject Live => _live ? _live.gameObject : null;

        private void Awake() => Snapshot();

        public void CaptureInitialState() => Snapshot();

        public void ResetState()
        {
            if (!_template) return;
            if (_live)
            {
                _live.gameObject.SetActive(false);
                Destroy(_live.gameObject);
            }

            _live = Instantiate(_template, transform, false);
            _live.name = LiveName;
            _live.gameObject.SetActive(true);
            Respawned?.Invoke(_live.gameObject);
        }

        private void Snapshot()
        {
            if (_template) return;

            var children = new List<Transform>(transform.childCount);
            foreach (Transform child in transform) children.Add(child);

            var live = new GameObject(LiveName).transform;
            live.SetParent(transform, false);
            foreach (Transform child in children) child.SetParent(live, true);
            _live = live;

            var holder = new GameObject(TemplateName);
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            _template = Instantiate(live, holder.transform, false);
            _template.name = LiveName;
        }

        internal static bool Owns(Component component)
        {
            SectionSaveContainer container = component.GetComponentInParent<SectionSaveContainer>(true);
            return container && container != component;
        }
    }
}
