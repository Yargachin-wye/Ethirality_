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
        private float _pixelSize;

        public void Setup(RectTransform from, float radiusFrom, Color colorFrom, RectTransform to, float radiusTo, Color colorTo,
            float waist, float flare, float wobble, float pixelSize = 0f)
        {
            _pixelSize = pixelSize;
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

            float HalfWidth(float s)
            {
                float half = Mathf.Lerp(hA, hB, s);
                float bulge = 1f - (1f - pinch) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s * Mathf.PI)), 0.7f);
                half *= bulge * Mathf.Pow(s, 0.6f);
                return half * (1f + _wobble * Mathf.Sin(Time.unscaledTime * 9f + s * 6f) * Mathf.Sin(s * Mathf.PI));
            }

            if (_pixelSize >= 0.5f)
            {
                PopulatePixels(vh, dir, normal, dist, hB, fade, HalfWidth);
                return;
            }

            for (int i = 0; i <= Segments; i++)
            {
                float s = i / (float)Segments;
                float half = HalfWidth(s);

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

            Vector2 tip = _a + dir * dist;
            Color capColor = Color.Lerp(_colorA, _colorB, 1f);
            capColor.a *= fade;
            int centerIndex = vh.currentVertCount;
            vh.AddVert(tip, capColor, Vector2.zero);
            const int capSegments = 10;
            for (int i = 0; i <= capSegments; i++)
            {
                float angle = i / (float)capSegments * Mathf.PI;
                Vector2 p = tip + (normal * Mathf.Cos(angle) + dir * Mathf.Sin(angle)) * hB;
                vh.AddVert(p, capColor, Vector2.zero);
            }

            for (int i = 0; i < capSegments; i++) vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 2 + i);
        }

        private void PopulatePixels(VertexHelper vh, Vector2 dir, Vector2 normal, float dist, float capRadius, float fade,
            System.Func<float, float> halfWidth)
        {
            float p = _pixelSize;
            Vector2 tip = _a + dir * dist;
            float reach = capRadius + p;
            float minX = Mathf.Min(_a.x, tip.x) - reach;
            float maxX = Mathf.Max(_a.x, tip.x) + reach;
            float minY = Mathf.Min(_a.y, tip.y) - reach;
            float maxY = Mathf.Max(_a.y, tip.y) + reach;
            int x0 = Mathf.FloorToInt(minX / p);
            int x1 = Mathf.CeilToInt(maxX / p);
            int y0 = Mathf.FloorToInt(minY / p);
            int y1 = Mathf.CeilToInt(maxY / p);

            Color32 color = _colorB;
            color.a = (byte)(color.a * fade);

            for (int y = y0; y < y1; y++)
            {
                int runStart = int.MinValue;
                for (int x = x0; x <= x1; x++)
                {
                    bool inside = x < x1 && Inside(new Vector2((x + 0.5f) * p, (y + 0.5f) * p), dir, normal, dist, tip, capRadius, halfWidth);
                    if (inside)
                    {
                        if (runStart == int.MinValue) runStart = x;
                        continue;
                    }

                    if (runStart == int.MinValue) continue;
                    AddQuad(vh, runStart * p, y * p, x * p, (y + 1) * p, color);
                    runStart = int.MinValue;
                }
            }
        }

        private bool Inside(Vector2 c, Vector2 dir, Vector2 normal, float dist, Vector2 tip, float capRadius, System.Func<float, float> halfWidth)
        {
            Vector2 rel = c - _a;
            float along = Vector2.Dot(rel, dir);
            if (along < 0f) return false;
            if (along > dist) return (c - tip).sqrMagnitude <= capRadius * capRadius;
            return Mathf.Abs(Vector2.Dot(rel, normal)) <= halfWidth(along / dist);
        }

        private static void AddQuad(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 color)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), color, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), color, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), color, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
