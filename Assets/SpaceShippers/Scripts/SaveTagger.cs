using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts
{
    [DisallowMultipleComponent]
    public class SaveTagger : MonoBehaviour
    {
        [SerializeField] private List<object> statesToSave = new();

        [SerializeField] public ulong tagId;

        private void Awake()
        {
            statesToSave.Add(transform);
            // statesToSave.Add(rigidbody);
        }

        public string Serialize()
        {
            var stateData = new List<string>();
            for (var i = 0; i < statesToSave.Count; i++)
            {
                var state = statesToSave[i];
                if (state == null) continue;
                stateData.Add(JsonUtility.ToJson(state));
            }

            return string.Join(";", stateData);
        }
        
        public void Deserialize(string serializedData)
        {
            var stateData = serializedData.Split(';');
            for (var i = 0; i < statesToSave.Count; i++)
            {
                var state = statesToSave[i];
                if (state == null || i >= stateData.Length) continue;
                JsonUtility.FromJsonOverwrite(stateData[i], state);
            }
        }

        public override bool Equals(object other)
        {
            if (other is SaveTagger otherTagger)
            {
                return tagId == otherTagger.tagId;
            }

            return false; 
        }

        public override int GetHashCode()
        {
            return tagId.GetHashCode();
        }
    }
}