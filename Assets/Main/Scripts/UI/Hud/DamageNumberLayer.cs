using System.Collections.Generic;
using Game.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    public sealed class DamageNumberLayer
    {
        private struct Style
        {
            public float FromBelow;
            public float RandomX;
            public float StartRotation;
            public float EndRotation;
            public Vector2 MoveX;
            public Vector2 MoveY;
            public bool MoveBack;
            public float StartScale;
            public float EndScale;
            public float PopScale;
            public float PopDuration;
            public float ShakeStrength;
            public float ShakeDuration;
            public float FadeIn;
            public float FadeOut;
            public float Duration;
        }

        private sealed class Number
        {
            public Label Label;
            public Vector3 World;
            public Vector2 Start;
            public Vector2 Move;
            public float Rotation;
            public float EndRotation;
            public float Born;
            public Style Style;
        }

        private static readonly Style Normal = new()
        {
            FromBelow = 16f,
            RandomX = 24f,
            StartRotation = 5f,
            EndRotation = 0f,
            MoveX = new Vector2(-30f, 30f),
            MoveY = new Vector2(80f, 130f),
            MoveBack = false,
            StartScale = 0.75f,
            EndScale = 1.5f,
            PopScale = 1.15f,
            PopDuration = 0.08f,
            FadeIn = 0.06f,
            FadeOut = 0.25f,
            Duration = 0.5f,
        };

        private static readonly Style Lethal = new()
        {
            FromBelow = 30f,
            RandomX = 24f,
            StartRotation = 8f,
            EndRotation = 25f,
            MoveX = new Vector2(-70f, 70f),
            MoveY = new Vector2(180f, 260f),
            MoveBack = true,
            StartScale = 0.45f,
            EndScale = 2.6f,
            PopScale = 1.15f,
            PopDuration = 0.08f,
            ShakeStrength = 24f,
            ShakeDuration = 0.18f,
            FadeIn = 0.04f,
            FadeOut = 0.35f,
            Duration = 1f,
        };

        private readonly VisualElement _layer;
        private readonly Camera _camera;
        private readonly List<Number> _active = new();
        private readonly Stack<Label> _pool = new();
        private IVisualElementScheduledItem _tick;

        public DamageNumberLayer(VisualElement layer, Camera camera)
        {
            _layer = layer;
            _camera = camera;
            _layer.pickingMode = PickingMode.Ignore;
        }

        public void Show(in HitInfo hit)
        {
            if (_layer == null || !_camera || hit.DamageDealt <= 0f) return;

            float damage = hit.DamageDealt;
            string text = Mathf.Approximately(damage, Mathf.Round(damage)) ? Mathf.RoundToInt(damage).ToString() : damage.ToString("0.#");
            Style style = hit.IsLethal ? Lethal : Normal;

            Label label = _pool.Count > 0 ? _pool.Pop() : CreateLabel();
            label.text = text;
            label.EnableInClassList("damage-number--lethal", hit.IsLethal);
            label.style.opacity = style.FadeIn > 0f ? 0f : 1f;
            _layer.Add(label);

            var number = new Number
            {
                Label = label,
                World = hit.GetPosition(),
                Start = new Vector2(Random.Range(-style.RandomX, style.RandomX), style.FromBelow),
                Move = new Vector2(Random.Range(style.MoveX.x, style.MoveX.y), -Random.Range(style.MoveY.x, style.MoveY.y)),
                Rotation = Random.Range(-style.StartRotation, style.StartRotation),
                EndRotation = style.EndRotation > 0f ? Random.Range(-style.EndRotation, style.EndRotation) : float.NaN,
                Born = Time.unscaledTime,
                Style = style,
            };
            _active.Add(number);
            Place(number);

            if (_tick == null) _tick = _layer.schedule.Execute(Tick).Every(0);
            else _tick.Resume();
        }

        public void Clear()
        {
            foreach (Number number in _active) Release(number.Label);
            _active.Clear();
        }

        private Label CreateLabel()
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("damage-number");
            return label;
        }

        private void Tick()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Number number = _active[i];
                if (Place(number)) continue;
                Release(number.Label);
                _active.RemoveAt(i);
            }

            if (_active.Count == 0) _tick.Pause();
        }

        private bool Place(Number number)
        {
            Style style = number.Style;
            float age = Time.unscaledTime - number.Born;
            if (age >= style.Duration) return false;

            Vector3 viewport = _camera.WorldToViewportPoint(number.World);
            Label label = number.Label;
            if (viewport.z <= 0f || label.panel == null)
            {
                label.style.visibility = Visibility.Hidden;
                return true;
            }

            label.style.visibility = Visibility.Visible;
            Vector2 anchor = RuntimePanelUtils.CameraTransformWorldToPanel(label.panel, number.World, _camera);
            float t = Mathf.Clamp01(age / style.Duration);
            float moveT = style.MoveBack ? EaseOutBack(t) : 1f - (1f - t) * (1f - t);

            Vector2 offset = number.Start + number.Move * moveT;
            if (style.ShakeDuration > 0f && age < style.ShakeDuration)
                offset += Random.insideUnitCircle * (style.ShakeStrength * (1f - age / style.ShakeDuration));

            label.style.left = anchor.x + offset.x;
            label.style.top = anchor.y + offset.y;

            float scale = Mathf.LerpUnclamped(style.StartScale, style.EndScale, EaseOutBack(t));
            if (style.PopDuration > 0f && age < style.PopDuration * 2f)
            {
                float pop = age < style.PopDuration ? age / style.PopDuration : 2f - age / style.PopDuration;
                scale *= Mathf.Lerp(1f, style.PopScale, pop);
            }
            label.style.scale = new Scale(new Vector3(scale, scale, 1f));

            float rotation = float.IsNaN(number.EndRotation) ? number.Rotation : Mathf.Lerp(number.Rotation, number.EndRotation, t);
            label.style.rotate = new Rotate(rotation);

            float alpha = style.FadeIn > 0f ? Mathf.Clamp01(age / style.FadeIn) : 1f;
            float fadeStart = style.Duration - style.FadeOut;
            if (style.FadeOut > 0f && age > fadeStart) alpha *= Mathf.Clamp01(1f - (age - fadeStart) / style.FadeOut);
            label.style.opacity = alpha;
            return true;
        }

        private void Release(Label label)
        {
            label.RemoveFromHierarchy();
            _pool.Push(label);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
