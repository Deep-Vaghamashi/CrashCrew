using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class MatchUI : MonoBehaviour
{
    // Keep existing serialized references so no Arena rewiring is needed.
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private TMP_Text resultsText;
    [SerializeField] private TMP_Text winnerText;

    private GameManager gameManager;
    private GameObject resultsPanel;
    private TMP_Text resultTitle, resultWinner, resultNote;
    private Button rematchButton, lobbyButton, waitingLobbyButton;

    private void Awake()
    {
        if (countdownText != null)
        {
            // The Day 10 rect was 200 x 50, too small for a multiline countdown.
            countdownText.rectTransform.sizeDelta = new Vector2(560f, 170f);
            countdownText.alignment = TextAlignmentOptions.Center;
            countdownText.enableAutoSizing = true;
            countdownText.fontSizeMin = 18f;
            countdownText.fontSizeMax = 54f;
            countdownText.raycastTarget = false;
        }
        if (resultsText != null) resultsText.gameObject.SetActive(false);
        if (winnerText != null) winnerText.gameObject.SetActive(false);
        BuildResultsPanel();
    }

    private void Update()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null || !gameManager.IsSpawned)
        {
            if (resultsPanel != null) resultsPanel.SetActive(false);
            if (waitingLobbyButton != null) waitingLobbyButton.gameObject.SetActive(false);
            return;
        }

        var state = gameManager.CurrentState.Value;
        var net = NetworkManager.Singleton;
        double now = net != null ? net.ServerTime.Time : 0d;
        double phaseRemaining = Math.Max(0d, gameManager.PhaseEndsAt.Value - now);

        if (timerText != null)
        {
            int seconds = Mathf.CeilToInt(state == GameManager.MatchState.Playing
                ? (float)phaseRemaining : gameManager.MatchTimeRemaining.Value);
            timerText.text = string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
        }
        if (countdownText != null)
        {
            bool show = state == GameManager.MatchState.Lobby || state == GameManager.MatchState.Preparing ||
                        state == GameManager.MatchState.Countdown || state == GameManager.MatchState.Leaving;
            countdownText.gameObject.SetActive(show);
            if (state == GameManager.MatchState.Lobby)
            {
                int loaded = gameManager.LoadedPlayers.Value;
                int connected = gameManager.ConnectedPlayers.Value;
                int capacity = gameManager.AvailableSpawnPoints.Value;
                countdownText.text = connected > capacity && capacity > 0
                    ? $"NOT ENOUGH SPAWN POINTS\n{connected} players / {capacity} slots"
                    : $"WAITING FOR PLAYERS\n{loaded}/{connected} loaded\nMinimum: {gameManager.MinimumPlayers}";
            }
            else if (state == GameManager.MatchState.Preparing) countdownText.text = "PREPARING ROUND...";
            else if (state == GameManager.MatchState.Countdown)
                countdownText.text = "GET READY!\n" + Math.Max(1, (int)Math.Ceiling(phaseRemaining));
            else if (state == GameManager.MatchState.Leaving) countdownText.text = "RETURNING TO LOBBY...";
        }

        if (waitingLobbyButton != null)
        {
            bool waiting = state == GameManager.MatchState.Lobby && net != null && net.IsHost;
            waitingLobbyButton.gameObject.SetActive(waiting);
            waitingLobbyButton.interactable = gameManager.CanReturnToLobby;
        }
        bool showResults = state == GameManager.MatchState.Results;
        if (resultsPanel == null)
        {
            // Fallback if the original Canvas is missing.
            if (resultsText != null) resultsText.gameObject.SetActive(showResults);
            if (winnerText != null)
            {
                winnerText.gameObject.SetActive(showResults);
                if (showResults) winnerText.text = FormatResult(gameManager.FinalResult.Value);
            }
            return;
        }
        resultsPanel.SetActive(showResults);
        if (!showResults) return;

        resultTitle.text = "ROUND " + gameManager.RoundNumber.Value + " COMPLETE";
        resultWinner.text = FormatResult(gameManager.FinalResult.Value);
        bool host = net != null && net.IsHost;
        rematchButton.gameObject.SetActive(host);
        lobbyButton.gameObject.SetActive(host);
        rematchButton.interactable = gameManager.CanUseResultsControls;
        lobbyButton.interactable = gameManager.CanUseResultsControls;
        resultNote.text = host ? "Choose the next round or return everyone to the lobby."
                               : "Waiting for the host to choose what happens next.";
    }

    private static string FormatResult(GameManager.RoundResult result)
    {
        if (!result.HasWinner) return "No winner";
        if (result.IsDraw) return "DRAW\n" + result.Points + " points";
        return "Winner: Player " + result.WinnerClientId + "\n" + result.Points + " points";
    }

    private void BuildResultsPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("CrashCrew Day 11: MatchUI must be on the existing ScoreCanvas.", this);
            return;
        }
        TMP_FontAsset font = winnerText != null ? winnerText.font : TMP_Settings.defaultFontAsset;
        resultsPanel = new GameObject("Day11ResultsPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        resultsPanel.transform.SetParent(canvas.transform, false);
        resultsPanel.transform.SetAsLastSibling();
        RectTransform panelRect = resultsPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(460f, 260f);
        panelRect.anchoredPosition = Vector2.zero;
        resultsPanel.GetComponent<Image>().color = new Color(0.055f, 0.075f, 0.11f, 0.96f);
        resultTitle = CreateText(resultsPanel.transform, "Title", "MATCH OVER", font, 28f,
            new Vector2(16, -14), new Vector2(-16, -58), new Color(0.92f, 0.95f, 1f));
        resultWinner = CreateText(resultsPanel.transform, "Winner", "", font, 26f,
            new Vector2(16, -62), new Vector2(-16, -146), new Color(1f, 0.82f, 0.36f));
        rematchButton = CreateButton(resultsPanel.transform, "RematchButton", "REMATCH", font,
            new Vector2(18, -154), new Vector2(214, -202), new Color(0.13f, 0.39f, 0.60f),
            () => { if (gameManager != null) gameManager.Rematch(); });
        lobbyButton = CreateButton(resultsPanel.transform, "ReturnToLobbyButton", "RETURN TO LOBBY", font,
            new Vector2(246, -154), new Vector2(442, -202), new Color(0.21f, 0.26f, 0.34f),
            () => { if (gameManager != null) gameManager.ReturnToLobby(); });
        resultNote = CreateText(resultsPanel.transform, "Note", "", font, 16f,
            new Vector2(12, -208), new Vector2(-12, -252), new Color(0.8f, 0.85f, 0.91f));
        resultsPanel.SetActive(false);

        waitingLobbyButton = CreateButton(canvas.transform, "WaitingReturnToLobbyButton", "RETURN TO LOBBY", font,
            Vector2.zero, new Vector2(210, -48), new Color(0.21f, 0.26f, 0.34f),
            () => { if (gameManager != null) gameManager.ReturnToLobby(); });
        RectTransform waitingRect = waitingLobbyButton.GetComponent<RectTransform>();
        waitingRect.anchorMin = waitingRect.anchorMax = new Vector2(0.5f, 0f);
        waitingRect.pivot = new Vector2(0.5f, 0.5f);
        waitingRect.sizeDelta = new Vector2(210f, 48f);
        waitingRect.anchoredPosition = new Vector2(0f, 60f);
        waitingLobbyButton.gameObject.SetActive(false);
    }

    // Stretch horizontally inside panel, with top-relative vertical coordinates.
    private static TMP_Text CreateText(Transform parent, string name, string text, TMP_FontAsset font,
        float size, Vector2 topLeft, Vector2 bottomRight, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.offsetMin = new Vector2(topLeft.x, bottomRight.y);
        rect.offsetMax = new Vector2(bottomRight.x, topLeft.y);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(Transform parent, string name, string text, TMP_FontAsset font,
        Vector2 topLeft, Vector2 bottomRight, Color color, UnityEngine.Events.UnityAction action)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.offsetMin = new Vector2(topLeft.x, bottomRight.y);
        rect.offsetMax = new Vector2(bottomRight.x, topLeft.y);
        Image image = go.GetComponent<Image>();
        image.color = color;
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        CreateText(go.transform, "Label", text, font, 18f,
            new Vector2(4, 0), new Vector2(-4, -48), Color.white);
        return button;
    }
}
