using System.Collections.Generic;
using UnityEngine;

#if VRC_SDK_VRCSDK3
using VRC.SDK3.Avatars.ScriptableObjects;
#endif

namespace TranslateVRC.Editor
{
    /// <summary>
    /// Varre o avatar e coleta todos os VRCExpressionsMenu linkados,
    /// retornando uma lista plana de MenuNode com caminho e labels.
    /// </summary>
    public static class AvatarMenuScanner
    {
        public class MenuNode
        {
            /// <summary>Asset original do menu</summary>
            public Object asset;

            /// <summary>Caminho legível, ex: "Root > Expressions > Face"</summary>
            public string path;

            /// <summary>Todas as labels encontradas neste menu (nome do controle)</summary>
            public List<string> labels = new List<string>();

            /// <summary>Nome do próprio menu (nome do asset)</summary>
            public string menuName;
        }

#if VRC_SDK_VRCSDK3

        /// <summary>
        /// Ponto de entrada. Recebe o GameObject root do avatar e devolve
        /// todos os menus encontrados recursivamente.
        /// </summary>
        public static List<MenuNode> Scan(GameObject avatarRoot)
        {
            var result = new List<MenuNode>();
            if (avatarRoot == null) return result;

            var descriptor = avatarRoot.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>();
            if (descriptor == null) return result;

            var rootMenu = descriptor.expressionsMenu;
            if (rootMenu == null) return result;

            var visited = new HashSet<VRCExpressionsMenu>();
            ScanMenu(rootMenu, "Root", visited, result);
            return result;
        }

        private static void ScanMenu(
            VRCExpressionsMenu menu,
            string currentPath,
            HashSet<VRCExpressionsMenu> visited,
            List<MenuNode> result)
        {
            if (menu == null || visited.Contains(menu)) return;
            visited.Add(menu);

            var node = new MenuNode
            {
                asset    = menu,
                path     = currentPath,
                menuName = menu.name
            };

            foreach (var control in menu.controls)
            {
                if (!string.IsNullOrWhiteSpace(control.name))
                    node.labels.Add(control.name);

                // Desce em submenus recursivamente
                if (control.type == VRCExpressionsMenu.Control.ControlType.SubMenu
                    && control.subMenu != null)
                {
                    string childPath = $"{currentPath} > {control.name}";
                    ScanMenu(control.subMenu, childPath, visited, result);
                }
            }

            result.Add(node);
        }

#else
        // Stub para quando o VRC SDK não está importado
        public static List<MenuNode> Scan(GameObject avatarRoot)
        {
            Debug.LogWarning("[TranslateVRC] VRC SDK3 não encontrado no projeto.");
            return new List<MenuNode>();
        }
#endif
    }
}
