using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// File d'attente persistante des envois LMS en échec réseau, stockée chiffrée (AES-256-CBC) dans les PlayerPrefs
    /// et rejouée au démarrage et après chaque envoi. La clé dérive d'un secret propre au poste : c'est une protection
    /// contre la lecture/modification triviale des résultats, pas un coffre-fort (voir README_LMS.md).
    /// </summary>
    public sealed class OfflineQueue
    {
        [Serializable]
        private sealed class Store
        {
            public List<string> items = new List<string>();
        }

        private readonly string prefsKey;
        private readonly byte[] key;
        private Store store;

        public OfflineQueue(string prefsKey, string secret)
        {
            this.prefsKey = prefsKey;
            using (var sha = SHA256.Create()) key = sha.ComputeHash(Encoding.UTF8.GetBytes(secret ?? string.Empty));
            Load();
        }

        public int Count => store.items.Count;
        public IReadOnlyList<string> Items => store.items;

        public void Enqueue(string payload)
        {
            store.items.Add(payload);
            Save();
        }

        public string Peek() => store.items.Count > 0 ? store.items[0] : null;

        public void Dequeue()
        {
            if (store.items.Count == 0) return;
            store.items.RemoveAt(0);
            Save();
        }

        private void Load()
        {
            string raw = PlayerPrefs.GetString(prefsKey, string.Empty);
            store = new Store();
            if (string.IsNullOrEmpty(raw)) return;
            try
            {
                store = JsonUtility.FromJson<Store>(Decrypt(raw, key)) ?? new Store();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OfflineQueue] File illisible, réinitialisée : {ex.Message}");
                store = new Store();
            }
        }

        private void Save()
        {
            PlayerPrefs.SetString(prefsKey, Encrypt(JsonUtility.ToJson(store), key));
            PlayerPrefs.Save();
        }

        public static string Encrypt(string plainText, byte[] key)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = key;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.GenerateIV();
                using (var encryptor = aes.CreateEncryptor())
                using (var ms = new MemoryStream())
                {
                    ms.Write(aes.IV, 0, aes.IV.Length);
                    byte[] plain = Encoding.UTF8.GetBytes(plainText);
                    byte[] cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                    ms.Write(cipher, 0, cipher.Length);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }

        public static string Decrypt(string base64, byte[] key)
        {
            byte[] all = Convert.FromBase64String(base64);
            using (var aes = Aes.Create())
            {
                aes.Key = key;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                var iv = new byte[16];
                Buffer.BlockCopy(all, 0, iv, 0, 16);
                aes.IV = iv;
                using (var decryptor = aes.CreateDecryptor())
                {
                    byte[] plain = decryptor.TransformFinalBlock(all, 16, all.Length - 16);
                    return Encoding.UTF8.GetString(plain);
                }
            }
        }
    }
}
