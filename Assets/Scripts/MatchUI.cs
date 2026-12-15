using UnityEngine;
using TMPro;

public class MatchUI : MonoBehaviour
{
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private TMP_Text resultsText;
    [SerializeField] private TMP_Text winnerText;

    private GameManager gameManager;
    private MatchScoreManager scoreManager;

    private void Update()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null || !gameManager.IsSpawned) return;

        UpdateTimer();
        UpdateCountdown();
        UpdateResults();
        UpdateWinner();
    }

    private void UpdateTimer()
    {
        if (timerText == null) return;
        float remaining = gameManager.MatchTimeRemaining.Value;
        int minutes = Mathf.FloorToInt(remaining / 60f);
        int seconds = Mathf.FloorToInt(remaining % 60f);
        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }

    private void UpdateCountdown()
    {
        if (countdownText == null) return;
        bool counting = gameManager.CurrentState.Value == GameManager.MatchState.Countdown;
        countdownText.gameObject.SetActive(counting);
        if (counting) countdownText.text = "GET READY!";
    }

    private void UpdateResults()
    {
        if (resultsText != null)
            resultsText.gameObject.SetActive(gameManager.CurrentState.Value == GameManager.MatchState.Results);
    }

    private void UpdateWinner()
    {
        if (winnerText == null) return;
        if (gameManager.CurrentState.Value != GameManager.MatchState.Results)
        {
            winnerText.gameObject.SetActive(false);
            return;
        }

        if (scoreManager == null)
            scoreManager = gameManager.GetComponent<MatchScoreManager>();
        if (scoreManager == null || !scoreManager.IsSpawned) return;

        winnerText.gameObject.SetActive(true);
        if (!scoreManager.TryGetLeader(out ulong clientId, out int points, out bool draw))
            winnerText.text = "No winner";
        else if (draw)
            winnerText.text = "Draw: " + points + " points";
        else
            winnerText.text = "Winner: Player " + clientId + " (" + points + " points)";
    }
}
