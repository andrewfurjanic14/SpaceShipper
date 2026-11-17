using System;
using UnityEngine;

public class CraftingStationDetector : MonoBehaviour
{
    [SerializeField] private float _range = 10f;
    [SerializeField] private LayerMask _stationLayer = ~0;

    public static event Action<bool> CanCraftChanged;
    private bool _canCraft;
    
    private void Update()
    {
        var ray = new Ray(transform.position, transform.forward);
        bool hit = Physics.Raycast(ray, _range, _stationLayer, QueryTriggerInteraction.Ignore);

        if (hit == _canCraft) return;
        _canCraft = hit;
        CanCraftChanged?.Invoke(hit);
    }
}
