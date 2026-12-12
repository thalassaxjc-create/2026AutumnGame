using System;
using UnityEngine;

[CreateAssetMenu(menuName = "归篾/开头 CG 序列")]
public sealed class IntroCGSettings : ScriptableObject
{
    [Serializable]
    public sealed class Line
    {
        public Texture2D picture;
        [TextArea(2, 5)] public string caption;
        [Min(.01f)] public float holdSeconds = 3.5f;
        public Rect captionArea = new Rect(.68f, .26f, .28f, .4f);
    }
    public Line[] lines;
    [Min(.01f)] public float pictureFadeSeconds = .55f;
    [Min(.01f)] public float captionFadeSeconds = .25f;
    [Min(1)] public int captionFontSize = 32;
    public Texture2D title;
    public Rect titleArea = new Rect(.08f, .06f, .84f, .88f);
    [Min(.01f)] public float titleFadeInSeconds = .8f;
    [Min(.01f)] public float titleHoldSeconds = 2;
    [Min(.01f)] public float titleFadeOutSeconds = .8f;
    [Min(.01f)] public float skipHoldSeconds = 1.5f;
    public bool IsValid
    {
        get
        {
            if (title == null || lines == null || lines.Length == 0) return false;
            foreach (var line in lines)
                if (line == null || line.picture == null || string.IsNullOrEmpty(line.caption)) return false;
            return true;
        }
    }
}
