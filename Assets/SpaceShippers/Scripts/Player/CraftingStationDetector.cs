using System;
using UnityEngine;

public class CraftingStationDetector : MonoBehaviour
{
    [SerializeField] private float _range = 10f;
    [SerializeField] private LayerMask _stationLayer = ~0;

    public static event Action<bool> StationInRangeChanged;
    public bool StationInRange { get; private set; }
    
    private void Update()
    {
        var ray = new Ray(transform.position, transform.forward);
        bool hit = Physics.Raycast(ray, _range, _stationLayer, QueryTriggerInteraction.Ignore);

        if (hit == StationInRange) return;
        StationInRange = hit;
        StationInRangeChanged?.Invoke(hit);
    }
}
