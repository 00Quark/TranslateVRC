using System;
using System.Collections.Generic;
using UnityEngine;

namespace TranslateVRC
{
    [CreateAssetMenu(fileName = "LanguageData", menuName = "TranslateVRC/Language Data")]
    public class LanguageData : ScriptableObject
    {
        [Header("Identificação")]
        public string languageCode;       // ex: "pt-BR"
        public string displayName;        // ex: "Português (Brasil)"
        public Sprite flagIcon;           // opcional: ícone de bandeira

        [Header("Strings")]
        public List<LocalizationEntry> entries = new List<LocalizationEntry>();

        // Converte a lista para dicionário para lookup rápido em runtime
        private Dictionary<string, string> _lookup;

        public string Get(string key, string fallback = "")
        {
            if (_lookup == null) BuildLookup();
            return _lookup.TryGetValue(key, out string val) ? val : fallback;
        }

        public void BuildLookup()
        {
            _lookup = new Dictionary<string, string>();
            foreach (var entry in entries)
                if (!string.IsNullOrEmpty(entry.key))
                    _lookup[entry.key] = entry.value;
        }
    }

    [Serializable]
    public class LocalizationEntry
    {
        public string key;
        public string value;
    }
}
