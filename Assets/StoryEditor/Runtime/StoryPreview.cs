using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace VNStoryEditor
{
    internal static class StoryPreview
    {
        public const string EditorScene = "VNStoryEditor";

        public static void Start(IEnumerable<StoryDocument> documents, StoryDocument chapter, string lineId, string tags)
        {
            var drafts = new Dictionary<string, StoryDocument>(StringComparer.Ordinal);
            foreach (StoryDocument document in documents)
                drafts[document.ChapterName] = document;

            GlobalDataManager.GetInstance().BeginPreviewSession();
            ScriptParser.PreviewSource = name => drafts.TryGetValue(name, out StoryDocument draft) ? Parse(draft) : null;
            VNManager manager = VNManager.GetInstance();
            manager.SetDebugScriptTags(tags.Split(new[] { ',', '，', '|', ' ', ';', '；' }, StringSplitOptions.RemoveEmptyEntries));
            manager.StartGame(chapter.ChapterName, lineId, ignoreChoiceWhenFastForward: true);
        }

        public static void Stop()
        {
            VNManager.GetInstance().StopStoryEditorPreview();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/StoryEditor/Scenes/VNStoryEditor.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(EditorScene);
#endif
        }

        private static ScriptParser.ScriptData Parse(StoryDocument chapter)
        {
            var result = new ScriptParser.ScriptData();
            foreach (StoryRow row in chapter.Rows)
            {
                var line = new StoryLine
                {
                    ID = row[StoryField.ID].Trim(),
                    Speaker = row[StoryField.Speaker].Trim(),
                    HeadProfile = row[StoryField.HeadProfile].Trim(),
                    CharLeft = row[StoryField.CharLeft].Trim(),
                    CharMid = row[StoryField.CharMid].Trim(),
                    CharRight = row[StoryField.CharRight].Trim(),
                    Text = row[StoryField.Text].Trim(),
                    Background = row[StoryField.Background].Trim(),
                    BGM = row[StoryField.BGM].Trim(),
                    Voice = row[StoryField.Voice].Trim(),
                    Command = row[StoryField.Command].Trim(),
                    Note = row[StoryField.Note].Trim()
                };
                if (line.ID.Length > 0)
                    result.IDMap[line.ID] = result.Lines.Count;
                result.Lines.Add(line);
            }
            return result;
        }
    }
}
