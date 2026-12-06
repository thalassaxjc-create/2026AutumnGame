using System;
using UnityEngine;

/// <summary>
/// Serialized signpost content presented through the existing NPC interaction and dialogue pipeline.
/// It owns no input handling and never changes quest progression.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NpcCharacter))]
public sealed class VillageSignpostDialogue : MonoBehaviour, IDialogueEntryPoint
{
    [SerializeField] string signTitle = "村路牌";
    [SerializeField, TextArea(2, 6)] string directionInformation;

    TemporaryDialogueEntryPoint presentation;

    public string SignTitle => signTitle;
    public string DirectionInformation => directionInformation;

    public void Configure(string title, string information)
    {
        signTitle = string.IsNullOrWhiteSpace(title) ? "村路牌" : title;
        directionInformation = information ?? string.Empty;
        GetComponent<NpcCharacter>().Configure(signTitle);
        if (Application.isPlaying)
            EnsurePresentation();
    }

    void Awake() => EnsurePresentation();

    public bool TryBeginDialogue(NpcDialogueInteraction source, Action onDialogueClosed)
    {
        EnsurePresentation();
        return presentation.TryBeginDialogue(source, onDialogueClosed);
    }

    void EnsurePresentation()
    {
        if (presentation == null)
            presentation = GetComponent<TemporaryDialogueEntryPoint>() ??
                gameObject.AddComponent<TemporaryDialogueEntryPoint>();
        presentation.ConfigureInformation(directionInformation);
    }
}
