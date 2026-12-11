using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VNStoryEditor
{
    public sealed class StoryMaterialPanel : MonoBehaviour
    {
        public TMP_Text heading;
        public Button previous;
        public Button next;
        public Button newBackground;
        public Button newMusic;
        public Button newSound;
        public TMP_InputField key;
        public TMP_InputField brief;
        public TMP_InputField delay;
        public TMP_InputField fade;
        public TMP_Text delayLabel;
        public TMP_Text fadeLabel;
        public TMP_InputField temporary;
        public TMP_InputField final;
        public Button import;
        public Button refresh;
        public Button apply;
        public Button saveDraft;
        public Button nextPending;

        private StoryEditorView view;
        private StoryRow row;
        private StoryMaterialCue existing;
        private StoryMaterialKind kind;
        private int index;

        internal int SelectedCue => index;

        internal void Initialize(StoryEditorView owner)
        {
            view = owner;
            previous.onClick.AddListener(() => SetRow(row, index - 1));
            next.onClick.AddListener(() => SetRow(row, index + 1));
            newBackground.onClick.AddListener(() => StartCue(StoryMaterialKind.Background));
            newMusic.onClick.AddListener(() => StartCue(StoryMaterialKind.Music));
            newSound.onClick.AddListener(() => StartCue(StoryMaterialKind.Sound));
            temporary.onSelect.AddListener(_ => Pick(temporary));
            final.onSelect.AddListener(_ => Pick(final));
            apply.onClick.AddListener(Apply);
            saveDraft.onClick.AddListener(view.ExportDraft);
            nextPending.onClick.AddListener(view.FindPendingMaterial);
            refresh.onClick.AddListener(view.RefreshAssetCatalog);
#if UNITY_EDITOR
            import.onClick.AddListener(Import);
#else
            import.gameObject.SetActive(false);
            refresh.gameObject.SetActive(false);
#endif
        }

        internal void SetRemoteRefresh(bool enabled)
        {
#if !UNITY_EDITOR
            refresh.gameObject.SetActive(enabled);
#endif
            refresh.GetComponentInChildren<TMP_Text>(true).text = enabled ? "刷新 COS 素材" : "刷新资源";
        }

        internal void SetRow(StoryRow selected, int cueIndex = 0)
        {
            row = selected;
            if (row != null && row.Materials.Count > 0)
            {
                index = Mathf.Clamp(cueIndex, 0, row.Materials.Count - 1);
                existing = row.Materials[index];
                kind = existing.Kind;
                LoadFields();
            }
            else
                StartCue(StoryMaterialKind.Background);
        }

        internal void RefreshStatus()
        {
            int total = row?.Materials.Count ?? 0;
            bool active = row != null;
            bool ready = existing != null && StoryMaterials.IsReady(row, existing, view.assets.Contains);
            string position = existing == null ? "新增" : $"{index + 1}/{total}";
            heading.text = active ? $"{position} · {StoryMaterials.KindName(kind)} · {(ready ? "成品已绑定" : "待绑定成品")}" : "请先选择剧情节点";
            previous.interactable = active && (index > 0 || existing == null && total > 0);
            next.interactable = active && existing != null && index + 1 < total;
            newBackground.interactable = active;
            newMusic.interactable = active;
            newSound.interactable = active;
            key.interactable = active;
            brief.interactable = active;
            temporary.interactable = active;
            final.interactable = active;
            import.interactable = active;
            apply.interactable = active;
            saveDraft.interactable = view.HasActiveChapter;
            nextPending.interactable = view.HasPendingMaterials;
            delay.gameObject.SetActive(kind != StoryMaterialKind.Music);
            delayLabel.gameObject.SetActive(kind != StoryMaterialKind.Music);
            fade.gameObject.SetActive(kind == StoryMaterialKind.Background);
            fadeLabel.gameObject.SetActive(kind == StoryMaterialKind.Background);
        }

        private void StartCue(StoryMaterialKind type)
        {
            existing = null;
            index = row?.Materials.Count ?? 0;
            kind = type;
            if (type == StoryMaterialKind.Music && row != null)
            {
                int found = row.Materials.FindIndex(cue => cue.Kind == type);
                if (found >= 0)
                {
                    SetRow(row, found);
                    return;
                }
            }
            LoadFields();
        }

        private void LoadFields()
        {
            key.SetTextWithoutNotify(existing?.Key ?? "");
            brief.SetTextWithoutNotify(existing?.Brief ?? "");
            string temp = existing?.Temporary ?? "";
            string complete = existing?.Final ?? "";
            if (kind == StoryMaterialKind.Music)
            {
                temp = StoryBgm.ResourceName(existing == null ? row?[StoryField.BGM] : temp);
                complete = StoryBgm.ResourceName(complete);
            }
            temporary.SetTextWithoutNotify(temp);
            final.SetTextWithoutNotify(complete);
            delay.SetTextWithoutNotify(StoryMaterials.Seconds(existing?.Delay ?? 0));
            fade.SetTextWithoutNotify(StoryMaterials.Seconds(existing?.Fade ?? (kind == StoryMaterialKind.Background ? 1 : 0)));
            RefreshStatus();
        }

        private void Pick(TMP_InputField target)
        {
            if (row != null) view.PickMaterialAsset(target, kind);
        }

        private void Apply()
        {
            if (row == null) return;
            if (!StoryMaterials.TrySeconds(delay.text, out double wait) || !StoryMaterials.TrySeconds(fade.text, out double transition))
            {
                view.SetStatus("请用数字填写延迟和淡入时间。");
                return;
            }
            string temporaryName = temporary.text.Trim();
            string finalName = final.text.Trim();
            if (finalName.Length > 0 && !view.assets.Contains(kind, finalName) ||
                finalName.Length == 0 && temporaryName.Length > 0 && !view.assets.Contains(kind, temporaryName))
            {
                view.SetStatus("请先导入或刷新素材，再从对应类别的列表中选择。");
                return;
            }
            if (!StoryMaterials.Apply(row, existing, kind, key.text, brief.text, temporaryName, finalName, wait, transition, out string error))
            {
                view.SetStatus(error);
                return;
            }
            SetRow(row, index);
            view.MaterialsChanged();
            view.SetStatus(existing.Final.Length == 0 ? "已保存资源占位。" : $"已绑定成品 {existing.Final}，原触发参数保留。");
        }

#if UNITY_EDITOR
        private void Import()
        {
            string formats = kind == StoryMaterialKind.Background ? "png,jpg,jpeg" : "wav,ogg,mp3,aif,aiff";
            string file = UnityEditor.EditorUtility.OpenFilePanelWithFilters("导入一份成品素材", "", new[] { "素材", formats });
            if (string.IsNullOrEmpty(file)) return;
            try
            {
                string name = StoryAssetCatalog.ImportFile(kind, file, StoryAssetCatalog.Read());
                view.RefreshLocalAssetCatalog();
                final.SetTextWithoutNotify(name);
                view.SetStatus($"已导入 {name}。点击「保存占位」将它绑定到本节点。");
            }
            catch (Exception error) { view.SetStatus(error.Message); }
        }
#endif
    }
}
