using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TranslateVRC.Editor
{
    /// <summary>
    /// Utilitários de importação/exportação de arquivos de localização.
    /// Acessível via menus de contexto no Project ou pela TranslateVRCWindow.
    /// </summary>
    public static class LocalizationImporter
    {
        // ── Importar JSON → LanguageData ──────────────────────────────────────

        [MenuItem("Assets/TranslateVRC/Importar JSON de tradução")]
        public static void ImportFromJson()
        {
            string path = EditorUtility.OpenFilePanel("Selecionar JSON de tradução", "", "json");
            if (string.IsNullOrEmpty(path)) return;

            string json = File.ReadAllText(path, Encoding.UTF8);
            LanguageData data = ParseJson(json);
            if (data == null)
            {
                EditorUtility.DisplayDialog("TranslateVRC", "Falha ao parsear o JSON. Verifique o formato.", "OK");
                return;
            }

            string assetPath = $"Assets/TranslateVRC/Localization/Lang_{data.languageCode.Replace("-", "_")}.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));

            var existing = AssetDatabase.LoadAssetAtPath<LanguageData>(assetPath);
            if (existing != null)
            {
                existing.displayName = data.displayName;
                existing.entries     = data.entries;
                existing.BuildLookup();
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(data, assetPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TranslateVRC] Importado: {assetPath}");
        }

        // ── Exportar LanguageData → JSON ──────────────────────────────────────

        [MenuItem("Assets/TranslateVRC/Exportar JSON de tradução")]
        public static void ExportToJson()
        {
            var data = Selection.activeObject as LanguageData;
            if (data == null)
            {
                EditorUtility.DisplayDialog("TranslateVRC", "Selecione um LanguageData no Project.", "OK");
                return;
            }

            string path = EditorUtility.SaveFilePanel(
                "Salvar JSON",
                "",
                $"{data.languageCode}.json",
                "json");
            if (string.IsNullOrEmpty(path)) return;

            string json = SerializeToJson(data);
            File.WriteAllText(path, json, Encoding.UTF8);
            Debug.Log($"[TranslateVRC] Exportado para {path}");
        }

        [MenuItem("Assets/TranslateVRC/Exportar JSON de tradução", true)]
        private static bool ExportValidate() => Selection.activeObject is LanguageData;

        // ── Parse simples de JSON ─────────────────────────────────────────────

        public static LanguageData ParseJson(string json)
        {
            try
            {
                var data = ScriptableObject.CreateInstance<LanguageData>();
                data.languageCode = ExtractValue(json, "language");
                data.displayName  = ExtractValue(json, "displayName");
                data.entries      = new List<LocalizationEntry>();

                // Extrai o bloco "entries"
                int start = json.IndexOf("\"entries\"") + 9;
                start = json.IndexOf('{', start) + 1;
                int end = json.IndexOf('}', start);
                string entriesBlock = json.Substring(start, end - start);

                // Parseia cada linha "key": "value"
                var lines = entriesBlock.Split('\n');
                foreach (var line in lines)
                {
                    var trimmed = line.Trim().TrimEnd(',');
                    if (!trimmed.StartsWith("\"")) continue;

                    int k1 = trimmed.IndexOf('"') + 1;
                    int k2 = trimmed.IndexOf('"', k1);
                    int v1 = trimmed.IndexOf('"', k2 + 2) + 1;
                    int v2 = trimmed.LastIndexOf('"');
                    if (k2 > k1 && v2 > v1)
                    {
                        data.entries.Add(new LocalizationEntry
                        {
                            key   = trimmed.Substring(k1, k2 - k1),
                            value = trimmed.Substring(v1, v2 - v1)
                        });
                    }
                }

                return data;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[TranslateVRC] Erro ao parsear JSON: {e.Message}");
                return null;
            }
        }

        public static string SerializeToJson(LanguageData data)
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"language\": \"{data.languageCode}\",");
            sb.AppendLine($"  \"displayName\": \"{data.displayName}\",");
            sb.AppendLine("  \"entries\": {");

            for (int i = 0; i < data.entries.Count; i++)
            {
                bool last = (i == data.entries.Count - 1);
                string k  = data.entries[i].key.Replace("\"", "\\\"");
                string v  = data.entries[i].value.Replace("\"", "\\\"");
                sb.AppendLine($"    \"{k}\": \"{v}\"{(last ? "" : ",")}");
            }

            sb.AppendLine("  }");
            sb.Append("}");
            return sb.ToString();
        }

        private static string ExtractValue(string json, string key)
        {
            string search = $"\"{key}\":";
            int idx = json.IndexOf(search);
            if (idx < 0) return "";
            int start = json.IndexOf('"', idx + search.Length) + 1;
            int end   = json.IndexOf('"', start);
            return start > 0 && end > start ? json.Substring(start, end - start) : "";
        }
    }
}
