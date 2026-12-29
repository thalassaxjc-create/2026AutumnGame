using System;
using UnityEngine;

namespace NprBakeKit
{
    // Sweep a disc along each mouse segment. Opacity is the maximum for this stroke,
    // independent of event frequency, overlap and the speed of the mouse.
    internal sealed class ArtMaskStroke
    {
        readonly int width, height;
        readonly Rect area;
        readonly byte[] original, coverage;
        readonly int channel;
        readonly byte target;
        readonly float radius, intensity, feather;

        internal ArtMaskStroke(int width, int height, Rect area, int channel, byte target,
            float radius, float intensity, float feather, byte[] original, byte[] coverage)
        {
            this.width = width;
            this.height = height;
            this.area = area;
            this.channel = channel;
            this.target = target;
            this.radius = Mathf.Max(.001f, radius);
            this.intensity = Mathf.Clamp01(intensity);
            this.feather = Mathf.Clamp(feather, .001f, 1f);
            this.original = original;
            this.coverage = coverage;
            Array.Clear(coverage, 0, coverage.Length);
        }

        internal bool Sweep(Texture2D texture, Vector2 start, Vector2 end)
        {
            Vector2 step = new Vector2(area.width / width, area.height / height);
            Vector2 min = Vector2.Min(start, end) - Vector2.one * radius - area.min;
            Vector2 max = Vector2.Max(start, end) + Vector2.one * radius - area.min;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(min.x / step.x));
            int x1 = Mathf.Min(width, Mathf.CeilToInt(max.x / step.x));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(min.y / step.y));
            int y1 = Mathf.Min(height, Mathf.CeilToInt(max.y / step.y));
            Vector2 delta = end - start;
            float invLengthSq = 1f / Mathf.Max(.000001f, delta.sqrMagnitude);
            var pixels = texture.GetPixelData<Color32>(0);
            bool changed = false;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                Vector2 p = area.min + new Vector2((x + .5f) * step.x, (y + .5f) * step.y);
                float t = Mathf.Clamp01(Vector2.Dot(p - start, delta) * invLengthSq);
                float distance = (p - start - t * delta).magnitude;
                if (distance >= radius) continue;
                float f = Mathf.Clamp01((1 - distance / radius) / feather);
                int index = y * width + x;
                byte alpha = (byte)Mathf.RoundToInt(255 * intensity * f * f * (3 - 2 * f));
                if (alpha <= coverage[index]) continue;
                Color32 color = pixels[index];
                if (coverage[index] == 0) original[index] = color[channel];
                coverage[index] = alpha;
                byte value = (byte)Mathf.RoundToInt(Mathf.Lerp(original[index], target, alpha / 255f));
                if (value == color[channel]) continue;
                color[channel] = value;
                pixels[index] = color;
                changed = true;
            }
            if (changed) texture.Apply(false);
            return changed;
        }
    }
}
