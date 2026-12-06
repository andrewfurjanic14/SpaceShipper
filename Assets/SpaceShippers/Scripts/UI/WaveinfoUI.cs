using SpaceShippers.Scripts;
using TMPro;
using UnityEngine;
[RequireComponent(typeof(TMP_Text))]
public class WaveHUD : MonoBehaviour
{
    private TMP_Text _text;
    private GameManager _gameManager;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _gameManager = FindAnyObjectByType<GameManager>();
    }

    private void OnEnable()
    {
        if (_gameManager == null) return;

        _gameManager.WaveStatusChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (_gameManager != null)
            _gameManager.WaveStatusChanged -= Refresh;
    }

    private void Refresh()
    {
        int total = _gameManager.TotalEnemiesSpawned;
        int left = _gameManager.EnemiesAlive;

        float percent = total > 0 ? (float)left / total : 0f;
        _text.text = $"Enemies: {left}/{total} ({percent:P})";
    }
}