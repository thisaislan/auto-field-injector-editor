using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Thisaislan.AutoFieldInjectorEditor.Editor.Utilities
{
    /// <summary>
    /// Project-level settings for controlling which source folders may be modified by Auto Field Injector.
    /// </summary>
    [FilePath("ProjectSettings/AutoFieldInjectorSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class AutoFieldInjectorSettings : ScriptableSingleton<AutoFieldInjectorSettings>
    {
        private const string DefaultAllowedScriptFolders = "Assets";
        private const string SettingsPath = "Project/Auto Field Injector";

        [SerializeField]
        private string allowedScriptFolders = DefaultAllowedScriptFolders;

        /// <summary>
        /// Returns whether a project-relative C# script path is inside one of the configured allowed folders.
        /// Folder matching is segment-aware, so "Assets" does not accidentally match "AssetsExternal".
        /// </summary>
        /// <param name="scriptPath">The project-relative path returned by AssetDatabase.</param>
        /// <returns>True when the script is inside an allowed folder.</returns>
        internal bool IsScriptPathAllowed(string scriptPath)
        {
            if (string.IsNullOrEmpty(scriptPath) ||
                !scriptPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string normalizedScriptPath = NormalizePath(scriptPath);
            string[] configuredFolders = GetConfiguredFolders();

            for (int i = 0; i < configuredFolders.Length; i++)
            {
                string folder = configuredFolders[i];
                if (normalizedScriptPath.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                    normalizedScriptPath.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private string[] GetConfiguredFolders()
        {
            if (string.IsNullOrWhiteSpace(allowedScriptFolders))
            {
                return new string[0];
            }

            string[] entries = allowedScriptFolders.Split(new[] { '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> folders = new List<string>(entries.Length);

            for (int i = 0; i < entries.Length; i++)
            {
                string folder = NormalizePath(entries[i].Trim()).TrimEnd('/');
                if (string.IsNullOrEmpty(folder) || folder.StartsWith("/", StringComparison.Ordinal) ||
                    ContainsParentDirectorySegment(folder))
                {
                    continue;
                }

                folders.Add(folder);
            }

            return folders.ToArray();
        }

        private static string NormalizePath(string path)
        {
            return path.Replace('\\', '/').Trim();
        }

        private static bool ContainsParentDirectorySegment(string path)
        {
            string[] segments = path.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == "..")
                {
                    return true;
                }
            }

            return false;
        }

        [SettingsProvider]
        private static SettingsProvider CreateSettingsProvider()
        {
            return new SettingsProvider(SettingsPath, SettingsScope.Project)
            {
                label = "Auto Field Injector",
                guiHandler = DrawSettingsGUI,
                keywords = new HashSet<string>(new[]
                {
                    "Auto Field Injector",
                    "script",
                    "folders",
                    "Assets",
                    "source code"
                })
            };
        }

        private static void DrawSettingsGUI(string searchContext)
        {
            AutoFieldInjectorSettings settings = instance;

            EditorGUILayout.LabelField("Editable Script Folders", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "The Inspector drop zone is shown only for MonoBehaviour scripts inside these folders. " +
                "By default, only scripts under Assets are editable. Enter one project-relative folder per line. " +
                "Package folders are excluded unless you explicitly add them; package-managed files may be read-only or replaced by the package manager.",
                MessageType.Info);

            EditorGUI.BeginChangeCheck();
            string updatedFolders = EditorGUILayout.TextArea(settings.allowedScriptFolders, GUILayout.MinHeight(72f));
            if (EditorGUI.EndChangeCheck())
            {
                settings.allowedScriptFolders = updatedFolders;
                settings.Save(true);
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Reset to Assets"))
            {
                settings.allowedScriptFolders = DefaultAllowedScriptFolders;
                settings.Save(true);
            }
        }
    }
}
