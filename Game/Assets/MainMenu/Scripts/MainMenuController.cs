using UnityEngine;
using GamePersistence;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>Owns menu input and hands a new game to the existing story entry point.</summary>
public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] Button startButton;
    [SerializeField] Button loadButton;
    [SerializeField] Button quitButton;
    [SerializeField] Button newGameButton;
    TMPro.TMP_Text resume;
    Button[] options;
    int selected = -1;
    int entered;
    RectTransform bead;

    System.Collections.IEnumerator Start()
    {
        yield return null;
        if (isActiveAndEnabled && !SaveMenuUI.Instance.IsBusy) RefreshResume();
    }

    void RefreshResume()
    {
        if (this == null || startButton == null) return;
        if (resume == null)
        {
            resume = PaperUI.Text(startButton.transform, "继续目标", "", new Rect(-.075f, 1.025f, 1.15f, .425f), 189);
            resume.enableAutoSizing = true; resume.fontSizeMin = 135; resume.fontSizeMax = 189;
            resume.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            resume.color = SharedGameUI.Green;
        }
        resume.text = SaveMenuUI.Instance.ResumeLabel();
    }

    void OnEnable()
    {
        // The menu is an overlay-only scene. Give UI sounds a listener that goes
        // away with this scene, before the village camera takes over.
        if (Application.isPlaying && !FindFirstObjectByType<AudioListener>())
            gameObject.AddComponent<AudioListener>();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        loadButton.interactable = true;
        options = new[] { startButton, newGameButton, loadButton, quitButton };
        entered = Time.frameCount;
        MenuButtonMotion.Attach(startButton);
        MenuButtonMotion.Attach(newGameButton);
        MenuButtonMotion.Attach(loadButton);
        MenuButtonMotion.Attach(quitButton);
        startButton.onClick.AddListener(StartGame);
        loadButton.onClick.AddListener(OpenSaves);
        newGameButton.onClick.AddListener(NewGame);
        quitButton.onClick.AddListener(AskToQuit);
    }

    void Point(int index)
    {
        if (selected == index) return;
        if (selected >= 0 && options[selected])
            options[selected].GetComponent<MenuButtonMotion>().OnDeselect(null);
        selected = index;
        if (index < 0) { if (bead) bead.gameObject.SetActive(false); return; }
        var item = options[index];
        item.GetComponent<MenuButtonMotion>().OnSelect(null);
        if (!bead)
        {
            bead = SharedGameUI.Panel(item.transform,"菜单选中印", new Rect(-.075f,.5f,0,0),
                new Color32(159,53,33,255),false).rectTransform;
            bead.sizeDelta = Vector2.one * 158;
            bead.localRotation = Quaternion.Euler(0,0,45);
            SharedGameUI.Panel(bead,"留金",new Rect(.27f,.27f,.46f,.46f),DialogueInk.Gold,false);
        }
        bead.SetParent(item.transform,false);
        bead.anchoredPosition=Vector2.zero;
        bead.gameObject.SetActive(true);
    }

    void Update()
    {
        var key = Keyboard.current;
        var mouse = Mouse.current;
        if (key == null || Time.frameCount == entered || SaveMenuUI.ConsumesInput || GameSessionBootstrap.IsSwitching ||
            mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude>9))
        {
            Point(-1);
            return;
        }
        bool left = key.leftArrowKey.wasPressedThisFrame;
        bool right = key.rightArrowKey.wasPressedThisFrame;
        bool up = key.upArrowKey.wasPressedThisFrame;
        bool down = key.downArrowKey.wasPressedThisFrame;
        if (left || right || up || down || key.tabKey.wasPressedThisFrame)
        {
            int i = Mathf.Max(0, selected);
            if (left || right) Point(left ? i & 2 : i | 1);
            else if (up || down) Point(up ? i & 1 : i | 2);
            else Point(selected < 0 ? 0 : (i+(key.shiftKey.isPressed ? 3 : 1))%4);
        }
        else if ((key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame) && selected >= 0)
        {
            var item=options[selected];
            Point(-1);
            if (item.IsInteractable()) item.onClick.Invoke();
        }
    }

    void OnDisable()
    {
        Point(-1);
        startButton.onClick.RemoveListener(StartGame);
        loadButton.onClick.RemoveListener(OpenSaves);
        newGameButton.onClick.RemoveListener(NewGame);
        quitButton.onClick.RemoveListener(AskToQuit);
    }

    public void StartGame() => SaveMenuUI.Instance.ContinueLatest();
    public void OpenSaves() => SaveMenuUI.Instance.OpenList(false, RefreshResume);
    public void NewGame() => SaveMenuUI.Instance.AskNewGame();

    // The title and the village illustration stay in place while the four slips give way to the question.
    internal RawImage StartSlip => startButton.targetGraphic as RawImage;
    internal RawImage ExitSlip => quitButton.targetGraphic as RawImage;

    internal void ShowTitleChoices(bool visible)
    {
        Point(-1);
        foreach (var item in options)
            if (item) item.gameObject.SetActive(visible);
    }

    void AskToQuit() => SaveMenuUI.Instance.AskTitleExit(QuitGame);

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
