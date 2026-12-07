using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts.UI.Controllers
{
    public class PauseUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup pauseGroup;
        //Hidden while the Esc menu is open. Leave empty to find the minimap, speedometer and speed bar automaticall
        [SerializeField] private CanvasGroup[] hideWhilePaused;
        private GameManager _gameManager;

        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
            _gameManager.PauseUI = this;
            pauseGroup.alpha = 0;
        }

        private void Start()
        {
            if (hideWhilePaused != null && hideWhilePaused.Length > 0) return;

            // Nothing assigned: find the HUD pieces and give each a CanvasGroup so it can be hidden
            var groups = new List<CanvasGroup>();
            foreach (var minimap in FindObjectsByType<MiniMap>(FindObjectsSortMode.None))
                AddGroup(groups, minimap);
            foreach (var speedometer in FindObjectsByType<Speedometer>(FindObjectsSortMode.None))
                AddGroup(groups, speedometer);
            foreach (var speedBar in FindObjectsByType<SpeedBar>(FindObjectsSortMode.None))
                AddGroup(groups, speedBar);

            hideWhilePaused = groups.ToArray();
        }

        private static void AddGroup(List<CanvasGroup> groups, Component target)
        {
            if (!target.TryGetComponent(out CanvasGroup group))
                group = target.gameObject.AddComponent<CanvasGroup>();

            if (!groups.Contains(group))
                groups.Add(group);
        }

        public void Toggle()
        {
            // Called just before GamePaused flips, so "not paused yet" means the menu is about to open
            bool opening = !_gameManager.GamePaused;

            pauseGroup.alpha = opening ? 1 : 0;

            // The rest of the HUD is hidden while the Esc menu is showing
            foreach (var group in hideWhilePaused)
            {
                if (group != null)
                    group.alpha = opening ? 0 : 1;
            }
        }
    }
}