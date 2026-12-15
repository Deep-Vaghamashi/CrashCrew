using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    private GameObject canvas, home, play, settings;
    private TMP_InputField nameInput, addressInput;
    private TMP_Text status, volumeLabel, displayLabel;
    private Button hostButton, joinButton, backButton, cancelButton;
    private float volume;
    private NetworkBootstrap Session => NetworkBootstrap.Instance;

    private void Start()
    {
        Day12UI.EnsureEventSystem();
        canvas = Day12UI.CanvasRoot("Day12MainMenuCanvas");
        RectTransform h = Day12UI.Panel(canvas.transform, 640, 540); home = h.gameObject;
        Day12UI.Label(h, "CRASHCREW", 66, 0, 180, 600, 86, Day12UI.Accent);
        Day12UI.Label(h, "DRIVE. CRASH. DOMINATE.", 20, 0, 120, 580, 40, Day12UI.Muted);
        Day12UI.Button(h, "PLAY", 0, 40, 340, 58, Day12UI.Accent, () => Show(play));
        Day12UI.Button(h, "SETTINGS", 0, -32, 340, 58, Day12UI.Secondary, () => Show(settings));
        Day12UI.Button(h, "QUIT", 0, -104, 340, 58, Day12UI.Secondary, Quit);
        Day12UI.Label(h, "LOCAL MULTIPLAYER  /  DEVELOPMENT BUILD", 15, 0, -198, 580, 35, Day12UI.Muted);

        RectTransform p = Day12UI.Panel(canvas.transform, 680, 590); play = p.gameObject;
        Day12UI.Label(p, "PLAY CRASHCREW", 36, 0, 245, 630, 56, Day12UI.Accent);
        Day12UI.Label(p, "PLAYER NAME", 18, 0, 185, 560, 28, Day12UI.Muted);
        nameInput = Day12UI.Input(p, Session != null ? Session.SavedName : "Player", "Enter name", 16, 0, 145, 500, 50);
        Day12UI.Label(p, "HOST IP ADDRESS  /  PORT 7777", 18, 0, 88, 560, 28, Day12UI.Muted);
        addressInput = Day12UI.Input(p, "127.0.0.1", "Host address", 15, 0, 49, 500, 50);
        hostButton = Day12UI.Button(p, "HOST GAME", -130, -22, 240, 52, Day12UI.Accent, () => Session?.Host(nameInput.text));
        joinButton = Day12UI.Button(p, "JOIN GAME", 130, -22, 240, 52, Day12UI.Blue, () => Session?.Join(nameInput.text, addressInput.text));
        status = Day12UI.Label(p, "", 19, 0, -101, 610, 75, Day12UI.Muted);
        backButton = Day12UI.Button(p, "BACK", 0, -180, 300, 48, Day12UI.Secondary, () => Show(home));
        cancelButton = Day12UI.Button(p, "CANCEL CONNECTION", 0, -180, 300, 48, Day12UI.Secondary, () => Session?.CancelConnection());
        Day12UI.Label(p, "Start the host first. Use 127.0.0.1 on the same PC.", 17, 0, -248, 610, 55, Day12UI.Muted);

        RectTransform s = Day12UI.Panel(canvas.transform, 640, 480); settings = s.gameObject;
        Day12UI.Label(s, "SETTINGS", 40, 0, 180, 580, 60, Day12UI.Accent);
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat("CrashCrew.Volume", 1));
        AudioListener.volume = volume;
        volumeLabel = Day12UI.Label(s, "", 25, 0, 78, 320, 48, Color.white);
        Day12UI.Button(s, "-", -190, 78, 70, 48, Day12UI.Secondary, () => ChangeVolume(-0.1f));
        Day12UI.Button(s, "+", 190, 78, 70, 48, Day12UI.Secondary, () => ChangeVolume(0.1f));
        var mode = Day12UI.Button(s, "", 0, -10, 420, 52, Day12UI.Secondary, ToggleFullscreen, out displayLabel);
#if UNITY_EDITOR
        mode.interactable = false;
#else
        Screen.fullScreen = PlayerPrefs.GetInt("CrashCrew.Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
#endif
        Day12UI.Button(s, "BACK", 0, -145, 320, 52, Day12UI.Accent, () => Show(home));
        RefreshSettings();
        Show(Session != null && Session.Status != "Ready to connect." ? play : home);
    }

    private void Update()
    {
        if (status == null) return;
        bool busy = Session != null && Session.Busy;
        status.text = Session != null ? Session.Status : "Start from the Bootstrap scene.";
        hostButton.interactable = joinButton.interactable = !busy && Session != null;
        nameInput.interactable = addressInput.interactable = !busy;
        backButton.gameObject.SetActive(!busy);
        cancelButton.gameObject.SetActive(busy);
    }
    private void Show(GameObject panel)
    {
        home.SetActive(panel == home); play.SetActive(panel == play); settings.SetActive(panel == settings);
    }
    private void ChangeVolume(float delta)
    {
        volume = Mathf.Clamp01(volume + delta); AudioListener.volume = volume;
        PlayerPrefs.SetFloat("CrashCrew.Volume", volume); PlayerPrefs.Save(); RefreshSettings();
    }
    private void ToggleFullscreen()
    {
#if !UNITY_EDITOR
        Screen.fullScreen = !Screen.fullScreen;
        PlayerPrefs.SetInt("CrashCrew.Fullscreen", Screen.fullScreen ? 1 : 0); PlayerPrefs.Save();
#endif
        RefreshSettings();
    }
    private void RefreshSettings()
    {
        volumeLabel.text = "Master volume: " + Mathf.RoundToInt(volume * 100) + "%";
#if UNITY_EDITOR
        displayLabel.text = "Fullscreen (available in build)";
#else
        displayLabel.text = Screen.fullScreen ? "Switch to windowed" : "Switch to fullscreen";
#endif
    }
    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    private void OnDestroy() { if (canvas != null) Destroy(canvas); }
}
