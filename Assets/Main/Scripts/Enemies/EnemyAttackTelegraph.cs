using Game.Audio;
using UnityEngine;

namespace Game.Enemies
{
    internal sealed class EnemyAttackTelegraph
    {
        private const string FlarePath = "Shaders/EnemyAttackFlare";
        private const float FlareSize = 5.1f;

        private static Sprite _sprite;
        private static Material _material;
        private static EventSound _warningSound;

        private SpriteRenderer _flare;
        private bool _active;

        public void Show(Transform owner, Vector3 position, float progress)
        {
            if (!_active)
            {
                _active = true;
                if (!_warningSound) _warningSound = Resources.Load<EventSound>("Audio/EnemyAttackWarning");
                AudioManager.Instance.PlayAt(_warningSound, position);
                if (!_flare) _flare = CreateFlare(owner);
            }

            if (!_flare) return;
            progress = Mathf.Clamp01(progress);
            float scale = progress < 0.3f
                ? Mathf.SmoothStep(0f, 1f, progress / 0.3f)
                : 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.3f) / 0.7f);
            Transform flare = _flare.transform;
            flare.position = position;
            flare.localScale = Vector3.one * (FlareSize * scale);
            _flare.enabled = true;
        }

        public void Clear()
        {
            _active = false;
            if (_flare) _flare.enabled = false;
        }

        private static SpriteRenderer CreateFlare(Transform owner)
        {
            if (!_sprite) _sprite = Resources.Load<Sprite>(FlarePath);
            if (!_material) _material = Resources.Load<Material>(FlarePath + "Material");
            if (!_sprite || !_material) return null;

            var flare = new GameObject("Attack Telegraph") { layer = owner.gameObject.layer };
            flare.transform.SetParent(owner, false);
            var renderer = flare.AddComponent<SpriteRenderer>();
            renderer.sprite = _sprite;
            renderer.sharedMaterial = _material;
            return renderer;
        }
    }
}
