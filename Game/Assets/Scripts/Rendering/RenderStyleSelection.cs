using UnityEngine;

/// <summary>Serialized choice used in the Editor and in builds. No scene objects required.</summary>
public sealed class RenderStyleSelection : ScriptableObject
{
    public enum Look { Print, SoftIllustration }
    public const string ResourceName = "Rendering/RenderStyleSelection";
    public Look active;
}
