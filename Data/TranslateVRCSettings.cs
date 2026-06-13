using System;
using System.Collections.Generic;
using UnityEngine;

namespace TranslateVRC
{
    /// <summary>
    /// ScriptableObject de configurações persistentes da ferramenta.
    /// Criado automaticamente em Assets/TranslateVRC/Data/Settings.asset
    /// </summary>
    [CreateAssetMenu(fileName = "Settings", menuName = "TranslateVRC/Settings")]
    public class TranslateVRCSettings : ScriptableObject
    {
        [Header("API")]
        public string apiProvider = "LibreTranslate";
        public string apiUrl      = "https://libretranslate.com";
        public string apiKey      = "";
        public string sourceLang  = "en";

        [Header("Idiomas alvo")]
        public List<LanguageEntry> languages = new List<LanguageEntry>
        {
            new LanguageEntry { code = "pt-BR", displayName = "Português (Brasil)", enabled = true  },
            new LanguageEntry { code = "en",    displayName = "English",             enabled = true  },
            new LanguageEntry { code = "es",    displayName = "Español",             enabled = true  },
            new LanguageEntry { code = "ja",    displayName = "日本語",               enabled = true  },
        };

        [Header("Output")]
        [Tooltip("Pasta onde os menus traduzidos serão salvos (relativa a Assets/)")]
        public string outputFolder = "Assets/TranslateVRC/Output";

        [Tooltip("Pasta onde o cache JSON de traduções é salvo")]
        public string cacheFolder  = "Assets/TranslateVRC/Localization";
    }

    [Serializable]
    public class LanguageEntry
    {
        public string code;
        public string displayName;
        public bool   enabled;
    }
}
