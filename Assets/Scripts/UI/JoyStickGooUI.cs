using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class JoyStickGooUI : MaskableGraphic
    {
        private const int Segments = 20;

        private Vector2 _a;
        private Vector2 _b;
        private float _radiusA;
        private float _radiusB;
        private Color _colorA;
        private Color _colorB;
        private float _waist = 0.35f;
        private float _flare = 0.6f;
        private float _wobble;

        public void Setup(RectTransform from, float radiusFrom, Color colorFrom, RectTransform to, float radiusTo, Color colorTo,
            float waist, float flare, float wobble)
        {
            _a = rectTransform.InverseTransformPoint(from.position);
            _b = rectTransform.InverseTransformPoint(to.position);
            float scale = Mathf.Max(0.0001f, rectTransform.lossyScale.x);
            _radiusA = radiusFrom / scale;
            _radiusB = radiusTo / scale;
            _colorA = colorFrom;
            _colorB = colorTo;
            _waist = waist;
            _flare = flare;
            _wobble = wobble;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Vector2 delta = _b - _a;
            float dist = delta.magnitude;
            float hA = _radiusB * _flare;
            float hB = _radiusB * _flare;
            if (dist < 1f) return;

            Vector2 dir = delta / dist;
            Vector2 normal = new(-dir.y, dir.x);
            float stretch = Mathf.Clamp01(dist / (_radiusB * 1.5f));
            float pinch = Mathf.Lerp(1f, _waist, stretch);
            float fade = Mathf.Clamp01(dist / (_radiusB * 0.5f));
            float startA = 0f;
            float length = dist;

            for (int i = 0; i <= Segments; i++)
            {
                float s = i / (float)Segments;
                float half = Mathf.Lerp(hA, hB, s);
                float bulge = 1f - (1f - pinch) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s * Mathf.PI)), 0.7f);
                half *= bulge;
                half *= 1f + _wobble * Mathf.Sin(Time.unscaledTime * 9f + s * 6f) * Mathf.Sin(s * Mathf.PI);

                Vector2 center = _a + dir * (startA + length * s);
                Color c = Color.Lerp(_colorA, _colorB, s);
                c.a *= fade;
                vh.AddVert(center + normal * half, c, Vector2.zero);
                vh.AddVert(center - normal * half, c, Vector2.zero);
            }

            for (int i = 0; i < Segments; i++)
            {
                int k = i * 2;
                vh.AddTriangle(k, k + 1, k + 2);
                vh.AddTriangle(k + 1, k + 3, k + 2);
            }
        }
    }
}
