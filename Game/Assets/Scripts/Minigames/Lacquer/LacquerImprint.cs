using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>The same deposited pigment is drawn wet under the brush, then dry in the bamboo.</summary>
internal readonly struct LacquerImprint
{
    internal readonly Vector2 Start;
    internal readonly Vector2[] Path;
    internal readonly Color Ink;
    internal readonly int Points;
    internal readonly float Amount;
    internal Vector2 Tip => Path == null ? Start : At(Path, Amount);

    internal LacquerImprint(Vector2 start, Vector2[] path, Color ink, int points, float amount)
    {
        Start = start;
        Path = path;
        Ink = ink;
        Points = points;
        Amount = Mathf.Clamp01(amount);
    }

    internal static Vector2 At(Vector2[] path, float t)
    {
        float sample = t * (path.Length - 1);
        int i = Mathf.Min((int)sample, path.Length - 2);
        return Vector2.Lerp(path[i], path[i + 1], sample - i);
    }

    // Saturated fresh marks recede to a translucent stain. Missed areas expose pale, dry fibers.
    internal void Paint(VertexHelper mesh, float wet = 0f, bool gilded = false)
    {
        if (Path == null)
            Dab(mesh, wet, gilded);
        else
        {
            if (Amount > 0f) Trail(mesh, wet, gilded);
            if (Points == 0) DryFibers(mesh, Tip, wet);
        }
    }

    void Dab(VertexHelper mesh, float wet, bool gilded)
    {
        if (Points == 0)
        {
            DryFibers(mesh, Start, wet);
            return;
        }
        Color paint = Pigment(wet);
        Color reflection = Shine(wet, gilded);
        float spread = Points >= 85 ? 1f : .77f;
        // Lightly feather the ends across separate bamboo strips.
        for (int i = -5; i <= 5; i++)
        {
            if (Points < 85 && (i == -2 || i == 3)) continue;
            float y = i * 2.9f;
            float length = 31f - .56f * i * i;
            float split = Mathf.Sin(i * 4.81f + Start.x) * (Points == 100 ? 2f : 6f);
            var a = Start + new Vector2((-length + split) * spread, y);
            var b = Start + new Vector2((length + .65f * split) * spread, y + .8f);
            Line(mesh, a, b, Points == 100 ? 2.97f : 2.6f, paint);
            if (i == 3 || (i == -3 && Points >= 85))
                Line(mesh, a + Vector2.right * 4f, Vector2.Lerp(a, b, .73f), 1.35f, reflection);
        }
    }

    void Trail(VertexHelper mesh, float wet, bool gilded)
    {
        Color paint = Pigment(wet);
        Color shine = Shine(wet, gilded);
        float end = (Path.Length - 1) * Amount;
        int last = Mathf.CeilToInt(end);
        int stride = wet > 0 ? 1 : Mathf.Max(1, Mathf.CeilToInt(last / 24f));
        var a = Start;
        Vector2 edge = default;
        for (int i = 0; i < last; i += stride)
        {
            Vector2 b = i + stride >= last ? Tip : Path[i + stride];
            Vector2 delta = b - a;
            Vector2 side = new Vector2(-delta.y, delta.x).normalized;
            if (Vector2.Dot(edge, side) < 0) side = -side;
            float distance = Mathf.Min(end, i + stride);
            // A lifted brush narrows to a tip. An interrupted stroke keeps its broken ends.
            float taper = Amount == 1f && Points > 0 ? Mathf.Clamp01((end - distance) * .36f) : 1f;
            float width = (Points >= 85 ? 15f : 11f) * (.22f + .78f * taper);
            Vector2 next = side * (width + Mathf.Sin(distance * .47f) * .78f);
            if (i == 0) edge = side * width;
            Band(mesh, a, b, edge, next, -1f, 1f, paint);
            Band(mesh, a, b, edge, next, .49f, .6f, shine);
            if (Points != 100 && i % 5 != 2)
                Band(mesh, a, b, edge, next, -.46f, -.32f, new Color(1f,.91f,.71f, (Points >= 85 ? .075f : .27f) * (wet > 0 ? wet : 1f)));
            if (wet > 0f)
            {
                Band(mesh, a, b, edge, next, -.95f, -.84f, new Color(.19f,.11f,.07f,.2f * wet));
                Band(mesh, a, b, edge, next, .08f, .125f, new Color(1f,.90f,.65f,.38f * wet));
            }
            edge = next;
            a = b;
        }
    }

    static void Band(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 left, Vector2 right,
        float low, float high, Color color)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a + left * low, color, Vector2.zero);
        mesh.AddVert(a + left * high, color, Vector2.zero);
        mesh.AddVert(b + right * high, color, Vector2.zero);
        mesh.AddVert(b + right * low, color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }

    static void DryFibers(VertexHelper mesh, Vector2 at, float wet)
    {
        for (int i = -4; i <= 4; i++)
        {
            var start = at + new Vector2(i * 4.1f, -15f + i % 3 * 2f);
            float height = 27f - .82f * i * i;
            Line(mesh, start, start + Vector2.up * height, 3.3f,
                new Color(.99f, .86f, .64f, wet > 0f ? .46f * wet : .43f));
        }
    }

    Color Pigment(float wet)
    {
        var color = Ink;
        color.a = (wet > 0f ? .55f * wet : .095f) * (Points >= 85 ? 1f : .74f);
        return color;
    }

    Color Shine(float wet, bool gilded) => new Color(1f, gilded ? .81f : .93f, gilded ? .35f : .75f,
        wet > 0f ? wet * (Points == 100 ? (gilded ? .84f : .57f) : .24f) : (Points == 100 ? .08f : .04f));
}
