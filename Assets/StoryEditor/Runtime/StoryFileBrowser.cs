using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace VNStoryEditor
{
    internal static class StoryFileBrowser
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void VNStoryEditorOpen(string receiver);
        [DllImport("__Internal")] private static extern void VNStoryEditorDownload(string fileName, byte[] bytes, int size);
#endif

        public static void Open(MonoBehaviour receiver, Action<string, byte[]> receive)
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("打开剧本或素材清单", "", new[] { "剧本或素材清单", "json,xlsx" });
            if (!string.IsNullOrEmpty(path))
                receive(Path.GetFileName(path), File.ReadAllBytes(path));
#elif UNITY_WEBGL
            VNStoryEditorOpen(receiver.gameObject.name);
#endif
        }

        public static bool Save(string fileName, byte[] bytes)
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("导出剧情 Excel", "", fileName, "xlsx");
            if (string.IsNullOrEmpty(path)) return false;
            File.WriteAllBytes(path, bytes);
            return true;
#elif UNITY_WEBGL
            VNStoryEditorDownload(fileName + ".xlsx", bytes, bytes.Length);
            return true;
#else
            return false;
#endif
        }
    }
}
