using UnityEngine;
using System.Collections.Generic;

public class MiniMap : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform player;

    [Header("Icon Prefabs")]
    [SerializeField] private RectTransform enemyIconPrefab;
    [SerializeField] private RectTransform debrisIconPrefab;
    [SerializeField] private RectTransform asteroidIconPrefab;
    [SerializeField] private RectTransform planetIconPrefab;

    [Header("Radar Settings")]
    [SerializeField] private float radarRange = 500f;
    [SerializeField] private float radarRadius = 115f;
    [SerializeField] private float planetScaleMultiplier = 1f;

    private Dictionary<MiniMapTarget, RectTransform> icons =
        new Dictionary<MiniMapTarget, RectTransform>();

    private void LateUpdate()
    {
        if (player == null)
            return;

        MiniMapTarget[] targets =
            FindObjectsByType<MiniMapTarget>(
                FindObjectsSortMode.None
            );

        foreach (MiniMapTarget target in targets)
        {
            if (!icons.ContainsKey(target))
            {
                CreateIcon(target);
            }

            UpdateIcon(target);
        }

        RemoveDestroyedTargets();
    }

    private void CreateIcon(MiniMapTarget target)
    {
        RectTransform prefab;
        switch (target.targetType)
        {
            case (MiniMapTarget.TargetType.Planet):
                prefab = planetIconPrefab;
                break;
            case (MiniMapTarget.TargetType.Enemy):
                prefab = enemyIconPrefab;
                break;
            case (MiniMapTarget.TargetType.Debris):
                prefab = debrisIconPrefab;
                break;
            case (MiniMapTarget.TargetType.Asteroid):
                prefab = asteroidIconPrefab;
                break;
            default:
                Debug.LogWarning($"Unknown target type {target.targetType} for {target.name}. Using enemy icon as default.");
                prefab = enemyIconPrefab;
                break;
        }
        RectTransform icon = Instantiate(prefab, transform);

        icons.Add(target, icon);
    }

    private void UpdateIcon(MiniMapTarget target)
    {
        RectTransform icon = icons[target];

        Vector3 relativePosition =
            target.transform.position - player.position;

        relativePosition =
            Quaternion.Inverse(player.rotation) * relativePosition;

        float detectionRange = radarRange;

        if (target.targetType == MiniMapTarget.TargetType.Planet)
        {
            Renderer planetRenderer =
                target.GetComponentInChildren<Renderer>();

            if (planetRenderer != null)
            {
                float planetRadius = planetRenderer.bounds.size.x / 2f;

                detectionRange += planetRadius * planetScaleMultiplier;
            }
        }

        // Use projected distance for planets and 3D distance for enemies.
        float distance =
            target.targetType == MiniMapTarget.TargetType.Planet
            ? new Vector2(relativePosition.x, relativePosition.z).magnitude
            : relativePosition.magnitude;

        if (distance > detectionRange)
        {
            icon.gameObject.SetActive(false);
            return;
        }

        icon.gameObject.SetActive(true);

        Vector2 mapPosition = new Vector2(
            relativePosition.x,
            relativePosition.z
        );

        mapPosition *= radarRadius / radarRange;

        icon.anchoredPosition = mapPosition;

        // Scale planet icons.
        if (target.targetType == MiniMapTarget.TargetType.Planet)
        {
            Renderer planetRenderer =
                target.GetComponentInChildren<Renderer>();

            if (planetRenderer != null)
            {
                float planetDiameter = planetRenderer.bounds.size.x;

                float iconSize = planetDiameter *
                                 (radarRadius / radarRange) *
                                 planetScaleMultiplier;

                icon.sizeDelta = new Vector2(iconSize, iconSize);
            }
        }

        // Rotate enemy icons toward the player.
        else if (target.targetType == MiniMapTarget.TargetType.Enemy)
        {
            Vector2 direction = -mapPosition;

            if (direction.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(direction.y, direction.x)
                              * Mathf.Rad2Deg - 90f;

                icon.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }

    private void RemoveDestroyedTargets()
    {
        List<MiniMapTarget> removedTargets =
            new List<MiniMapTarget>();

        foreach (var entry in icons)
        {
            if (entry.Key == null ||
                !entry.Key.isActiveAndEnabled)
            {
                Destroy(entry.Value.gameObject);
                removedTargets.Add(entry.Key);
            }
        }

        foreach (MiniMapTarget target in removedTargets)
        {
            icons.Remove(target);
        }
    }
}
