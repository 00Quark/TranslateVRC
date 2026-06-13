using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

#if VRC_SDK_VRCSDK3
using VRC.SDK3.Avatars.ScriptableObjects;
#endif

namespace TranslateVRC.Editor
{
    /// <summary>
    /// Clona VRCExpressionsMenu assets, substituindo as labels
    /// pelas traduções fornecidas, e salva na pasta de output.
    /// </summary>
    public static class MenuAssetWriter
    {
#if VRC_SDK_VRCSDK3

        /// <summary>
        /// Para cada idioma em translations, clona todos os menus escaneados
        /// e salva em outputFolder/langCode/.
        /// </summary>
        /// <param name="nodes">Lista de MenuNode do AvatarMenuScanner</param>
        /// <param name="translations">Dict[langCode → Dict[labelOriginal → labelTraduzida]]</param>
        /// <param name="outputFolder">Ex: "Assets/TranslateVRC/Output"</param>
        public static void WriteAll(
            List<AvatarMenuScanner.MenuNode> nodes,
            Dictionary<string, Dictionary<string, string>> translations,
            string outputFolder)
        {
            foreach (var kvp in translations)
            {
                string langCode = kvp.Key;
                var    dict     = kvp.Value;
                string folder   = $"{outputFolder}/{langCode}";
                System.IO.Directory.CreateDirectory(folder);

                foreach (var node in nodes)
                {
                    var original = node.asset as VRCExpressionsMenu;
                    if (original == null) continue;

                    WriteMenu(original, dict, folder, new HashSet<VRCExpressionsMenu>());
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static VRCExpressionsMenu WriteMenu(
            VRCExpressionsMenu original,
            Dictionary<string, string> dict,
            string folder,
            HashSet<VRCExpressionsMenu> visited)
        {
            if (original == null || visited.Contains(original)) return null;
            visited.Add(original);

            // Clona o asset
            var clone = Object.Instantiate(original);
            clone.name = original.name;

            // Substitui cada label
            foreach (var control in clone.controls)
            {
                if (dict.TryGetValue(control.name, out string translated))
                    control.name = translated;

                // Desce em submenus — clona e referencia o filho traduzido
                if (control.type == VRCExpressionsMenu.Control.ControlType.SubMenu
                    && control.subMenu != null)
                {
                    control.subMenu = WriteMenu(control.subMenu, dict, folder, visited);
                }
            }

            // Salva o asset clonado
            string safeName = SanitizeFileName(original.name);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{safeName}.asset");
            AssetDatabase.CreateAsset(clone, assetPath);

            return clone;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

#else
        public static void WriteAll(
            List<AvatarMenuScanner.MenuNode> nodes,
            Dictionary<string, Dictionary<string, string>> translations,
            string outputFolder)
        {
            Debug.LogWarning("[TranslateVRC] VRC SDK3 não encontrado. Nenhum asset foi escrito.");
        }
#endif
    }
}
