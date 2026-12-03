using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    public sealed class HudFx
    {
        private readonly VisualElement _target;
        private readonly bool _repaint;
        private IVisualElementScheduledItem _tick;

        private float _shakeStart, _shakeDuration, _shakeStrength;
        private float _punchStart, _punchDuration, _punchScale = 1f;
        private float _wobbleStart, _wobbleDuration, _wobbleAngle;
        private float _flashStart, _flashDuration;
        private float _jitter;
        private float _pulse;

        public HudFx(VisualElement target, bool repaint = false)
        {
            _target = target;
            _repaint = repaint;
        }

        public float FlashAmount => Fade(Time.unscaledTime, _flashStart, _flashDuration);

        public float Jitter
        {
            get => _jitter;
            set
            {
                _jitter = Mathf.Max(0f, value);
                Wake();
            }
        }

        public float Pulse
        {
            get => _pulse;
            set
            {
                _pulse = Mathf.Max(0f, value);
                Wake();
            }
        }

        public void Shake(float strength, float duration)
        {
            float now = Time.unscaledTime;
            float left = Fade(now, _shakeStart, _shakeDuration) * _shakeStrength;
            _shakeStrength = Mathf.Max(strength, left);
            _shakeStart = now;
            _shakeDuration = duration;
            Wake();
        }

        public void Punch(float scale, float duration)
        {
            _punchScale = scale;
            _punchStart = Time.unscaledTime;
            _punchDuration = duration;
            Wake();
        }

        public void Wobble(float angle, float duration)
        {
            _wobbleAngle = angle;
            _wobbleStart = Time.unscaledTime;
            _wobbleDuration = duration;
            Wake();
        }

        public void Flash(float duration)
        {
            _flashStart = Time.unscaledTime;
            _flashDuration = duration;
            Wake();
        }

        private void Wake()
        {
            if (_tick == null) _tick = _target.schedule.Execute(Tick).Every(0);
            else _tick.Resume();
        }

        private void Tick()
        {
            float now = Time.unscaledTime;
            float shakeLeft = Fade(now, _shakeStart, _shakeDuration);
            float punchLeft = Fade(now, _punchStart, _punchDuration);
            float wobbleLeft = Fade(now, _wobbleStart, _wobbleDuration);
            float flashLeft = Fade(now, _flashStart, _flashDuration);

            float shake = shakeLeft * shakeLeft * _shakeStrength + _jitter;
            Vector2 offset = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
            _target.style.translate = new Translate(offset.x, offset.y);

            float punch = 1f + (_punchScale - 1f) * punchLeft * punchLeft;
            float pulse = _pulse > 0f ? 1f + Mathf.Abs(Mathf.Sin(now * 6f)) * _pulse : 1f;
            float scale = punch * pulse;
            _target.style.scale = new Scale(new Vector3(scale, scale, 1f));

            float angle = wobbleLeft > 0f ? Mathf.Sin((now - _wobbleStart) * 38f) * _wobbleAngle * wobbleLeft : 0f;
            _target.style.rotate = new Rotate(angle);

            if (_repaint) _target.MarkDirtyRepaint();

            bool idle = shakeLeft <= 0f && punchLeft <= 0f && wobbleLeft <= 0f && flashLeft <= 0f &&
                        _jitter <= 0f && _pulse <= 0f;
            if (idle) _tick.Pause();
        }

        private static float Fade(float now, float start, float duration) =>
            duration <= 0f ? 0f : Mathf.Clamp01(1f - (now - start) / duration);
    }
}
