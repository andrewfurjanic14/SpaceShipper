using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts
{
    
    [DisallowMultipleComponent]
    public class SaveTagger : MonoBehaviour
    {
        [SerializeField] private List<MonoBehaviour> statesToSave = new();

        [SerializeField] public ulong tagId;

        private void Awake()
        {
        }

        public string Serialize()
        {
            var stateData = new List<string>();
            stateData.Add(JsonUtility.ToJson(gameObject.transform.position));
            stateData.Add(JsonUtility.ToJson(gameObject.transform.rotation));
            stateData.Add(JsonUtility.ToJson(gameObject.transform.localScale));
            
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
            if (stateData.Length < 3) return;

            JsonUtility.FromJsonOverwrite(stateData[0], gameObject.transform.position);
            JsonUtility.FromJsonOverwrite(stateData[1], gameObject.transform.rotation);
            JsonUtility.FromJsonOverwrite(stateData[2], gameObject.transform.localScale);

            for (var i = 3; i < statesToSave.Count + 3; i++)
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