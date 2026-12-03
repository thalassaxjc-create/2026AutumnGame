using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;

/// <summary>Top view of the lacquer pots and brush used in the control legend.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerToolsGraphic : MaskableGraphic
{
    Color red;
    Color green;

    internal void SetPaintColors(Color vermilion, Color greenLacquer)
    {
        red = vermilion;
        green = greenLacquer;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Vector2 center = GetPixelAdjustedRect().center;
        DrawWell(mesh, center + new Vector2(-83f, 1f), red);
        DrawWell(mesh, center + new Vector2(83f, 1f), green);

        Vector2 handle = center + new Vector2(-24f, -26f);
        Vector2 hairs = center + new Vector2(23f, 26f);
        Vector2 direction = (hairs - handle).normalized;
        Line(mesh, handle + new Vector2(3f, -6f), hairs + new Vector2(3f, -6f), 13f, new Color32(64, 42, 30, 44));
        Line(mesh, handle, hairs - direction * 10f, 10f, new Color32(90, 55, 36, 255));
        Line(mesh, handle + new Vector2(-2f, 2f), hairs - direction * 12f, 2.5f, new Color32(186, 125, 67, 255));
        Line(mesh, hairs - direction * 18f, hairs - direction * 9f, 14f, new Color32(179, 141, 87, 255));
        Line(mesh, hairs - direction * 10f, hairs, 15f, new Color32(61, 42, 34, 255));
    }

    static void DrawWell(VertexHelper mesh, Vector2 center, Color pigment)
    {
        Color ink = new Color32(48, 32, 25, 255);
        Disc(mesh, center + new Vector2(3f, -6f), new Vector2(43f, 39f),
            new Color32(70, 43, 26, 32), new Color32(70, 43, 26, 66));
        Disc(mesh, center, new Vector2(41f, 38f), ink, new Color32(93, 70, 48, 255));
        Disc(mesh, center + new Vector2(0f, 2f), new Vector2(35f, 32f),
            new Color32(105, 80, 58, 255), new Color32(203, 179, 140, 255));
        Disc(mesh, center + new Vector2(0f, 3f), new Vector2(31f, 28f), Color.Lerp(pigment, ink, .62f), pigment);
        Halo(mesh, center + new Vector2(-12f, 13f), new Vector2(23f, 10f), new Color(1f, .92f, .74f, .45f));
        Arc(mesh, center + Vector2.up * 3f, new Vector2(27f, 23f), 1.55f, 2.68f, 2.1f,
            new Color(1f, .89f, .71f, .58f));
    }
}
