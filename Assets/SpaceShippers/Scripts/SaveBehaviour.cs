using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using CompressionLevel = UnityEngine.CompressionLevel;

namespace SpaceShippers.Scripts
{
    [Serializable]
    public class SaveData
    {
        [SerializeField] public string serializedGameManager;
        [SerializeField] public string serializedTaggedStates;
    }
    
    
    /// Incomplete class for saving and loading game state, including the GameManager and any tagged states.
    /// This class handles serialization, encryption, and compression of game data for saving to disk.
    /// It also provides methods for deserializing and restoring game state from saved data.
    public class SaveBehaviour : MonoBehaviour
    {
        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            
            _gameManager = FindAnyObjectByType<GameManager>();
        }
        
        private Dictionary<ulong, SaveTagger> _saveHandles = new Dictionary<ulong, SaveTagger>();
        
        
        private GameManager _gameManager;

        public void Save()
        {
            SaveData saveData = new SaveData();
            saveData.serializedGameManager = _gameManager.SerializeGameState();
            saveData.serializedTaggedStates = Serialize();
            
            // Serialize data to JSON and save to file
            string jsonData = JsonUtility.ToJson(saveData);
            
            var unEncryptedData = System.Text.Encoding.UTF8.GetBytes(jsonData).ToList();
            var hash = Hash128.Compute(unEncryptedData);
            
            byte[] key = { 0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80, 0x90, 0xA0, 0xB0, 0xC0, 0xD0, 0xE0, 0xF0, 0x00 };
            var encryptedData = CompressAndEncrypt(unEncryptedData, key);
            
            string fullData = hash.ToString() + "\n" + Convert.ToBase64String(encryptedData);
            
            // Save to file
            System.IO.Directory.CreateDirectory(Application.persistentDataPath + "quick_save");
            System.IO.File.WriteAllText(Application.persistentDataPath + "quick_save/sv_dat.bin", fullData);
        }

        public void Load()
        {
            // read file
            var fileData = System.IO.File.ReadAllText(Application.persistentDataPath + "quick_save/sv_dat.bin");
            if (string.IsNullOrEmpty(fileData))
            {
                Debug.LogError("Save file not found or is empty.");
                return;
            }
            var lines = fileData.Split('\n');
            var hash = Hash128.Parse(lines[0]);
            var encryptedData = Convert.FromBase64String(lines[1]);

            // Decrypt and decompress the data
            byte[] key = { 0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80, 0x90, 0xA0, 0xB0, 0xC0, 0xD0, 0xE0, 0xF0, 0x00 };
            var unEncryptedData = DecryptAndDecompress(encryptedData, key);

            var computedHash = Hash128.Compute(unEncryptedData);
            
            if (computedHash != hash)
            {
                Debug.LogError("Save file integrity check failed. The file may be corrupted or tampered with.");
                return;
            }


            // Convert the decrypted data back to a string
            string jsonData = System.Text.Encoding.UTF8.GetString(unEncryptedData.ToArray());

            // Deserialize data
            var saveData = JsonUtility.FromJson<SaveData>(jsonData);

            // Apply deserialized data to game manager and tagged states
            Deserialize(saveData.serializedTaggedStates);
            _gameManager.DeserializeGameState(saveData.serializedGameManager);
        }
        
        public string Serialize()
        {
            var stateData = new List<string>();
            foreach (var saveHandle in _saveHandles)
            {
                if (saveHandle.Value == null) continue;
                stateData.Add(saveHandle.Key + "::" + saveHandle.Value.Serialize());
            }

            return string.Join("::;", stateData);
        }
        
        public void Deserialize(string serializedData)
        {
            var stateData = serializedData.Split("::;");
            foreach (var entry in stateData)
            {
                var parts = entry.Split("::");
                if (parts.Length != 2) continue;

                if (uint.TryParse(parts[0], out uint tagId))
                {
                    if (_saveHandles.TryGetValue(tagId, out SaveTagger saveHandle))
                    {
                        saveHandle.Deserialize(parts[1]);
                    }
                }
            }
        }

        private void Start()
        {
            var saveTaggers = FindObjectsByType<SaveTagger>(FindObjectsSortMode.None);
            foreach (var saveTagger in saveTaggers)
            {
                _saveHandles.TryAdd(saveTagger.tagId, saveTagger);
            }
        }
        
        public static byte[] CompressAndEncrypt(List<byte> data, byte[] key)
        {
            // Convert List<byte> to byte[] (or use CollectionsMarshal.AsSpan(data) in .NET 5+)
            byte[] rawBytes = data.ToArray();

            using var outputStream = new MemoryStream();
            using var aes = Aes.Create();
            aes.Key = key;
        
            // 1. Write the randomly generated IV to the beginning of the output
            outputStream.Write(aes.IV, 0, aes.IV.Length);

            // 2. Chain the streams: Data -> Brotli (Compress) -> CryptoStream (Encrypt) -> MemoryStream
            using (var cryptoStream = new CryptoStream(outputStream, aes.CreateEncryptor(), CryptoStreamMode.Write))
            using (var brotliStream = new BrotliStream(cryptoStream, CompressionMode.Compress))
            {
                brotliStream.Write(rawBytes, 0, rawBytes.Length);
            }

            return outputStream.ToArray();
        }

        public static List<byte> DecryptAndDecompress(byte[] encryptedData, byte[] key)
        {
            using var inputStream = new MemoryStream(encryptedData);
            using var aes = Aes.Create();
            aes.Key = key;

            // 1. Read the IV from the first 16 bytes
            byte[] iv = new byte[aes.BlockSize / 8];
            var numRead = inputStream.Read(iv, 0, iv.Length);
            if (numRead != iv.Length)
            {
                throw new InvalidOperationException("Failed to read the initialization vector (IV) from the encrypted data.");
            }
            aes.IV = iv;

            // 2. Reverse the chain: MemoryStream -> CryptoStream (Decrypt) -> Brotli (Decompress) -> Output
            using var cryptoStream = new CryptoStream(inputStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var brotliStream = new BrotliStream(cryptoStream, CompressionMode.Decompress);
            using var outputStream = new MemoryStream();
        
            brotliStream.CopyTo(outputStream);
        
            return new List<byte>(outputStream.ToArray());
        }
    }
}