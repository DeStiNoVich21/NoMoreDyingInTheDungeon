using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class ManaCellElement : VisualElement
    {
        private bool _full;
        private float _charge;

        public HudFx Fx { get; }

        public ManaCellElement()
        {
            AddToClassList("mana-cell");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this, true);
            generateVisualContent += Draw;
        }

        public void SetState(bool full, float charge)
        {
            charge = full ? 0f : Mathf.Clamp01(charge);
            if (full == _full && Mathf.Approximately(charge, _charge)) return;
            _full = full;
            _charge = charge;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 0f || h <= 0f) return;

            float skew = h * 0.4f;
            Painter2D painter = context.painter2D;
            float flash = Fx.FlashAmount;

            Color body = HudPalette.Get(_full ? HudColor.ManaFull : HudColor.ManaEmpty);
            painter.fillColor = Color.Lerp(body, Color.white, flash);
            Quad(painter, new Vector2(skew, 0f), new Vector2(w, 0f), new Vector2(w - skew, h), new Vector2(0f, h));
            painter.Fill();

            if (_charge > 0f)
            {
                float y = h * (1f - _charge);
                float t = y / h;
                painter.fillColor = HudPalette.Get(HudColor.ManaCharge);
                Quad(painter, new Vector2(skew * (1f - t), y), new Vector2(w - skew * t, y),
                    new Vector2(w - skew, h), new Vector2(0f, h));
                painter.Fill();
            }

            if (_full)
            {
                float edge = h * 0.28f;
                float t = edge / h;
                painter.fillColor = Color.Lerp(HudPalette.Get(HudColor.ManaEdge), Color.white, flash);
                Quad(painter, new Vector2(skew, 0f), new Vector2(w, 0f),
                    new Vector2(w - skew * t, edge), new Vector2(skew * (1f - t), edge));
                painter.Fill();
            }

            painter.strokeColor = HudPalette.Get(HudColor.Outline);
            painter.lineWidth = 2.5f;
            painter.lineJoin = LineJoin.Round;
            Quad(painter, new Vector2(skew, 0f), new Vector2(w, 0f), new Vector2(w - skew, h), new Vector2(0f, h));
            painter.Stroke();
        }

        private static void Quad(Painter2D painter, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            painter.BeginPath();
            painter.MoveTo(a);
            painter.LineTo(b);
            painter.LineTo(c);
            painter.LineTo(d);
            painter.ClosePath();
        }
    }

    [UxmlElement]
    public partial class ManaBarElement : VisualElement
    {
        private readonly List<ManaCellElement> _cells = new();
        private int _slots = -1;

        [UxmlAttribute] public float Step { get; set; } = 10f;

        public HudFx Fx { get; }

        public ManaBarElement()
        {
            AddToClassList("mana");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this);
        }

        public void SetMana(int slots, int max, float regen, bool animate)
        {
            if (_cells.Count != max) Rebuild(max);

            if (animate && _slots >= 0 && slots != _slots)
            {
                if (slots < _slots)
                {
                    for (int i = slots; i < _slots && i < _cells.Count; i++)
                    {
                        _cells[i].Fx.Flash(0.25f);
                        _cells[i].Fx.Punch(1.35f, 0.25f);
                        _cells[i].Fx.Shake(5f, 0.25f);
                    }
                    Fx.Shake(4f, 0.2f);
                }
                else
                {
                    for (int i = _slots; i < slots && i < _cells.Count; i++)
                    {
                        _cells[i].Fx.Flash(0.35f);
                        _cells[i].Fx.Punch(1.45f, 0.35f);
                    }
                }
            }

            _slots = slots;
            for (int i = 0; i < _cells.Count; i++)
                _cells[i].SetState(i < slots, i == slots ? regen : 0f);
        }

        private void Rebuild(int max)
        {
            Clear();
            _cells.Clear();
            for (int i = 0; i < max; i++)
            {
                var cell = new ManaCellElement();
                cell.style.marginLeft = i * Step;
                _cells.Add(cell);
                Add(cell);
            }
        }
    }
}
