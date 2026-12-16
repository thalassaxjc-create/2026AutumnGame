using UnityEngine;
using GamePersistence;
using UnityEngine.UI;

/// <summary>Owns menu input and hands a new game to the existing story entry point.</summary>
public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] Button startButton;
    [SerializeField] Button loadButton;
    [SerializeField] Button quitButton;
    [SerializeField] Button newGameButton;

    void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        loadButton.interactable = true;
        MenuButtonMotion.Attach(startButton);
        MenuButtonMotion.Attach(newGameButton);
        MenuButtonMotion.Attach(loadButton);
        MenuButtonMotion.Attach(quitButton);
        startButton.onClick.AddListener(StartGame);
        loadButton.onClick.AddListener(OpenSaves);
        newGameButton.onClick.AddListener(NewGame);
        quitButton.onClick.AddListener(QuitGame);
    }

    void OnDisable()
    {
        startButton.onClick.RemoveListener(StartGame);
        loadButton.onClick.RemoveListener(OpenSaves);
        newGameButton.onClick.RemoveListener(NewGame);
        quitButton.onClick.RemoveListener(QuitGame);
    }

    public void StartGame() => SaveMenuUI.Instance.ContinueLatest();
    public void OpenSaves() => SaveMenuUI.Instance.OpenList(false);
    public void NewGame() => SaveMenuUI.Instance.AskNewGame();

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
