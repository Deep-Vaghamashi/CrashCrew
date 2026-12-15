using UnityEngine;
using TMPro;
using Unity.Netcode;

public class ScoreUI : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreText;
    private MatchScoreManager scoreManager;

    private void Update()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (scoreText == null || manager == null || !manager.IsClient) return;

        if (scoreManager == null)
            scoreManager = FindFirstObjectByType<MatchScoreManager>();
        if (scoreManager == null || !scoreManager.IsSpawned) return;

        scoreText.text = "Score: " + scoreManager.GetScore(manager.LocalClientId);
    }
}
