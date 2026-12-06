using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Editor-only material snapshots; shared textures are referenced, never copied.</summary>
public sealed class RenderStyleLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public Material target;
        public Material print;
        public Material soft;
    }
    public List<Entry> entries = new List<Entry>();
}
