using UnityEngine;
using UnityEngine.UI;

// The final note can grow by several lines depending on the jobs taken.
// Standard BestFit shrinks whole Chinese paragraphs to a single unbroken line.
[RequireComponent(typeof(Text))]
internal sealed class LastLetterTypeset : MonoBehaviour
{
    Text paragraph;
    bool fitting;

    void OnRectTransformDimensionsChange() => Fit();

    internal void Fit()
    {
        if (fitting) return;
        if (!paragraph) paragraph = GetComponent<Text>();
        if (!paragraph) return;
        var area = paragraph.rectTransform.rect;
        if (area.width < 1 || area.height < 1) return;
        fitting = true;
        try
        {
            paragraph.resizeTextForBestFit = false;
            paragraph.horizontalOverflow = HorizontalWrapMode.Wrap;
            paragraph.lineSpacing = 1.35f;
            paragraph.fontSize = 32;
            while (paragraph.fontSize > 16 && paragraph.preferredHeight > area.height - 8)
            {
                paragraph.fontSize--;
                if (paragraph.fontSize == 24) paragraph.lineSpacing = 1.18f;
            }
        }
        finally { fitting = false; }
    }
}
