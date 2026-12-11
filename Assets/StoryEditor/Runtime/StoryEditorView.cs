using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Scripting;
using UnityEngine.UI;
using VNovelizer.Core;

namespace VNStoryEditor
{
    public sealed class StoryEditorView : MonoBehaviour
    {
        [Serializable]
        private sealed class BrowserFile
        {
            public string name;
            public string data;
        }

        public Canvas canvas;
        public GameObject editor;
        public Button returnButton;
        public Button open;
        public Button newStory;
        public Button addNode;
        public Button deleteNode;
        public Button nodeKindButton;
        public TMP_InputField nodeLevel;
        public CanvasGroup authoringWorkspace;
        public GameObject authoringDialog;
        public TMP_Text authoringTitle;
        public TMP_Text authoringMessage;
        public TMP_InputField storyName;
        public Button confirmAuthoring;
        public Button cancelAuthoring;
        public Button export;
        public Button preview;
        public Button previousChapter;
        public Button nextChapter;
        public TMP_Text chapterLabel;
        public TMP_Text rowLabel;
        public TMP_Text status;
        public TMP_InputField findLine;
        public TMP_InputField previewTags;
        public StoryGraphView graph;
        public Button findNode;
        public Button findBranch;
        public GameObject sceneFields;
        public GameObject routingFields;
        public Button sceneTab;
        public Button routingTab;
        public Button materialsTab;
        public Button exportMaterials;
        public StoryMaterialPanel materialsPanel;
        public TMP_InputField choiceText;
        public TMP_InputField choiceChapter;
        public TMP_InputField choiceId;
        public Button previousChoice;
        public Button nextChoice;
        public Button applyChoice;
        public Button newChoice;
        public TMP_Text choiceStatus;
        public GameObject assetPopup;
        public Button closeAssets;
        public Transform assetList;
        public Button listButton;
        public TMP_Text assetLabel;
        public TMP_InputField findAsset;
        public TMP_InputField[] fields;
        public TextAsset speakerMap;
        public Font uiFont;
        public StoryAssetCatalog assets;
        public Button[] presets;
        public TMP_Text presetName;
        public TMP_Text[] parameterLabels;
        public TMP_InputField[] parameters;
        public Button addSerial;
        public Button addParallel;

        private static StoryEditorView current;
        private readonly List<StoryDocument> documents = new List<StoryDocument>();
        private IReadOnlyDictionary<string, string> speakers;
        private int chapterIndex;
        private int selectedIndex;
        private StoryCommand selectedCommand;
        private Picker picker;
        private const int ResourcePageSize = 60;
        private int resourcePage;
        private TMP_InputField assetTarget;
        private Func<StoryAssetCatalog, string[]> assetOptions;
        private StoryRemoteAssetManifest remoteManifest;
        private StoryRemoteAssets remoteAssets;
        private StoryRemoteCatalogSource remoteCatalog;
        private StoryRemoteCatalogSource fetchingCatalog;
        private string remoteLoadError;
        private bool preparingPreview;
        private int choiceIndex;
        private StoryBranchConditions.Mode conditionMode;
        private string[] conditionTags = Array.Empty<string>();
        private string lastSearch = "";
        private bool graphNeedsRefresh;
        private Action authoringAction;
        private bool editingBgm;
        private bool? bgmLoop;

        private StoryDocument Chapter => documents.Count == 0 ? null : documents[chapterIndex];
        private StoryRow Row => Chapter != null && selectedIndex >= 0 && selectedIndex < Chapter.Rows.Count
            ? Chapter.Rows[selectedIndex] : null;
        internal bool HasActiveChapter => Chapter != null;
        internal bool HasPendingMaterials => PendingMaterials().Any();

        private enum Inspector { Scene, Routing, Materials }
        private enum Picker { Assets, Commands, NodeKinds, NodeInsertion, ConditionTags, ConditionModes, BgmTracks, BgmLoop, MusicGallery }

        private void Awake()
        {
            if (current != null && current != this)
            {
                Destroy(gameObject);
                return;
            }
            current = this;
            DontDestroyOnLoad(gameObject);
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(uiFont);
            font.isMultiAtlasTexturesEnabled = true;
            foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
            {
                label.font = font;
                if (label.transform.parent != null && label.transform.parent.TryGetComponent(out Button _))
                {
                    RectTransform caption = label.rectTransform;
                    caption.offsetMin = new Vector2(caption.offsetMin.x, 1);
                    caption.offsetMax = new Vector2(caption.offsetMax.x, -1);
                }
            }
            rowLabel.overflowMode = TextOverflowModes.Overflow;
            using (var stream = new MemoryStream(speakerMap.bytes, false))
                speakers = StoryExcel.ReadSpeakerMap(stream);
#if UNITY_EDITOR
            assets.ReadProjectMusic();
#endif
            assets.ReadMusicGallery();

            open.onClick.AddListener(OpenFile);
            TMP_Text openLabel = open.GetComponentInChildren<TMP_Text>();
            if (openLabel != null) openLabel.text = "导入剧本 / 清单";
            newStory.onClick.AddListener(OpenNewStory);
            addNode.onClick.AddListener(AddNode);
            deleteNode.onClick.AddListener(OpenDeleteNode);
            nodeKindButton.onClick.AddListener(() =>
            {
                if (Row == null) return;
                picker = Picker.NodeKinds;
                OpenPicker("节点类型", "搜索节点类型");
            });
            nodeLevel.onEndEdit.AddListener(ChangeNodeLevel);
            confirmAuthoring.onClick.AddListener(ConfirmAuthoring);
            cancelAuthoring.onClick.AddListener(CloseAuthoringDialog);
            storyName.onSubmit.AddListener(_ => ConfirmAuthoring());
            export.onClick.AddListener(Export);
            preview.onClick.AddListener(Preview);
            returnButton.onClick.AddListener(EndPreview);
            previousChapter.onClick.AddListener(() => SelectChapter(chapterIndex - 1));
            nextChapter.onClick.AddListener(() => SelectChapter(chapterIndex + 1));
            graph.Initialize(font, index => SelectRow(index), FollowLink,
                row => row.Materials.Count(cue => !StoryMaterials.IsReady(row, cue, assets.Contains)), ReorderNode, SetStatus);
            TMP_Text graphHelp = graph.transform.parent.Find("操作说明")?.GetComponent<TMP_Text>();
            if (graphHelp != null) graphHelp.text = "拖节点移位置 · Shift 拖动排序";
            findLine.onSubmit.AddListener(_ => SearchGraph());
            findNode.onClick.AddListener(SearchGraph);
            findBranch.onClick.AddListener(FindBranch);
            sceneTab.onClick.AddListener(() => ShowInspector(Inspector.Scene));
            routingTab.onClick.AddListener(() => ShowInspector(Inspector.Routing));
            materialsTab.onClick.AddListener(() => ShowInspector(Inspector.Materials));
            exportMaterials.onClick.AddListener(ExportMaterialRequests);
            materialsPanel.Initialize(this);
            previousChoice.onClick.AddListener(() => SelectChoice(choiceIndex - 1));
            nextChoice.onClick.AddListener(() => SelectChoice(choiceIndex + 1));
            newChoice.onClick.AddListener(OpenNewChoice);
            applyChoice.onClick.AddListener(ApplyChoice);
            choiceChapter.onSelect.AddListener(_ => OpenConditionTags());
            choiceId.onSelect.AddListener(_ =>
            {
                if (Row == null || !StoryFlow.IsCondition(Row)) return;
                picker = Picker.ConditionModes;
                OpenPicker("匹配方式", "搜索匹配方式");
            });
            closeAssets.onClick.AddListener(() => assetPopup.SetActive(false));
            findAsset.onValueChanged.AddListener(_ =>
            {
                resourcePage = 0;
                FillPicker();
            });

            for (int i = 0; i < fields.Length; i++)
            {
                StoryField field = (StoryField)i;
                fields[i].onValueChanged.AddListener(value =>
                {
                    if (Row == null) return;
                    if (field == StoryField.BGM)
                    {
                        StoryMaterials.WriteMusicPlayback(Row, value);
                        if (editingBgm) LoadBgmParameters();
                    }
                    else Row[field] = value;
                });
                if (field == StoryField.Text || field == StoryField.Speaker || field == StoryField.Command || field == StoryField.Note || field == StoryField.BGM)
                    fields[i].onEndEdit.AddListener(_ => graphNeedsRefresh = true);
                if (field == StoryField.Command)
                    fields[i].onSelect.AddListener(_ => OpenCommandPicker());
            }
            BindAssetField(StoryField.HeadProfile, "头像", catalog => catalog.heads);
            BindAssetField(StoryField.CharLeft, "立绘", catalog => catalog.portraits);
            BindAssetField(StoryField.CharMid, "立绘", catalog => catalog.portraits);
            BindAssetField(StoryField.CharRight, "立绘", catalog => catalog.portraits);
            BindAssetField(StoryField.Background, "背景", catalog => catalog.ResourcesFor(StoryMaterialKind.Background), true);
            fields[(int)StoryField.BGM].onSelect.AddListener(_ => OpenBgmEditor());
            BindAssetField(StoryField.Voice, "语音", catalog => catalog.voice);

            // Reuse the existing prefab controls so the scene and prefab need no migration.
            Button commandButton = presets[0];
            commandButton.GetComponentInChildren<TMP_Text>().text = "命令";
            commandButton.onClick.AddListener(OpenCommandPicker);
            Button tagButton = presets[1];
            RectTransform tagRect = (RectTransform)tagButton.transform;
            tagRect.sizeDelta = new Vector2(249, tagRect.sizeDelta.y);
            tagButton.onClick.AddListener(OpenRecordedTagEditor);
            for (int i = 2; i < presets.Length; i++)
                presets[i].gameObject.SetActive(false);
            for (int i = 0; i < parameters.Length; i++)
            {
                int index = i;
                parameters[i].onSelect.AddListener(_ => PickCommandAsset(index));
            }
            addSerial.onClick.AddListener(() => ApplyInspectorAction(false));
            addParallel.onClick.AddListener(() => ApplyInspectorAction(true));
            returnButton.gameObject.SetActive(false);
            SelectCommand(null);
            SelectChapter(0);
            assetPopup.SetActive(false);
            ShowInspector(Inspector.Scene);
            try
            {
                var source = StoryRemoteCatalogSource.FromLaunchUrl(Application.absoluteURL);
                if (source != null) UseRemoteCatalog(source);
            }
            catch (Exception error) { ShowError(error); }
#if !UNITY_EDITOR
            StartCoroutine(RefreshAddressableMusic());
#endif
        }

        private void LateUpdate()
        {
            if (!graphNeedsRefresh || !editor.activeSelf || Input.GetMouseButton(0) || Input.touchCount > 0) return;
            graphNeedsRefresh = false;
            graph.Draw(Chapter, selectedIndex, false);
            RefreshNodeKind();
            RefreshRecordedTag();
            if (!routingFields.activeSelf) SelectChoice(choiceIndex);
            materialsPanel.RefreshStatus();
        }

        private void OpenFile()
        {
            try { StoryFileBrowser.Open(this, Import); }
            catch (Exception error) { ShowError(error); }
        }

        private void OpenNewStory()
        {
            ((TMP_Text)storyName.placeholder).text = "输入剧本名称";
            storyName.SetTextWithoutNotify(string.Empty);
            OpenAuthoringDialog("新建剧本", "输入剧本名称，将创建第一个节点。", "创建", CreateStory, showName: true);
            storyName.ActivateInputField();
        }

        private void OpenRecordedTagEditor()
        {
            StoryRow eventNode = Row;
            if (eventNode == null) return;
            string tag = StoryBranchConditions.RecordedTag(eventNode);
            bool newTag = tag.Length == 0;
            ((TMP_Text)storyName.placeholder).text = "例如 拿到钥匙";
            storyName.SetTextWithoutNotify(tag);
            OpenAuthoringDialog(newTag ? "新建剧情标签" : "编辑剧情标签", newTag
                ? "玩家经过此节点时会记录这个标签，之后可用于条件分支。"
                : "玩家经过此节点时会记录标签。清空后保存可取消记录。",
                newTag ? "创建并记录" : "保存", SaveTag, showName: true);
            storyName.ActivateInputField();

            void SaveTag()
            {
                if (Row != eventNode)
                {
                    CloseAuthoringDialog();
                    return;
                }
                if (newTag && string.IsNullOrWhiteSpace(storyName.text))
                {
                    authoringMessage.text = "请输入标签名称。";
                    return;
                }
                if (!StoryBranchConditions.TryWriteRecordedTag(eventNode, storyName.text, out string savedTag, out string error))
                {
                    authoringMessage.text = error;
                    return;
                }
                CloseAuthoringDialog();
                fields[(int)StoryField.Note].SetTextWithoutNotify(eventNode[StoryField.Note]);
                RefreshRecordedTag();
                SetStatus(savedTag.Length > 0 ? $"节点 {eventNode[StoryField.ID]} 将记录标签「{savedTag}」。" : "已取消此节点的剧情标签。");
            }
        }

        private void RefreshRecordedTag()
        {
            Button button = presets[1];
            string tag = Row == null ? "" : StoryBranchConditions.RecordedTag(Row);
            button.interactable = Row != null;
            button.GetComponentInChildren<TMP_Text>().text = tag.Length == 0 ? "剧情标签" : $"剧情标签 · {tag}";
        }

        private void AddNode()
        {
            if (Chapter == null) return;
            StoryFlow.NodeKind kind = Row == null ? StoryFlow.NodeKind.Dialogue : StoryFlow.ReadNodeKind(Row);
            if (kind == StoryFlow.NodeKind.Condition || kind == StoryFlow.NodeKind.Choice)
            {
                picker = Picker.NodeInsertion;
                OpenPicker("新增节点", "搜索新增方式");
                return;
            }
            InsertNode(false);
        }

        private void InsertNode(bool branchEntry)
        {
            int index = Chapter.InsertNodeAfter(Row == null ? -1 : selectedIndex, branchEntry);
            if (index < 0)
            {
                SetStatus("当前层级已达上限，请调整层级后再新增节点。");
                return;
            }
            ShowInspector(Inspector.Scene);
            RefreshAfterNodeChange(index);
            fields[(int)StoryField.Text].ActivateInputField();
            string kind = branchEntry ? "分支入口" : "节点";
            SetStatus($"已新增{kind} {Row[StoryField.ID]}（层级 {Chapter.LevelAt(index)}）。");
        }

        private void OpenDeleteNode()
        {
            if (Row == null || ReportNodeReference()) return;
            string id = Row[StoryField.ID];
            string node = string.IsNullOrEmpty(id) ? $"第 {selectedIndex + 1} 行" : $"节点 {id}";
            string message = $"将删除{node}的台词、演出及该节点的素材占位。";
            if (StoryFlow.TryLevel(Row, out int level) && (level > 0 || StoryBranchSequence.OwnsBranches(Row[StoryField.Note])))
                message += " 此操作可能改变分支的执行顺序。";
            StoryRow expected = Row;
            OpenAuthoringDialog("删除节点", message, "删除", () => DeleteSelectedNode(expected));
        }

        private bool ReportNodeReference()
        {
            string id = Row[StoryField.ID].Trim();
            foreach (StoryDocument document in documents)
            {
                for (int i = 0; i < document.Rows.Count; i++)
                {
                    StoryRow source = document.Rows[i];
                    if (source == Row || !StoryFlow.ReferencesNode(document, source, Chapter, id)) continue;
                    SetStatus($"《{document.ChapterName}》第 {i + 1} 行仍引用节点 {id}。请先修改该处，再删除。");
                    return true;
                }
            }
            return false;
        }

        private void OpenAuthoringDialog(string title, string message, string action, Action onConfirm, bool showName = false)
        {
            authoringAction = onConfirm;
            assetPopup.SetActive(false);
            authoringTitle.text = title;
            authoringMessage.text = message;
            storyName.gameObject.SetActive(showName);
            confirmAuthoring.GetComponentInChildren<TMP_Text>().text = action;
            authoringWorkspace.interactable = false;
            authoringDialog.SetActive(true);
        }

        private void CloseAuthoringDialog()
        {
            authoringAction = null;
            authoringDialog.SetActive(false);
            authoringWorkspace.interactable = true;
        }

        private void ConfirmAuthoring()
        {
            if (authoringDialog.activeSelf) authoringAction?.Invoke();
        }

        private void CreateStory()
        {
            string name = storyName.text.Trim();
            if (name.Length == 0 || name.EndsWith(".", StringComparison.Ordinal) ||
                name.Any(char.IsControl) || name.IndexOfAny("<>:\"/\\|?*,();&".ToCharArray()) >= 0)
            {
                authoringMessage.text = "请输入有效的剧本名。名称应能用于文件名和跨章跳转。";
                return;
            }
            if (documents.Any(document => string.Equals(document.ChapterName, name, StringComparison.OrdinalIgnoreCase)))
            {
                authoringMessage.text = "这个剧本已经打开，请使用其他名称。";
                return;
            }

            var document = new StoryDocument(name, name);
            document.InsertNodeAfter(-1);
            documents.Add(document);
            CloseAuthoringDialog();
            ShowInspector(Inspector.Scene);
            SelectChapter(documents.Count - 1);
            fields[(int)StoryField.Text].ActivateInputField();
            SetStatus($"已新建《{name}》。");
        }

        private void DeleteSelectedNode(StoryRow expected)
        {
            CloseAuthoringDialog();
            if (Row == null || Row != expected || ReportNodeReference()) return;
            string id = Row[StoryField.ID];
            Chapter.RemoveNode(selectedIndex);
            RefreshAfterNodeChange(Math.Min(selectedIndex, Chapter.Rows.Count - 1));
            SetStatus(string.IsNullOrEmpty(id) ? "已删除节点。" : $"已删除节点 {id}。");
        }

        private void RefreshAfterNodeChange(int index)
        {
            graphNeedsRefresh = false;
            SelectRow(index);
            graph.Draw(Chapter, index, false);
            graph.Focus(index);
        }

        private void ReorderNode(int source, int target, bool after)
        {
            if (Chapter == null) return;
            if (Chapter.TryMoveNode(source, target, after, out int index, out string message))
                RefreshAfterNodeChange(index);
            SetStatus(message ?? "节点顺序没有变化。");
        }

        private void ChangeNodeKind(StoryFlow.NodeKind kind)
        {
            if (Row == null) return;
            assetPopup.SetActive(false);
            if (StoryFlow.ReadNodeKind(Row) == kind)
            {
                ShowNodeInspector(kind);
                return;
            }
            if (!StoryFlow.TryChangeNodeKind(Row, kind, out var change, out string error, Chapter.LevelAt(selectedIndex)))
            {
                SetStatus(error);
                return;
            }

            StoryRow expected = Row;
            var removed = new List<string>();
            if (change.RemoveText) removed.Add("当前台词");
            if (change.RemovedCommands.Count > 0) removed.Add("旧的选项或跳转命令");
            if (removed.Count == 0)
                ApplyNodeKind();
            else
                OpenAuthoringDialog("更改节点类型", $"改为「{StoryFlow.NodeKindLabel(kind)}」会移除{string.Join("和", removed)}。", "更改", ApplyNodeKind);

            void ApplyNodeKind()
            {
                CloseAuthoringDialog();
                if (Row != expected) return;
                change.Apply(Row);
                RefreshAfterNodeChange(selectedIndex);
                ShowNodeInspector(kind);
                string message = kind == StoryFlow.NodeKind.Condition
                    ? "已改为条件分支。在「选项与分支」中配置各分支入口。"
                    : $"已改为「{StoryFlow.NodeKindLabel(kind)}」节点。";
                SetStatus(message);
            }
        }

        private void ShowNodeInspector(StoryFlow.NodeKind kind)
        {
            bool usesRouting = kind == StoryFlow.NodeKind.Choice || kind == StoryFlow.NodeKind.Jump || kind == StoryFlow.NodeKind.Condition;
            ShowInspector(usesRouting ? Inspector.Routing : Inspector.Scene);
            if (usesRouting) SelectChoice(0);
        }

        private void ChangeNodeLevel(string input)
        {
            if (Row == null) return;
            string level = input.Trim();
            if (level.Length > 0 && !int.TryParse(level, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                SetStatus("层级请输入非负整数。");
                RefreshNodeKind();
                return;
            }
            if (level.Length == 0 && StoryFlow.IsCondition(Row)) level = "0";
            bool hasLevel = StoryFlow.TryLevel(Row, out int oldLevel);
            if (level == (hasLevel ? oldLevel.ToString(CultureInfo.InvariantCulture) : "")) return;
            StoryFlow.WriteLevel(Row, level.Length > 0 ? level : null);
            fields[(int)StoryField.Note].SetTextWithoutNotify(Row[StoryField.Note]);
            RefreshNodeKind();
            graph.Draw(Chapter, selectedIndex, false);
        }

        private void RefreshNodeKind()
        {
            nodeKindButton.interactable = Row != null;
            nodeKindButton.GetComponentInChildren<TMP_Text>().text = Row == null ? "节点类型" :
                $"类型 · {StoryFlow.NodeKindLabel(StoryFlow.ReadNodeKind(Row))}";
            nodeLevel.interactable = Row != null;
            if (!nodeLevel.isFocused)
                nodeLevel.SetTextWithoutNotify(Row != null && StoryFlow.TryLevel(Row, out int level)
                    ? level.ToString(CultureInfo.InvariantCulture) : "");
        }

        [Preserve]
        public void ReceiveFile(string payload)
        {
            try
            {
                BrowserFile file = JsonUtility.FromJson<BrowserFile>(payload);
                Import(file.name, Convert.FromBase64String(file.data));
            }
            catch (Exception error) { ShowError(error); }
        }

        [Preserve]
        public void ReceiveFileError(string message) => status.text = message;

        private void Import(string fileName, byte[] bytes)
        {
            IReadOnlyList<StoryDocument> imported;
            string extension = Path.GetExtension(fileName);
            if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase))
            {
                string json = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                if (json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                {
                    JObject data = JObject.Parse(json);
                    if ((string)data["schema"] == StoryRemoteCatalogSource.Schema)
                        UseRemoteCatalog(new StoryRemoteCatalogSource((string)data["projectId"], (string)data["catalogUrl"]));
                    else
                    {
                        var manifest = StoryRemoteAssetManifest.Parse(data);
                        CheckRemoteProject(manifest.ProjectId);
                        remoteCatalog = null;
                        materialsPanel.SetRemoteRefresh(false);
                        LoadRemoteManifest(manifest);
                    }
                    return;
                }
                imported = new[] { StoryJson.Import(json, fileName, speakers) };
            }
            else if (string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                using (var stream = new MemoryStream(bytes, false))
                    imported = StoryExcel.Import(stream, fileName);
            }
            else
                throw new InvalidDataException("请选择 .json 或 .xlsx 剧本。");

            if (imported.Any(document => documents.Any(opened => opened.ChapterName == document.ChapterName)))
                throw new InvalidDataException("同名章节已经打开。请先导出当前草稿，再刷新或重新打开编辑器。");

            int first = documents.Count;
            documents.AddRange(imported);
            SelectChapter(first);
            status.text = $"已打开 {imported.Count} 章，共 {imported.Sum(document => document.Rows.Count)} 行。";
        }

        private void CheckRemoteProject(string projectId)
        {
            if (preparingPreview || !editor.activeSelf)
                throw new InvalidOperationException("正在准备试玩，请稍后再加载素材清单。");
            string activeProject = remoteCatalog?.ProjectId ?? remoteManifest?.ProjectId;
            if (activeProject != null && documents.Count > 0 && activeProject != projectId)
                throw new InvalidOperationException("当前会话已有另一项目的剧本。请保存草稿并重新打开编辑器，再加载新项目的素材库。");
        }

        private void UseRemoteCatalog(StoryRemoteCatalogSource source)
        {
            CheckRemoteProject(source.ProjectId);
            if (remoteManifest != null && remoteManifest.ProjectId != source.ProjectId)
            {
                remoteAssets?.Dispose();
                remoteAssets = null;
                remoteManifest = null;
                assets.UseRemoteManifest(null);
                if (assetPopup.activeSelf) FillPicker();
                materialsPanel.RefreshStatus();
            }
            remoteCatalog = source;
            materialsPanel.SetRemoteRefresh(true);
            RefreshRemoteCatalog(true);
        }

        private void RefreshRemoteCatalog(bool showStatus)
        {
            if (remoteCatalog == null || fetchingCatalog == remoteCatalog || preparingPreview || !editor.activeSelf) return;
            if (showStatus) SetStatus("正在读取 COS 素材库…");
            fetchingCatalog = remoteCatalog;
            StartCoroutine(FetchRemoteCatalog(remoteCatalog, showStatus));
        }

        private IEnumerator FetchRemoteCatalog(StoryRemoteCatalogSource source, bool showStatus)
        {
            using (var request = UnityWebRequest.Get(source.CatalogUrl))
            {
                request.timeout = 15;
                yield return request.SendWebRequest();
                if (fetchingCatalog == source) fetchingCatalog = null;
                if (remoteCatalog != source || preparingPreview || !editor.activeSelf) yield break;
                try
                {
                    if (request.responseCode == 409)
                        throw new InvalidDataException((string)JObject.Parse(request.downloadHandler.text)["error"]);
                    if (request.result != UnityWebRequest.Result.Success)
                        throw new IOException(request.error);
                    var manifest = StoryRemoteAssetManifest.Parse(request.downloadHandler.text);
                    if (manifest.ProjectId != source.ProjectId)
                        throw new InvalidDataException("目录返回了其他项目的素材。");
                    if (!manifest.Matches(remoteManifest)) LoadRemoteManifest(manifest);
                    if (showStatus) SetStatus($"COS 素材库已刷新，共 {manifest.Assets.Count} 项。");
                }
                catch (Exception error)
                {
                    SetStatus($"COS 素材库刷新失败 · {error.Message}。可在资源协作中重试。");
                }
            }
        }

        private void LoadRemoteManifest(StoryRemoteAssetManifest manifest)
        {
            var provider = new StoryRemoteAssets(manifest, message =>
            {
                remoteLoadError = message;
                SetStatus(message);
                Debug.LogWarning(message);
            });
            remoteAssets?.Dispose();
            remoteManifest = manifest;
            remoteAssets = provider;
            assets.UseRemoteManifest(manifest);
            if (assetPopup.activeSelf) FillPicker();
            graph.Draw(Chapter, selectedIndex, false);
            materialsPanel.RefreshStatus();
            SetStatus($"已加载项目「{manifest.ProjectId}」的远程素材清单，共 {manifest.Assets.Count} 项。");
        }

        private void Export()
        {
            if (Chapter == null || Chapter.Rows.Count == 0) return;
            var pending = PendingMaterials().Where(location => location.Chapter == Chapter).ToArray();
            if (pending.Length > 0)
            {
                ShowMaterialLocation(pending[0]);
                SetStatus($"本章还有 {pending.Length} 个占位未完成。可在资源协作中保存草稿 Excel。");
                return;
            }
            SaveChapter(false);
        }

        internal void ExportDraft() => SaveChapter(true);

        private void SaveChapter(bool draft)
        {
            if (Chapter == null) return;
            try
            {
                using (var stream = new MemoryStream())
                {
                    StoryExcel.Export(Chapter, stream, draft);
                    string name = draft && Chapter.Rows.Any(row => row.Materials.Count > 0) ? Chapter.ChapterName + "_草稿" : Chapter.ChapterName;
                    if (StoryFileBrowser.Save(name, stream.ToArray()))
                    {
                        int duplicateIds = Chapter.Rows.GroupBy(row => row[StoryField.ID].Trim())
                            .Count(group => group.Key.Length > 0 && group.Count() > 1);
                        status.text = duplicateIds > 0
                            ? $"已导出 {name}.xlsx。表中有 {duplicateIds} 个重复 ID。"
                            : $"已导出 {name}.xlsx";
                    }
                }
            }
            catch (Exception error) { ShowError(error); }
        }

        private void ExportMaterialRequests()
        {
            try
            {
                using (var stream = new MemoryStream())
                {
                    int count = StoryExcel.ExportMaterialRequests(documents, stream, assets.Contains);
                    if (count == 0)
                        SetStatus("已打开的章节没有待交接素材。");
                    else if (StoryFileBrowser.Save("剧情素材需求", stream.ToArray()))
                        SetStatus($"已导出素材需求，共 {count} 项。复用节点列在同一项中。");
                }
            }
            catch (Exception error) { ShowError(error); }
        }

        private IEnumerable<(StoryDocument Chapter, int Row, int Cue)> PendingMaterials() => StoryMaterials.All(documents)
            .Where(location =>
            {
                StoryRow row = location.Chapter.Rows[location.Row];
                return !StoryMaterials.IsReady(row, row.Materials[location.Cue], assets.Contains);
            });

        internal void FindPendingMaterial()
        {
            var list = PendingMaterials().ToList();
            if (list.Count == 0) return;
            int current = list.FindIndex(location => location.Chapter == Chapter && location.Row == selectedIndex &&
                location.Cue == materialsPanel.SelectedCue);
            int next = (current + 1) % list.Count;
            ShowMaterialLocation(list[next]);
            SetStatus($"待完成素材 {next + 1}/{list.Count}");
        }

        private void ShowMaterialLocation((StoryDocument Chapter, int Row, int Cue) location)
        {
            if (Chapter != location.Chapter) SelectChapter(documents.IndexOf(location.Chapter));
            SelectRow(location.Row);
            graph.Focus(location.Row);
            ShowInspector(Inspector.Materials);
            materialsPanel.SetRow(Row, location.Cue);
        }

        internal void MaterialsChanged()
        {
            fields[(int)StoryField.Command].SetTextWithoutNotify(Row[StoryField.Command]);
            fields[(int)StoryField.BGM].SetTextWithoutNotify(Row[StoryField.BGM]);
            if (editingBgm) LoadBgmParameters();
            graph.Draw(Chapter, selectedIndex, false);
            materialsPanel.RefreshStatus();
        }

        internal void SetStatus(string message) => status.text = message;

        internal void RefreshAssetCatalog()
        {
            if (remoteCatalog != null)
            {
                RefreshRemoteCatalog(true);
                return;
            }
#if UNITY_EDITOR
            RefreshLocalAssetCatalog();
#endif
        }

#if UNITY_EDITOR
        internal void RefreshLocalAssetCatalog()
        {
            UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
            assets = StoryAssetCatalog.Read();
            assets.UseRemoteManifest(remoteManifest);
            assets.ReadMusicGallery();
            if (assetPopup.activeSelf && picker == Picker.Assets) FillPicker();
            graph.Draw(Chapter, selectedIndex, false);
            materialsPanel.RefreshStatus();
            SetStatus($"资源目录已刷新 · 背景 {assets.backgrounds.Length} / BGM {assets.music.Length} / 音效 {assets.sfx.Length}");
        }
#endif

        private IEnumerator RefreshAddressableMusic()
        {
            var handle = Addressables.InitializeAsync(false);
            try
            {
                yield return handle;
                if (handle.Status != AsyncOperationStatus.Succeeded) yield break;
                assets.AddMusicAddresses(Addressables.ResourceLocators.SelectMany(locator => locator.Keys).OfType<string>());
                if (assetPopup.activeSelf && picker == Picker.BgmTracks) FillPicker();
                materialsPanel.RefreshStatus();
            }
            finally
            {
                if (handle.IsValid()) Addressables.Release(handle);
            }
        }

        private void Preview()
        {
            if (Row == null || preparingPreview) return;
            string id = Row[StoryField.ID].Trim();
            if (id.Length == 0 || Chapter.Rows.Count(row => row[StoryField.ID].Trim() == id) != 1)
            {
                status.text = "请从 ID 唯一的台词开始试玩。";
                return;
            }
            remoteLoadError = null;
            if (remoteAssets != null)
            {
                StartCoroutine(PreparePreview(Chapter, selectedIndex, id, previewTags.text));
                return;
            }
            BeginPreview(Chapter, id, previewTags.text);
        }

        private System.Collections.IEnumerator PreparePreview(StoryDocument chapter, int index, string id, string tags)
        {
            preparingPreview = true;
            preview.interactable = false;
            SetStatus("正在预载试玩所需的远程素材…");
            string error = null;
            try { yield return remoteAssets.Prepare(chapter, index, result => error = result); }
            finally
            {
                preparingPreview = false;
                preview.interactable = Row != null;
            }
            if (error != null) SetStatus(remoteLoadError ?? error);
            else if (Chapter == chapter && Row != null && Row[StoryField.ID].Trim() == id) BeginPreview(chapter, id, tags);
            else SetStatus("远程素材已预载。可从当前节点重新开始试玩。");
        }

        private void BeginPreview(StoryDocument chapter, string id, string tags)
        {
            try
            {
                editor.SetActive(false);
                returnButton.gameObject.SetActive(true);
                canvas.sortingOrder = 1000;
                ResourcesManager.GetInstance().PreviewResourceProvider = remoteAssets;
                StoryPreview.Start(documents, chapter, id, tags);
            }
            catch (Exception error)
            {
                if (ScriptParser.PreviewSource != null)
                    VNManager.GetInstance().StopStoryEditorPreview();
                ClearPreviewResourceProvider();
                RestoreEditor();
                ShowError(error);
            }
        }

        private void EndPreview()
        {
            try { StoryPreview.Stop(); }
            finally
            {
                ClearPreviewResourceProvider();
                remoteAssets?.CancelDownloads();
                RestoreEditor();
                if (remoteLoadError != null) SetStatus(remoteLoadError);
            }
        }

        private void ClearPreviewResourceProvider()
        {
            var manager = ResourcesManager.GetInstance();
            if (ReferenceEquals(manager.PreviewResourceProvider, remoteAssets)) manager.PreviewResourceProvider = null;
        }

        private void OnDestroy()
        {
            if (current != this) return;
            if (remoteAssets != null)
            {
                ClearPreviewResourceProvider();
                remoteAssets.Dispose();
            }
            current = null;
        }

        private void RestoreEditor()
        {
            returnButton.gameObject.SetActive(false);
            editor.SetActive(true);
            canvas.sortingOrder = 0;
        }

        private void SelectChapter(int index)
        {
            chapterIndex = Mathf.Clamp(index, 0, Math.Max(0, documents.Count - 1));
            chapterLabel.text = Chapter == null ? "剧本" : $"{Chapter.ChapterName}  ·  {chapterIndex + 1}/{documents.Count}";
            previousChapter.interactable = chapterIndex > 0;
            nextChapter.interactable = chapterIndex + 1 < documents.Count;
            findLine.SetTextWithoutNotify(string.Empty);
            lastSearch = "";
            graphNeedsRefresh = false;
            SelectRow(Chapter != null && Chapter.Rows.Count > 0 ? 0 : -1);
            graph.Draw(Chapter, selectedIndex, true);
        }

        private void SelectRow(int index)
        {
            selectedIndex = index;
            addNode.interactable = Chapter != null;
            deleteNode.interactable = Row != null;
            export.interactable = Chapter != null && Chapter.Rows.Count > 0;
            preview.interactable = Row != null;
            presets[0].interactable = Row != null;
            assetPopup.SetActive(false);
            rowLabel.text = Row == null ? "节点详情" : $"节点 {Row[StoryField.ID]}  /  {index + 1} 行";
            for (int field = 0; field < fields.Length; field++)
            {
                fields[field].interactable = Row != null;
                fields[field].SetTextWithoutNotify(Row?[(StoryField)field] ?? string.Empty);
            }
            RefreshNodeKind();
            RefreshRecordedTag();
            RefreshCommandButtons();
            if (editingBgm) LoadBgmParameters();
            graph.SetSelection(index);
            SelectChoice(0);
            materialsPanel.SetRow(Row);
        }

        private void SearchGraph()
        {
            if (Chapter == null) return;
            string query = findLine.text.Trim();
            if (query.Length == 0)
            {
                graph.Focus(selectedIndex);
                return;
            }
            var results = Chapter.Rows.Select((row, index) => (row, index)).Where(item =>
                item.row[StoryField.ID].Trim() == query).Select(item => item.index).ToList();
            if (results.Count == 0)
                results = Chapter.Rows.Select((row, index) => (row, index)).Where(item =>
                        item.row[StoryField.Text].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        item.row[StoryField.Speaker].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(item => item.index).ToList();
            if (results.Count == 0)
            {
                status.text = "没有找到匹配的剧情节点。";
                return;
            }

            int match = query == lastSearch ? (results.IndexOf(selectedIndex) + 1) % results.Count : 0;
            lastSearch = query;
            SelectRow(results[match]);
            graph.Focus(selectedIndex);
            status.text = $"搜索结果 {match + 1}/{results.Count}";
        }

        private void FindBranch()
        {
            int[] branches = StoryFlow.Read(Chapter).Where(link => link.Type == StoryFlow.Kind.Condition || link.Type == StoryFlow.Kind.Choice)
                .Select(link => link.Source).Distinct().ToArray();
            if (branches.Length == 0)
            {
                status.text = "本章没有可定位的选项或条件分支。";
                return;
            }
            int branch = Array.FindIndex(branches, row => row > selectedIndex);
            int index = branch < 0 ? 0 : branch;
            SelectRow(branches[index]);
            graph.Focus(selectedIndex);
            status.text = $"分支 {index + 1}/{branches.Length}";
        }

        private void FollowLink(StoryFlow.Link link, bool target)
        {
            if (link.BranchCandidate)
            {
                SelectRow(link.Source);
                SelectChoice(StoryFlow.ConditionCandidates(Chapter, selectedIndex).IndexOf(link.Target));
                ShowInspector(Inspector.Routing);
                return;
            }
            if (link.Type == StoryFlow.Kind.Choice && (!target || string.IsNullOrEmpty(link.Chapter)))
            {
                SelectRow(link.Source);
                SelectChoice(StoryFlow.ReadChoices(Row, selectedIndex).FindIndex(choice => choice.CommandIndex == link.CommandIndex));
                ShowInspector(Inspector.Routing);
                return;
            }
            if (string.IsNullOrEmpty(link.Chapter))
            {
                SelectRow(link.Source);
                graph.Focus(link.Source);
                return;
            }
            int destination = documents.FindIndex(document => document.ChapterName == link.Chapter);
            if (destination < 0)
            {
                status.text = $"请先导入目标章节《{link.Chapter}》。";
                return;
            }
            SelectChapter(destination);
            int row = Chapter.Rows.FindLastIndex(item => item[StoryField.ID].Trim() == link.ID);
            if (row >= 0)
            {
                SelectRow(row);
                graph.Focus(row);
            }
            else if (!string.IsNullOrEmpty(link.ID))
                status.text = $"《{link.Chapter}》中未找到 ID {link.ID}。";
        }

        private void ShowInspector(Inspector tab)
        {
            sceneFields.SetActive(tab == Inspector.Scene);
            routingFields.SetActive(tab == Inspector.Routing);
            materialsPanel.gameObject.SetActive(tab == Inspector.Materials);
            Color32 active = new Color32(30, 103, 124, 255);
            Color32 inactive = new Color32(38, 52, 74, 255);
            sceneTab.targetGraphic.color = tab == Inspector.Scene ? active : inactive;
            routingTab.targetGraphic.color = tab == Inspector.Routing ? active : inactive;
            materialsTab.targetGraphic.color = tab == Inspector.Materials ? active : inactive;
            if (tab == Inspector.Materials) materialsPanel.RefreshStatus();
            assetPopup.SetActive(false);
        }

        private void SelectChoice(int index)
        {
            StoryFlow.NodeKind kind = Row == null ? StoryFlow.NodeKind.Dialogue : StoryFlow.ReadNodeKind(Row);
            bool jump = kind == StoryFlow.NodeKind.Jump;
            bool condition = kind == StoryFlow.NodeKind.Condition;
            bool showOptions = !jump && !condition;
            var candidates = condition ? StoryFlow.ConditionCandidates(Chapter, selectedIndex) : null;
            bool hasCandidates = candidates != null && candidates.Count > 0;
            previousChoice.gameObject.SetActive(showOptions || hasCandidates);
            nextChoice.gameObject.SetActive(showOptions || hasCandidates);
            newChoice.gameObject.SetActive(showOptions);
            choiceText.gameObject.SetActive(showOptions || hasCandidates);
            choiceText.readOnly = condition;
            choiceId.readOnly = condition;
            RoutingLabel("选项文字", condition ? "分支入口" : "选项文字", showOptions || hasCandidates);
            choiceChapter.gameObject.SetActive(!condition || hasCandidates);
            choiceId.gameObject.SetActive(!condition || hasCandidates);
            RoutingLabel("目标章节", condition ? "标签" : "目标章节", !condition || hasCandidates);
            RoutingLabel("目标节点", condition ? "匹配方式" : "目标节点 ID", !condition || hasCandidates);
            applyChoice.gameObject.SetActive(!condition || hasCandidates);
            applyChoice.GetComponentInChildren<TMP_Text>().text = condition ? "应用条件" : jump ? "应用跳转" : "应用选项";
            ((TMP_Text)choiceChapter.placeholder).text = condition ? "点击选择，或输入标签" : "留空代表当前章节";
            ((TMP_Text)choiceId.placeholder).text = jump ? "跨章时留空可从目标章节开头播放" : "两项留空会新建分支入口";
            if (condition)
            {
                if (hasCandidates) SelectCondition(index, candidates);
                else choiceStatus.text = "请先通过「新增节点」添加分支入口";
                return;
            }
            if (jump)
            {
                StoryFlow.Link target = StoryFlow.ReadJump(Row);
                choiceStatus.text = "配置跳转目标";
                choiceChapter.SetTextWithoutNotify(target?.Chapter ?? "");
                choiceId.SetTextWithoutNotify(target?.ID ?? "");
                choiceChapter.interactable = true;
                choiceId.interactable = true;
                applyChoice.interactable = true;
                return;
            }

            List<StoryFlow.Link> choices = StoryFlow.ReadChoices(Row, selectedIndex);
            choiceIndex = Mathf.Clamp(index, 0, choices.Count);
            StoryFlow.Link choice = choiceIndex < choices.Count ? choices[choiceIndex] : null;
            previousChoice.interactable = choiceIndex > 0;
            nextChoice.interactable = choiceIndex + 1 < choices.Count;
            newChoice.interactable = Row != null;
            applyChoice.interactable = Row != null;
            choiceText.interactable = Row != null;
            choiceChapter.interactable = Row != null && (choice == null || choice.DirectTarget || choice.Action.Length == 0);
            choiceId.interactable = choiceChapter.interactable;
            choiceStatus.text = Row == null ? "请先选择节点。" : choice == null ? "新增选项" : $"选项 {choiceIndex + 1}/{choices.Count}";
            choiceText.SetTextWithoutNotify(choice?.Label ?? "");
            choiceChapter.SetTextWithoutNotify(choice?.Chapter ?? "");
            choiceId.SetTextWithoutNotify(choice?.ID ?? "");
        }

        private void OpenNewChoice()
        {
            ShowInspector(Inspector.Routing);
            SelectChoice(StoryFlow.ReadChoices(Row, selectedIndex).Count);
            choiceText.ActivateInputField();
        }

        private void RoutingLabel(string name, string caption, bool visible)
        {
            TMP_Text label = routingFields.transform.Find(name).GetComponent<TMP_Text>();
            label.text = caption;
            label.gameObject.SetActive(visible);
        }

        private void SelectCondition(int index, List<int> candidates)
        {
            assetPopup.SetActive(false);
            choiceIndex = Mathf.Clamp(index, 0, candidates.Count - 1);
            StoryRow candidate = Chapter.Rows[candidates[choiceIndex]];
            var rule = StoryBranchConditions.Read(candidate);
            previousChoice.interactable = choiceIndex > 0;
            nextChoice.interactable = choiceIndex + 1 < candidates.Count;
            choiceStatus.text = $"分支 {choiceIndex + 1}/{candidates.Count} · 节点 {candidate[StoryField.ID]}";
            string text = candidate[StoryField.Text].Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            choiceText.SetTextWithoutNotify(text ?? $"节点 {candidate[StoryField.ID]}");
            choiceText.interactable = true;
            choiceId.interactable = true;
            applyChoice.interactable = true;
            choiceChapter.SetTextWithoutNotify(rule.Tag);
            SelectConditionMode(rule.Mode);
        }

        private void SelectConditionMode(StoryBranchConditions.Mode mode)
        {
            assetPopup.SetActive(false);
            conditionMode = mode;
            choiceId.SetTextWithoutNotify(StoryBranchConditions.Label(mode));
            bool usesTag = mode != StoryBranchConditions.Mode.Default;
            choiceChapter.gameObject.SetActive(usesTag);
            choiceChapter.interactable = usesTag;
            RoutingLabel("目标章节", "标签", usesTag);
        }

        private void OpenConditionTags()
        {
            if (Row == null || !StoryFlow.IsCondition(Row)) return;
            conditionTags = documents.SelectMany(document => document.Rows).SelectMany(StoryBranchConditions.Tags)
                .Distinct(StringComparer.Ordinal).OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase).ToArray();
            picker = Picker.ConditionTags;
            OpenPicker("选择标签", conditionTags.Length == 0 ? "在事件节点的「剧情标签」中新建" : "搜索已打开剧本的标签");
        }

        private void ApplyChoice()
        {
            if (Row == null) return;
            if (StoryFlow.IsCondition(Row))
            {
                ApplyCondition();
                return;
            }
            bool jump = StoryFlow.ReadNodeKind(Row) == StoryFlow.NodeKind.Jump;
            var choices = StoryFlow.ReadChoices(Row, selectedIndex);
            StoryFlow.Link previous = jump ? StoryFlow.ReadJump(Row) : choiceIndex < choices.Count ? choices[choiceIndex] : null;
            string target = choiceId.text.Trim();
            string targetChapter = choiceChapter.text.Trim();
            int created = 0;
            string error;
            bool written;
            if (target.Length > 0 && targetChapter.Length == 0 && (target != previous?.ID || !string.IsNullOrEmpty(previous?.Chapter)) &&
                Chapter.Rows.Count(row => row[StoryField.ID].Trim() == target) != 1)
            {
                status.text = $"本章需要一个唯一的节点 ID {target}。";
                return;
            }
            if (jump)
                written = StoryFlow.WriteJump(Row, targetChapter, target, out error);
            else if (target.Length == 0 && targetChapter.Length == 0 && choiceId.interactable)
                written = Chapter.TryCreateChoiceBranches(selectedIndex, previous, choiceText.text, out created, out error);
            else
                written = StoryFlow.WriteChoice(Row, previous, choiceText.text, targetChapter, target, out error);
            if (!written)
            {
                status.text = error;
                return;
            }
            fields[(int)StoryField.Command].SetTextWithoutNotify(Row[StoryField.Command]);
            fields[(int)StoryField.Note].SetTextWithoutNotify(Row[StoryField.Note]);
            RefreshCommandButtons();
            graph.Draw(Chapter, selectedIndex, false);
            RefreshNodeKind();
            SelectChoice(choiceIndex);
            status.text = created > 0 ? $"已创建 {created} 个选项分支入口。当前选项通往节点 {choiceId.text}。" :
                jump ? "跳转已更新，可从本节点试玩。" : "选项已更新，可从本节点试玩。";
        }

        private void ApplyCondition()
        {
            StoryDocument chapter = Chapter;
            StoryRow parent = Row;
            List<int> candidates = StoryFlow.ConditionCandidates(chapter, selectedIndex);
            if (choiceIndex < 0 || choiceIndex >= candidates.Count) return;
            StoryRow candidate = chapter.Rows[candidates[choiceIndex]];
            StoryBranchConditions.Mode mode = conditionMode;
            string tag = choiceChapter.text;
            if (mode == StoryBranchConditions.Mode.Unconfigured || mode == StoryBranchConditions.Mode.Custom)
            {
                SetStatus("请先选择「有标签」「没有标签」或「默认分支」。");
                return;
            }

            if (StoryBranchConditions.Read(candidate).Mode == StoryBranchConditions.Mode.Custom)
                OpenAuthoringDialog("替换分支条件", "这条分支已有复杂条件，应用后将使用当前设置。", "替换", SaveCondition);
            else
                SaveCondition();

            void SaveCondition()
            {
                CloseAuthoringDialog();
                if (Chapter != chapter || Row != parent) return;
                if (!StoryBranchConditions.TryWrite(chapter, selectedIndex, chapter.Rows.IndexOf(candidate), mode, tag, out string error))
                {
                    SetStatus(error);
                    return;
                }
                graph.Draw(chapter, selectedIndex, false);
                SelectChoice(choiceIndex);
                SetStatus($"节点 {candidate[StoryField.ID]} 的分支条件已更新。可从当前条件节点试玩。");
            }
        }

        private void BindAssetField(StoryField field, string label, Func<StoryAssetCatalog, string[]> options, bool remote = false)
        {
            TMP_InputField target = fields[(int)field];
            target.onSelect.AddListener(_ => OpenAssetPicker(target, label, options, remote));
        }

        internal void PickMaterialAsset(TMP_InputField target, StoryMaterialKind kind) =>
            OpenAssetPicker(target, StoryMaterials.KindName(kind), catalog => catalog.ResourcesFor(kind), true);

        private void OpenBgmEditor()
        {
            if (Row == null) return;
            selectedCommand = null;
            editingBgm = true;
            presetName.text = "BGM 播放设置";
            string[] labels = { "曲目", "起播（秒）", "结束（秒）", "循环" };
            string[] placeholders = { "选择音乐或播放操作", "留空从头", "可留空", "" };
            float[] widths = { 218, 88, 88, 82 };
            float x = 16;
            for (int i = 0; i < labels.Length; i++)
            {
                TMP_InputField input = parameters[i];
                input.gameObject.SetActive(true);
                input.readOnly = i == 3;
                parameterLabels[i].gameObject.SetActive(true);
                parameterLabels[i].text = labels[i];
                ((TMP_Text)input.placeholder).text = placeholders[i];
                PositionParameter(parameterLabels[i].rectTransform, x, widths[i]);
                PositionParameter((RectTransform)input.transform, x, widths[i]);
                x += widths[i] + 6;
            }
            addSerial.GetComponentInChildren<TMP_Text>().text = "应用 BGM";
            addParallel.GetComponentInChildren<TMP_Text>().text = "应用并试玩";
            LoadBgmParameters();
            RefreshCommandButtons();
            OpenBgmTrackPicker();
        }

        private void LoadBgmParameters()
        {
            string cue = Row?[StoryField.BGM] ?? "";
            bool valid = MusicManager.TryParseBgmCue(cue, out string track, out var playback);
            parameters[0].SetTextWithoutNotify(valid ? track : cue);
            parameters[1].SetTextWithoutNotify(valid ? StoryBgm.Seconds(playback.From) : "");
            parameters[2].SetTextWithoutNotify(valid ? StoryBgm.Seconds(playback.End) : "");
            SelectBgmLoop(valid ? playback.Loop : (bool?)null);
        }

        private void OpenBgmTrackPicker()
        {
            picker = Picker.BgmTracks;
            OpenPicker("BGM 曲目与操作", "搜索曲目或播放操作");
            RefreshRemoteCatalog(false);
        }

        private void SelectBgmTrack(string track)
        {
            bool clearInterval = StoryBgm.IsControl(track);
            parameters[0].SetTextWithoutNotify(track);
            if (clearInterval)
            {
                parameters[1].SetTextWithoutNotify("");
                parameters[2].SetTextWithoutNotify("");
                SelectBgmLoop(null);
            }
            assetPopup.SetActive(false);
        }

        private void SelectBgmLoop(bool? loop)
        {
            bgmLoop = loop;
            parameters[3].SetTextWithoutNotify(StoryBgm.LoopLabel(loop));
        }

        private void ApplyInspectorAction(bool secondary)
        {
            if (!editingBgm)
            {
                AddCommand(secondary);
                return;
            }
            if (Row == null) return;
            if (!StoryBgm.TryFormat(parameters[0].text, parameters[1].text, parameters[2].text, bgmLoop,
                out string playback, out string error))
            {
                SetStatus(error);
                return;
            }
            StoryMaterials.WriteMusicPlayback(Row, playback);
            MaterialsChanged();
            RefreshNodeKind();
            assetPopup.SetActive(false);
            SetStatus(playback.Length == 0 ? "已设为沿用当前音乐。" : $"已应用 BGM · {playback}");
            if (secondary) Preview();
        }

        private void PickCommandAsset(int index)
        {
            if (editingBgm)
            {
                if (index == 0) OpenBgmTrackPicker();
                else if (index == 3)
                {
                    picker = Picker.BgmLoop;
                    OpenPicker("BGM 循环方式", "搜索循环方式");
                }
                else assetPopup.SetActive(false);
                return;
            }
            if (selectedCommand == null || index >= selectedCommand.Arguments.Length) return;
            switch (selectedCommand.Arguments[index].Kind)
            {
                case StoryCommand.ValueKind.Background:
                    OpenAssetPicker(parameters[index], "背景", catalog => catalog.ResourcesFor(StoryMaterialKind.Background), true);
                    break;
                case StoryCommand.ValueKind.Sound:
                    OpenAssetPicker(parameters[index], "音效", catalog => catalog.ResourcesFor(StoryMaterialKind.Sound), true);
                    break;
                case StoryCommand.ValueKind.MusicGallery:
                    picker = Picker.MusicGallery;
                    assetTarget = parameters[index];
                    OpenPicker("音乐画廊", "搜索曲目或画廊 ID");
                    break;
                default:
                    assetPopup.SetActive(false);
                    break;
            }
        }

        private void OpenCommandPicker()
        {
            if (Row == null) return;
            picker = Picker.Commands;
            OpenPicker("命令", "搜索命令名称或用途");
        }

        private void OpenAssetPicker(TMP_InputField target, string label, Func<StoryAssetCatalog, string[]> options, bool remote)
        {
            picker = Picker.Assets;
            assetTarget = target;
            assetOptions = options;
            OpenPicker(label, "搜索资源名称");
            if (remote) RefreshRemoteCatalog(false);
        }

        private void OpenPicker(string label, string placeholder)
        {
            resourcePage = 0;
            assetLabel.text = label;
            ((TMP_Text)findAsset.placeholder).text = placeholder;
            findAsset.SetTextWithoutNotify(string.Empty);
            assetPopup.SetActive(true);
            FillPicker();
        }

        private void FillPicker()
        {
            ClearList(assetList);
            ScrollRect scroll = assetList.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            string query = findAsset.text.Trim();
            if (picker == Picker.BgmTracks)
            {
                AddInsertionOption("沿用当前音乐（清空 BGM）", () => SelectBgmTrack(""));
                AddInsertionOption("淡出停止（stop）", () => SelectBgmTrack("stop"));
                AddInsertionOption("暂停（pause）", () => SelectBgmTrack("pause"));
                AddInsertionOption("恢复（resume）", () => SelectBgmTrack("resume"));
                AddResourceOptions(assets.ResourcesFor(StoryMaterialKind.Music), query, SelectBgmTrack);
                return;
            }
            if (picker == Picker.BgmLoop)
            {
                foreach (bool? loop in new bool?[] { null, true, false })
                    AddInsertionOption(StoryBgm.LoopLabel(loop), () =>
                    {
                        SelectBgmLoop(loop);
                        assetPopup.SetActive(false);
                    });
                return;
            }
            if (picker == Picker.MusicGallery)
            {
                foreach (var entry in assets.MusicGallery.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
                    AddInsertionOption(entry.Value.Length == 0 ? entry.Key : $"{entry.Key} · {entry.Value}", () =>
                    {
                        assetTarget.SetTextWithoutNotify(entry.Key);
                        assetPopup.SetActive(false);
                    });
                return;
            }
            if (picker == Picker.Commands)
            {
                foreach (StoryCommand command in StoryCommand.All.Where(command =>
                    command.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    AddListButton(assetList, command.Label, () => SelectCommand(command));
                return;
            }
            if (picker == Picker.NodeKinds)
            {
                foreach (StoryFlow.NodeKind kind in Enum.GetValues(typeof(StoryFlow.NodeKind)))
                {
                    string label = StoryFlow.NodeKindLabel(kind);
                    if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        AddListButton(assetList, label, () => ChangeNodeKind(kind));
                }
                return;
            }
            if (picker == Picker.NodeInsertion)
            {
                if (Row == null) return;
                int level = Chapter.LevelAt(selectedIndex);
                bool choice = StoryFlow.ReadNodeKind(Row) == StoryFlow.NodeKind.Choice;
                if (choice)
                    AddInsertionOption("新增选项分支", OpenNewChoice);
                else if (level < int.MaxValue)
                    AddInsertionOption($"新增分支入口（层级 {level + 1}）", () => InsertNode(true));
                AddInsertionOption($"新增同层续接（层级 {level}）", () => InsertNode(false));
                return;
            }
            if (picker == Picker.ConditionModes)
            {
                AddConditionMode(StoryBranchConditions.Mode.HasTag);
                AddConditionMode(StoryBranchConditions.Mode.MissingTag);
                AddConditionMode(StoryBranchConditions.Mode.Default);
                return;
            }
            if (picker == Picker.ConditionTags)
            {
                foreach (string tag in conditionTags.Where(tag => tag.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    AddListButton(assetList, tag, () =>
                    {
                        choiceChapter.SetTextWithoutNotify(tag);
                        assetPopup.SetActive(false);
                    });
                return;
            }

            AddResourceOptions(assetOptions?.Invoke(assets) ?? Array.Empty<string>(), query, option =>
            {
                if (Row != null) assetTarget.text = option;
                assetPopup.SetActive(false);
            });

            void AddInsertionOption(string label, UnityEngine.Events.UnityAction action)
            {
                if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    AddListButton(assetList, label, action);
            }

            void AddConditionMode(StoryBranchConditions.Mode mode)
            {
                string label = StoryBranchConditions.Label(mode);
                if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    AddListButton(assetList, label, () => SelectConditionMode(mode));
            }
        }

        private void AddResourceOptions(IEnumerable<string> names, string query, Action<string> select)
        {
            string[] matches = names.Where(name => name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            int lastPage = Math.Max(0, (matches.Length - 1) / ResourcePageSize);
            resourcePage = Math.Min(resourcePage, lastPage);
            if (resourcePage > 0) AddListButton(assetList, $"上一页 · {resourcePage + 1}/{lastPage + 1}", () =>
            {
                resourcePage--;
                FillPicker();
            });
            foreach (string name in matches.Skip(resourcePage * ResourcePageSize).Take(ResourcePageSize))
                AddListButton(assetList, name, () => select(name));
            if (resourcePage < lastPage) AddListButton(assetList, $"下一页 · {resourcePage + 1}/{lastPage + 1}", () =>
            {
                resourcePage++;
                FillPicker();
            });
        }

        private void SelectCommand(StoryCommand command)
        {
            editingBgm = false;
            selectedCommand = command;
            assetPopup.SetActive(false);
            addSerial.GetComponentInChildren<TMP_Text>().text = "追加动作";
            addParallel.GetComponentInChildren<TMP_Text>().text = "与上一动作并行";
            presetName.text = command?.Label ?? string.Empty;
            int count = command?.Arguments.Length ?? 0;
            // Give a compound parameter enough space for its syntax and value.
            int columns = count + (command?.Arguments.Count(argument => argument.Kind == StoryCommand.ValueKind.Raw) ?? 0);
            float x = 16;
            for (int i = 0; i < parameters.Length; i++)
            {
                bool show = i < count;
                parameterLabels[i].gameObject.SetActive(show);
                parameters[i].gameObject.SetActive(show);
                parameters[i].readOnly = false;
                if (!show) continue;
                StoryCommand.Argument argument = command.Arguments[i];
                float width = (494f - (count - 1) * 6f) / columns;
                if (argument.Kind == StoryCommand.ValueKind.Raw) width *= 2;
                PositionParameter(parameterLabels[i].rectTransform, x, width);
                PositionParameter((RectTransform)parameters[i].transform, x, width);
                x += width + 6;
                parameterLabels[i].text = argument.Label;
                ((TMP_Text)parameters[i].placeholder).text = argument.Optional ? "可留空" : string.Empty;
                string initial = argument.Kind == StoryCommand.ValueKind.MusicGallery
                    ? assets.GalleryIdFor(StoryBgm.ResourceName(Row?[StoryField.BGM])) : argument.Default;
                parameters[i].SetTextWithoutNotify(initial);
            }
            RefreshCommandButtons();
        }

        private static void PositionParameter(RectTransform rect, float x, float width)
        {
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        }

        private void RefreshCommandButtons()
        {
            bool hasCommand = selectedCommand != null || editingBgm;
            addSerial.gameObject.SetActive(hasCommand);
            addParallel.gameObject.SetActive(hasCommand);
            addSerial.interactable = hasCommand && Row != null;
            addParallel.interactable = hasCommand && Row != null;
            foreach (TMP_InputField parameter in parameters) parameter.interactable = Row != null;
        }

        private void AddCommand(bool together)
        {
            if (Row == null || selectedCommand == null) return;
            string[] values = parameters.Take(selectedCommand.Arguments.Length).Select(parameter => parameter.text.Trim()).ToArray();
            if (!selectedCommand.TryFormat(values, out string command, out string error))
            {
                SetStatus(error);
                return;
            }
            if (!selectedCommand.TryAppend(Row[StoryField.Command], command, together, out string combined))
            {
                SetStatus(together ? "请选择可与上一条动作并行的演出命令。" : "请先修正命令栏中未配对的括号。");
                return;
            }
            fields[(int)StoryField.Command].text = combined;
            graph.Draw(Chapter, selectedIndex, false);
            RefreshNodeKind();
            SelectChoice(choiceIndex);
            materialsPanel.RefreshStatus();
            SetStatus($"已加入 {selectedCommand.Name}");
        }

        private void AddListButton(Transform parent, string label, UnityEngine.Events.UnityAction action)
        {
            Button button = Instantiate(listButton, parent);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.onClick.AddListener(action);
            button.gameObject.SetActive(true);
        }

        private static void ClearList(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject item = parent.GetChild(i).gameObject;
                item.SetActive(false);
                Destroy(item);
            }
        }

        private void ShowError(Exception error)
        {
            status.text = error.Message;
            Debug.LogException(error);
        }
    }
}
