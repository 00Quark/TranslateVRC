using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

#if VRC_SDK_VRCSDK3
using VRC.SDK3.Avatars.Components;
#endif

namespace TranslateVRC.Editor
{
    public class TranslateVRCWindow : EditorWindow
    {
        // ── Avatar ────────────────────────────────────────────────────────────
        private GameObject _avatarRoot;
        private List<AvatarMenuScanner.MenuNode> _nodes = new List<AvatarMenuScanner.MenuNode>();

#if VRC_SDK_VRCSDK3
        private VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu _originalMenu;
#endif
        private bool _hasBackup = false;

        // ── Cache ─────────────────────────────────────────────────────────────
        private Dictionary<string, Dictionary<string, string>> _cache
            = new Dictionary<string, Dictionary<string, string>>();

        // ── Idiomas ───────────────────────────────────────────────────────────
        private static readonly string[] LANG_CODES = { "pt-BR", "en", "es", "ja" };
        private static readonly string[] LANG_NAMES = {
            "Portugues (Brasil)", "English", "Espanol", "Japanese"
        };

        // Codigos DeepL (maiusculos, PT-BR especifico)
        private static readonly Dictionary<string, string> DEEPL_CODES =
            new Dictionary<string, string>
            {
                { "pt-BR", "PT-BR" },
                { "en",    "EN"    },
                { "es",    "ES"    },
                { "ja",    "JA"    },
            };

        private int _srcLang = 1;   // default: English
        private int _tgtLang = 0;   // default: Portugues

        // ── Modo de traducao ──────────────────────────────────────────────────
        private enum TranslateMode { CacheOnly, API }
        private TranslateMode _mode = TranslateMode.CacheOnly;

        // ── API (DeepL) ───────────────────────────────────────────────────────
        private string _apiKey  = "";
        private bool   _apiFold = false;

        // Free tier usa api-free.deepl.com
        private const string DEEPL_TRANSLATE = "https://api-free.deepl.com/v2/translate";
        private const string DEEPL_USAGE     = "https://api-free.deepl.com/v2/usage";

        // ── Output ────────────────────────────────────────────────────────────
        private string _outputFolder = "Assets/TranslateVRC/Output";
        private string _cacheFolder  = "Assets/TranslateVRC/Localization";

        // ── UI ────────────────────────────────────────────────────────────────
        private Vector2     _scrollMenus;
        private bool        _isTranslating = false;
        private float       _progress      = 0f;
        private string      _status        = "";
        private bool        _statusIsError = false;
        private IEnumerator _routine;
        private Dictionary<string, string> _translations_single;

        // ── Estilos ───────────────────────────────────────────────────────────
        private GUIStyle _styleHeader;
        private GUIStyle _styleSub;
        private GUIStyle _styleSection;
        private bool     _stylesInit = false;

        [MenuItem("Tools/TranslateVRC")]
        public static void Open()
        {
            var w = GetWindow<TranslateVRCWindow>("TranslateVRC");
            w.minSize = new Vector2(460, 590);
        }

        private void OnEnable() => LoadAllCaches();

        private void InitStyles()
        {
            if (_stylesInit) return;
            _stylesInit = true;

            _styleHeader = new GUIStyle(EditorStyles.boldLabel)
                { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            _styleSub = new GUIStyle(EditorStyles.miniLabel)
                { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _styleSection = new GUIStyle(EditorStyles.boldLabel)
                { fontSize = 11 };
        }

        // =====================================================================
        //  GUI
        // =====================================================================
        private void OnGUI()
        {
            InitStyles();

            // Header
            GUILayout.Space(8);
            GUILayout.Label("TranslateVRC", _styleHeader);
            GUILayout.Label("Automatic translation of VRChat avatar menus", _styleSub);
            GUILayout.Space(4);
            DrawSeparator();

            // 1. Avatar
            GUILayout.Label("1  Avatar", _styleSection);
            var newAvatar = (GameObject)EditorGUILayout.ObjectField(
                "Avatar Root", _avatarRoot, typeof(GameObject), true);

            if (newAvatar != _avatarRoot)
            {
                _avatarRoot = newAvatar;
                _nodes.Clear();
                _hasBackup  = false;
                _status     = "";

                if (_avatarRoot != null)
                {
                    _nodes = AvatarMenuScanner.Scan(_avatarRoot);
                    _status        = _nodes.Count == 0
                        ? "No VRCExpressionsMenu found on this avatar."
                        : $"{_nodes.Count} menu(s) found.";
                    _statusIsError = _nodes.Count == 0;
                }
            }

            if (_nodes.Count > 0)
            {
                GUILayout.Space(4);
                _scrollMenus = EditorGUILayout.BeginScrollView(_scrollMenus, GUILayout.Height(110));
                foreach (var node in _nodes)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(node.path, EditorStyles.boldLabel);
                    string preview = node.labels.Count > 0
                        ? string.Join(", ", node.labels.ToArray()) : "(no labels)";
                    if (preview.Length > 72) preview = preview.Substring(0, 72) + "...";
                    GUILayout.Label($"{node.labels.Count} label(s): {preview}",
                                    EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndVertical();
                    GUILayout.Space(2);
                }
                EditorGUILayout.EndScrollView();
            }

            GUILayout.Space(6);
            DrawSeparator();

            // 2. Source language
            GUILayout.Label("2  Source Language  (language the menus are currently in)", _styleSection);
            DrawLangButtons(ref _srcLang, new Color(0.55f, 0.25f, 0.9f));

            GUILayout.Space(6);
            DrawSeparator();

            // 3. Target language
            GUILayout.Label("3  Target Language  (language to translate into)", _styleSection);
            DrawLangButtons(ref _tgtLang, new Color(0.55f, 0.25f, 0.9f));

            if (_srcLang == _tgtLang)
                EditorGUILayout.HelpBox("Source and target language are the same.", MessageType.Warning);

            GUILayout.Space(6);
            DrawSeparator();

            // 4. Translation method
            GUILayout.Label("4  Translation Method", _styleSection);
            EditorGUILayout.BeginHorizontal();
            DrawModeCard("Cache only",
                "Uses pre-translated strings.\nNo internet required.",
                TranslateMode.CacheOnly);
            DrawModeCard("API (DeepL)",
                "Translates via DeepL API and\nsaves results to cache.",
                TranslateMode.API);
            EditorGUILayout.EndHorizontal();

            if (_mode == TranslateMode.API)
            {
                GUILayout.Space(2);
                _apiFold = EditorGUILayout.Foldout(_apiFold, "API Settings (DeepL)", true);
                if (_apiFold)
                {
                    EditorGUI.indentLevel++;
                    _apiKey = EditorGUILayout.PasswordField("API Key", _apiKey);
                    EditorGUI.indentLevel--;
                    EditorGUILayout.HelpBox(
                        "Free tier: 500,000 chars/month - no credit card needed.\n" +
                        "Get your key at: deepl.com/pro-api",
                        MessageType.Info);
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Get free API key", GUILayout.Width(130)))
                        Application.OpenURL("https://www.deepl.com/pro-api");
                    if (GUILayout.Button("Test connection", GUILayout.Width(120)))
                        TestConnection();
                    EditorGUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(6);
            DrawSeparator();

            // Botao principal
            bool canRun = !_isTranslating && _nodes.Count > 0 && _srcLang != _tgtLang;
            GUI.enabled = canRun;
            if (GUILayout.Button(
                _isTranslating
                    ? "Translating... please wait"
                    : $"   Translate & Apply   {LANG_NAMES[_srcLang]}  ->  {LANG_NAMES[_tgtLang]}",
                GUILayout.Height(36)))
            {
                RunTranslation();
            }
            GUI.enabled = true;

            if (_hasBackup)
            {
                GUILayout.Space(2);
                var bgR = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.85f, 0.1f, 0.1f);
                if (GUILayout.Button("Restore original menus", GUILayout.Height(28)))
                    RestoreOriginal();
                GUI.backgroundColor = bgR;
            }

            if (_isTranslating)
            {
                var rect = EditorGUILayout.GetControlRect(false, 14);
                EditorGUI.ProgressBar(rect, _progress, $"{Mathf.RoundToInt(_progress * 100)}%");
            }

            // Footer
            GUILayout.FlexibleSpace();
            DrawSeparator();
            EditorGUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(_status))
            {
                var icon = _statusIsError
                    ? EditorGUIUtility.IconContent("console.erroricon.sml")
                    : EditorGUIUtility.IconContent("console.infoicon.sml");
                GUILayout.Label(icon,    GUILayout.Width(20), GUILayout.Height(18));
                GUILayout.Label(_status, EditorStyles.wordWrappedMiniLabel);
            }
            GUILayout.FlexibleSpace();
            var creditStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                fontStyle = FontStyle.Italic,
                normal    = { textColor = new Color(0.65f, 0.45f, 1f) }
            };
            if (GUILayout.Button("by 00Quark", creditStyle,
                GUILayout.Width(70), GUILayout.Height(18)))
            {
                Application.OpenURL("https://00quark.vercel.app");
            }
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        // =====================================================================
        //  HELPERS DE DESENHO
        // =====================================================================
        private void DrawLangButtons(ref int selectedIndex, Color highlight)
        {
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < LANG_CODES.Length; i++)
            {
                bool active = (selectedIndex == i);
                var  bg     = GUI.backgroundColor;
                GUI.backgroundColor = active ? highlight : new Color(0.25f, 0.25f, 0.25f);
                if (GUILayout.Button(
                    $"{LANG_NAMES[i]}\n({LANG_CODES[i]})",
                    GUILayout.Height(38), GUILayout.ExpandWidth(true)))
                    selectedIndex = i;
                GUI.backgroundColor = bg;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawModeCard(string title, string desc, TranslateMode mode)
        {
            bool active = (_mode == mode);
            var  bg     = GUI.backgroundColor;
            GUI.backgroundColor = active ? new Color(0.55f, 0.25f, 0.9f) : new Color(0.22f, 0.22f, 0.22f);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true));
            GUILayout.Label(title, EditorStyles.boldLabel);
            GUILayout.Label(desc,  EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();

            var rect = GUILayoutUtility.GetLastRect();
            if (Event.current.type == EventType.MouseDown
                && rect.Contains(Event.current.mousePosition))
            {
                _mode = mode;
                Event.current.Use();
                Repaint();
            }
            GUI.backgroundColor = bg;
        }

        private static void DrawSeparator()
        {
            var rect = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 0.35f));
            GUILayout.Space(3);
        }

        // =====================================================================
        //  TRADUCAO
        // =====================================================================
        private void RunTranslation()
        {
#if VRC_SDK_VRCSDK3
            var descriptor = _avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null && !_hasBackup)
            {
                _originalMenu = descriptor.expressionsMenu;
                _hasBackup    = true;
            }
#endif
            _translations_single = new Dictionary<string, string>();
            _progress      = 0f;
            _isTranslating = true;
            _status        = "Starting...";
            _statusIsError = false;
            _routine       = TranslateRoutine();
            EditorApplication.update += StepRoutine;
        }

        private void StepRoutine()
        {
            if (_routine == null || !_routine.MoveNext())
            {
                EditorApplication.update -= StepRoutine;
                _routine       = null;
                _isTranslating = false;
                _progress      = 1f;
                Repaint();
            }
        }

        private IEnumerator TranslateRoutine()
        {
            string src      = LANG_CODES[_srcLang];
            string tgt      = LANG_CODES[_tgtLang];
            string cacheKey = $"{src}-{tgt}";

            var allLabels = new HashSet<string>();
            foreach (var node in _nodes)
                foreach (var lbl in node.labels)
                    if (!string.IsNullOrWhiteSpace(lbl))
                        allLabels.Add(lbl);

            var labelList = new List<string>(allLabels);
            int total = labelList.Count;
            int done = 0, cacheHits = 0, apiCalls = 0, untranslated = 0;

            if (!_cache.ContainsKey(cacheKey))
                _cache[cacheKey] = new Dictionary<string, string>();

            foreach (var label in labelList)
            {
                if (_cache[cacheKey].TryGetValue(label, out string cached))
                {
                    _translations_single[label] = cached;
                    cacheHits++;
                }
                else if (_mode == TranslateMode.API)
                {
                    _status = $"[{src} -> {tgt}] {label}...";
                    Repaint();
                    string translated = CallTranslate(label, src, tgt);
                    _translations_single[label] = translated;
                    _cache[cacheKey][label]      = translated;
                    apiCalls++;
                }
                else
                {
                    _translations_single[label] = label;
                    untranslated++;
                }

                done++;
                _progress = (float)done / total;
                yield return null;
            }

            if (_mode == TranslateMode.API && apiCalls > 0)
                SaveCache(cacheKey, src, tgt);

            _status = "Writing assets...";
            Repaint();
            yield return null;

            var wrappedDict = new Dictionary<string, Dictionary<string, string>>
                { { tgt, _translations_single } };
            MenuAssetWriter.WriteAll(_nodes, wrappedDict, _outputFolder);
            ApplyToAvatar(tgt, $"{_outputFolder}/{tgt}");

            var parts = new List<string>();
            if (cacheHits    > 0) parts.Add($"{cacheHits} from cache");
            if (apiCalls     > 0) parts.Add($"{apiCalls} via DeepL");
            if (untranslated > 0) parts.Add($"{untranslated} kept as-is (not in cache)");

            _status        = $"Applied [{LANG_NAMES[_tgtLang]}] - {string.Join(", ", parts.ToArray())}. " +
                              "Use 'Restore' to revert.";
            _statusIsError = false;
            Repaint();
        }

        private void ApplyToAvatar(string lang, string outFolder)
        {
#if VRC_SDK_VRCSDK3
            var descriptor = _avatarRoot?.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null) return;

            string rootName = _originalMenu != null ? _originalMenu.name
                : descriptor.expressionsMenu != null ? descriptor.expressionsMenu.name : "";

            string[] guids = string.IsNullOrEmpty(rootName)
                ? AssetDatabase.FindAssets("t:VRCExpressionsMenu", new[] { outFolder })
                : AssetDatabase.FindAssets($"t:VRCExpressionsMenu {rootName}", new[] { outFolder });

            if (guids.Length == 0)
                guids = AssetDatabase.FindAssets("t:VRCExpressionsMenu", new[] { outFolder });

            if (guids.Length == 0)
            {
                _status        = "Translated asset not found. Check the output folder.";
                _statusIsError = true;
                return;
            }

            var menu = AssetDatabase.LoadAssetAtPath<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
            if (menu != null)
            {
                Undo.RecordObject(descriptor, "TranslateVRC: Apply translated menu");
                descriptor.expressionsMenu = menu;
                EditorUtility.SetDirty(descriptor);
            }
#endif
        }

        private void RestoreOriginal()
        {
#if VRC_SDK_VRCSDK3
            var descriptor = _avatarRoot?.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null || !_hasBackup) return;

            Undo.RecordObject(descriptor, "TranslateVRC: Restore original menu");
            descriptor.expressionsMenu = _originalMenu;
            EditorUtility.SetDirty(descriptor);

            _hasBackup     = false;
            _status        = "Original menus restored.";
            _statusIsError = false;
            Repaint();
#endif
        }

        // =====================================================================
        //  API - DeepL
        // =====================================================================
        private string CallTranslate(string text, string src, string tgt)
        {
            if (src == tgt) return text;
            if (string.IsNullOrEmpty(_apiKey))
            {
                Debug.LogWarning("[TranslateVRC] DeepL API key is empty.");
                return text;
            }

            string srcCode = DEEPL_CODES.ContainsKey(src) ? DEEPL_CODES[src] : src.ToUpper();
            string tgtCode = DEEPL_CODES.ContainsKey(tgt) ? DEEPL_CODES[tgt] : tgt.ToUpper();

            // DeepL usa form-urlencoded
            string body = $"auth_key={UnityEngine.Networking.UnityWebRequest.EscapeURL(_apiKey)}" +
                          $"&text={UnityEngine.Networking.UnityWebRequest.EscapeURL(text)}" +
                          $"&source_lang={srcCode}" +
                          $"&target_lang={tgtCode}";

            var req = new UnityEngine.Networking.UnityWebRequest(DEEPL_TRANSLATE, "POST");
            req.uploadHandler   = new UnityEngine.Networking.UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
            req.timeout = 12;

            var op = req.SendWebRequest();
            while (!op.isDone) { }

            if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[TranslateVRC] DeepL '{text}' {srcCode}->{tgtCode}: {req.error}\n{req.downloadHandler.text}");
                return text;
            }

            // Resposta: {"translations":[{"detected_source_language":"EN","text":"Expressoes"}]}
            string json = req.downloadHandler.text;
            int s = json.IndexOf("\"text\":\"") + 8;
            int e = json.IndexOf("\"", s);
            return (s > 7 && e > s) ? UnescapeJson(json.Substring(s, e - s)) : text;
        }

        private void TestConnection()
        {
            if (string.IsNullOrEmpty(_apiKey))
            {
                _status        = "Please enter your DeepL API key first.";
                _statusIsError = true;
                Repaint();
                return;
            }

            var req = UnityEngine.Networking.UnityWebRequest.Get(DEEPL_USAGE);
            req.SetRequestHeader("Authorization", $"DeepL-Auth-Key {_apiKey}");
            req.timeout = 6;
            var op = req.SendWebRequest();
            while (!op.isDone) { }

            if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                _status        = $"DeepL auth failed: {req.error}";
                _statusIsError = true;
            }
            else
            {
                string json  = req.downloadHandler.text;
                string count = ExtractJsonValue(json, "character_count");
                string limit = ExtractJsonValue(json, "character_limit");
                _status        = $"DeepL connected - {count} / {limit} characters used this month.";
                _statusIsError = false;
            }
            Repaint();
        }

        private static string ExtractJsonValue(string json, string key)
        {
            int idx = json.IndexOf($"\"{key}\"");
            if (idx < 0) return "?";
            int colon = json.IndexOf(':', idx);
            int end   = json.IndexOfAny(new[] { ',', '}' }, colon);
            return json.Substring(colon + 1, end - colon - 1).Trim();
        }

        // =====================================================================
        //  CACHE
        // =====================================================================
        private void LoadAllCaches()
        {
            if (!Directory.Exists(_cacheFolder)) return;
            foreach (var file in Directory.GetFiles(_cacheFolder, "*.json"))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                LoadCache(key, file);
            }
        }

        private void LoadCache(string key, string path)
        {
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (!_cache.ContainsKey(key)) _cache[key] = new Dictionary<string, string>();

                int start = json.IndexOf("\"cache\"") + 7;
                start = json.IndexOf('{', start) + 1;
                int end = json.LastIndexOf('}');
                if (end <= start) return;

                foreach (var line in json.Substring(start, end - start - 1).Split('\n'))
                {
                    var t = line.Trim().TrimEnd(',');
                    if (!t.StartsWith("\"")) continue;
                    int k1 = 1, k2 = t.IndexOf('"', 1);
                    int v1 = t.IndexOf('"', k2 + 2) + 1;
                    int v2 = t.LastIndexOf('"');
                    if (k2 > k1 && v2 > v1)
                        _cache[key][t.Substring(k1, k2 - k1)] = t.Substring(v1, v2 - v1);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[TranslateVRC] Cache '{key}': {ex.Message}");
            }
        }

        private void SaveCache(string key, string src, string tgt)
        {
            if (!_cache.ContainsKey(key)) return;
            System.IO.Directory.CreateDirectory(_cacheFolder);

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"source\": \"{src}\",");
            sb.AppendLine($"  \"target\": \"{tgt}\",");
            sb.AppendLine("  \"cache\": {");
            var keys = new List<string>(_cache[key].Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                bool last = (i == keys.Count - 1);
                sb.AppendLine($"    \"{EscapeJson(keys[i])}\": \"{EscapeJson(_cache[key][keys[i]])}\"{(last ? "" : ",")}");
            }
            sb.AppendLine("  }");
            sb.Append("}");

            File.WriteAllText($"{_cacheFolder}/{key}.json", sb.ToString(), Encoding.UTF8);
        }

        // =====================================================================
        //  UTILS
        // =====================================================================
        private static string EscapeJson(string s) =>
            s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        private static string UnescapeJson(string s) =>
            s.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
    }
}
