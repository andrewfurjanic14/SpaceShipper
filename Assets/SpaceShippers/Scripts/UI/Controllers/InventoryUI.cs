using System;
using System.Collections.Generic;
using SpaceShippers.Scripts.UI.Views;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceShippers.Scripts.UI.Controllers
{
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
        [SerializeField] private CanvasGroup _status;
        [SerializeField] private Transform _slotContainer;
        [SerializeField] private InventorySlotUI _slotPrefab;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private PlayerController _playerController;
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private TextMeshProUGUI _logText;

        private readonly List<InventorySlotUI> _slots = new();
        private Inventory _inventory;
        private List<LogEntry> _logEntries { get; set; }= new();
        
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
        
        public void OnToggle(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                SetOpen(!IsOpen);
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

        public bool IsOpen { get; private set; }

        public void Initialize(Inventory inventory) => _inventory = inventory;

        public void SetOpen(bool open)
        {
            IsOpen = open;
            _status.alpha = open ? 1f : 0f;
            _status.interactable = open;
            _status.blocksRaycasts = open;
            _scoreText.alpha = open ? 1f : 0f;
        }

        public void Refresh()
        {
            int i = 0;

            foreach (var (item, amount) in _inventory.Items)
            {
                if (i >= _slots.Count)
                    _slots.Add(Instantiate(_slotPrefab, _slotContainer));

                _slots[i].gameObject.SetActive(true);
                _slots[i].Set(item, amount);
                i++;
            }
        }
    }
}