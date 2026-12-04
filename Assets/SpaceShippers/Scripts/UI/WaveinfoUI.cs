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
        int wave = _gameManager.CurrentWave;
        int left = _gameManager.EnemiesAlive;

        if (wave == 0)
            _text.text = "No wave yet";
        else if (left == 0)
            _text.text = $"Wave {wave} cleared";
        else
            _text.text = $"Wave {wave}\nEnemies left: {left}";
    }
}