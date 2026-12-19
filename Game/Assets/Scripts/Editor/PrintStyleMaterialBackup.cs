using System;
using System.Collections.Generic;
using UnityEngine;

// Editor-only backups never enter a player build. Original material GUIDs remain unchanged.
public sealed class PrintStyleMaterialBackup : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public Material target;
        public Material original;
    }
    public List<Entry> entries = new List<Entry>();
}
