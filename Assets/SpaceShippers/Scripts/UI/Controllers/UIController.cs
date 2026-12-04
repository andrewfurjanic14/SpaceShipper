using System;
using Unity.VisualScripting;
using UnityEngine;

namespace SpaceShippers.Scripts.UI.Controllers
{
    public class UIController : MonoBehaviour
    {
        [SerializeField] private Inventory _inventory;
        [SerializeField] private InventoryUI _inventoryUI;
        [SerializeField] private CraftingUI _craftingUI;
        public CraftingUI CraftingUI => _craftingUI;

        private bool _needsRefresh = true;
        public bool InventoryIsOpen => _inventoryUI.IsOpen;
        public bool CraftingIsOpen => _craftingUI.IsOpen;
        
        private GameManager _gameManager;

        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
        }

        private void Start()
        {
            _inventoryUI.Initialize(_inventory);
            _craftingUI.Initialize(_inventory);

            _inventoryUI.SetOpen(false);
            _craftingUI.SetOpen(false);
        }

        private void OnEnable()
        {
            _inventory.Changed += OnInventoryChanged;
            CraftingStationDetector.StationInRangeChanged += OnStationInRangeChanged;
        }

        private void OnDisable()
        {
            _inventory.Changed -= OnInventoryChanged;
            CraftingStationDetector.StationInRangeChanged -= OnStationInRangeChanged;
        }

        private void OnInventoryChanged()
        {
            _needsRefresh = true;

            if (InventoryIsOpen)
                Refresh();
        }

        public void ToggleOpen(bool canCraft)
        {
            if (!canCraft)
            {
                _inventoryUI.SetOpen(!InventoryIsOpen);
            }
            else
            {
                _gameManager.TogglePause();
                _craftingUI.SetOpen(!CraftingIsOpen);

                if (!InventoryIsOpen)
                    _inventoryUI.SetOpen(true);
            }

            if (InventoryIsOpen && _needsRefresh)
                Refresh();
        }

        private void OnStationInRangeChanged(bool inRange)
        {
            if (!inRange && CraftingIsOpen)
            {
                _craftingUI.SetOpen(false);
            }
        }

        private void Refresh()
        {
            _needsRefresh = false;

            _inventoryUI.Refresh();
            _craftingUI.Refresh();
        }
    }
}
