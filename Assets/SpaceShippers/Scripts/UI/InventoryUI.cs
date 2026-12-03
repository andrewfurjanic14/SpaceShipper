using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class LogEntry : IEquatable<LogEntry>
{
    public LogEntry(string text, float timeAlive)
    {
        _text = text;
        _timeLeft = timeAlive;
        _time = DateTime.Now;
        _id = (uint)_time.Ticks;
    }
    
    public string _text { get; private set; }
    public float _timeLeft { get; set; }
    public DateTime _time { get; private set; }
    private readonly uint _id; 
    
    public static bool operator==(LogEntry a, LogEntry b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        return a._id == b._id;
    }

    public static bool operator !=(LogEntry a, LogEntry b)
    {
        return !(a == b);
    }

    public bool Equals(LogEntry other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return _id == other._id;
    }

    public override bool Equals(object obj)
    {
        return obj is LogEntry other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (int)_id;
    }
}

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private Inventory _inventory;
    [SerializeField] private CanvasGroup _containerStatus;
    [SerializeField] private Transform _slotContainer;
    [SerializeField] private InventorySlotUI _slotPrefab;
    [SerializeField] private TextMeshProUGUI _scoreText;
    [SerializeField] private PlayerController _playerController;
    [SerializeField] private GameManager _gameManager;
    [SerializeField] private TextMeshProUGUI _logText;

    private readonly List<InventorySlotUI> _slots = new();
    private bool _needsRefresh = true;
    
    private List<LogEntry> _logEntries { get; set; }= new();

    public bool IsOpen { get; private set; }

    private void Start()
    {
        _gameManager = FindAnyObjectByType<GameManager>();
        if (_gameManager != null)
        {
            _playerController = _gameManager.PlayerController;
            _gameManager.LogEvent += (logEntry) =>
            {
                _logEntries.Add(logEntry);
            };
        }
    }

    private void Update()
    {
        if (IsOpen)
        {
            _scoreText.SetText("Score: " + _playerController.CurrentScore);
        }
        
        var logText = "";

        for (var i = 0; i < _logEntries.Count; i++)
        {
            if (_logEntries[i]._timeLeft > 0)
            {
                _logEntries[i]._timeLeft -= Time.deltaTime;
                logText += $"{_logEntries[i]._text}\n";
            }
            else
            {
                _logEntries.RemoveAt(i);
                i--;
            }
        }

        _logText.ClearMesh();
        _logText.SetText(logText);
    }

    private void OnEnable()
    {
        _inventory.Changed += OnInventoryChanged;
        SetOpen(false);
    }

    private void OnDisable()
    {
        _inventory.Changed -= OnInventoryChanged;
    }

    public void OnTogglePressed(InputAction.CallbackContext ctx)  
    {
        SetOpen(!IsOpen);
    }

    private void OnInventoryChanged()
    {
        _needsRefresh = true;
        if (IsOpen) 
            Refresh();
    }

    public void SetOpen(bool open)
    {
        IsOpen = open;
        _containerStatus.alpha = open ? 1f : 0f;
        _containerStatus.interactable = open;
        _containerStatus.blocksRaycasts = open;
        _scoreText.alpha = open ? 1f : 0f;

        if (open && _needsRefresh) 
            Refresh();
    }

    private void Refresh()
    {
        _needsRefresh = false;
        int i = 0;

        foreach (var (item, amount) in _inventory.Items)
        {
            if (i >= _slots.Count)
                _slots.Add(Instantiate(_slotPrefab, _slotContainer));

            _slots[i].gameObject.SetActive(true);
            _slots[i].Set(item, amount);
            i++;
        }

        // hide leftover slots (items that were removed)
        for (; i < _slots.Count; i++)
            _slots[i].gameObject.SetActive(false);
    }
}