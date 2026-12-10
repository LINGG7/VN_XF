using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace VNStoryEditor
{
    public static class StoryEditorBuilder
    {
        private const string PrefabPath = "Assets/StoryEditor/Prefabs/VNStoryEditor.prefab";
        private const string ScenePath = "Assets/StoryEditor/Scenes/VNStoryEditor.unity";
        private const string Menu = "Tools/VNovelizer/剧情编辑器/";
        private static readonly Color Ink = new Color32(229, 234, 245, 255);
        private static readonly Color Muted = new Color32(161, 175, 198, 255);
        private static readonly Color Background = new Color32(17, 22, 33, 255);
        private static readonly Color Panel = new Color32(25, 34, 50, 255);
        private static readonly Color Control = new Color32(38, 52, 74, 255);
        private static readonly Color Accent = new Color32(30, 103, 124, 255);
        private static readonly string[] FieldLabels =
        {
            "ID", "说话人", "头像", "左立绘", "中立绘", "右立绘", "对白", "背景", "音乐", "语音", "命令", "备注"
        };

        [MenuItem(Menu + "创建 Prefab 与场景")]
        public static void CreateAssets()
        {
            VerifyNewPath(PrefabPath);
            VerifyNewPath(ScenePath);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var root = new GameObject("VNStoryEditor", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                    typeof(GraphicRaycaster), typeof(StoryEditorView));
                var view = root.GetComponent<StoryEditorView>();
                Configure(view);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool created);
                if (!created || saved == null)
                    throw new IOException($"Prefab 保存失败：{PrefabPath}");
                Object.DestroyImmediate(root);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                ValidatePrefab(prefab);
                PrefabUtility.InstantiatePrefab(prefab, scene);
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camera.tag = "MainCamera";
                camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
                camera.GetComponent<Camera>().backgroundColor = Background;
                if (!EditorSceneManager.SaveScene(scene, ScenePath) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                    throw new IOException($"剧情编辑器场景保存失败：{ScenePath}");
                Debug.Log($"剧情编辑器已生成并校验：{PrefabPath}、{ScenePath}");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [MenuItem(Menu + "更新现有流程图 Prefab")]
        public static void UpdatePrefab()
        {
            VerifyPath(PrefabPath, false);
            string oldGuid = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (string.IsNullOrEmpty(oldGuid) || !File.Exists(PrefabPath + ".meta"))
                throw new IOException($"剧情编辑器 Prefab 不存在：{PrefabPath}");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                // Rebuild the layout in the isolated prefab editing scene, preserving its root and asset GUID.
                for (int child = root.transform.childCount - 1; child >= 0; child--)
                    Object.DestroyImmediate(root.transform.GetChild(child).gameObject);
                var view = root.GetComponent<StoryEditorView>();
                Configure(view);
                ValidatePrefab(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved || oldGuid != AssetDatabase.AssetPathToGUID(PrefabPath))
                    throw new IOException($"更新 Prefab 失败：{PrefabPath}");
                ValidatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem(Menu + "添加剧本与节点编辑控件")]
        public static void InstallAuthoringControls()
        {
            VerifyPath(PrefabPath, false);
            string oldGuid = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (string.IsNullOrEmpty(oldGuid) || !File.Exists(PrefabPath + ".meta"))
                throw new IOException($"剧情编辑器 Prefab 不存在：{PrefabPath}");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponent<StoryEditorView>();
                if (view.newStory != null && view.nodeKindButton != null)
                {
                    ValidatePrefab(root);
                    return;
                }
                if (view.newStory == null) ConfigureAuthoringControls(view);
                if (view.nodeKindButton == null) ConfigureNodeKindControls(view);
                ValidatePrefab(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved || oldGuid != AssetDatabase.AssetPathToGUID(PrefabPath))
                    throw new IOException($"更新 Prefab 失败：{PrefabPath}");
                ValidatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                Debug.Log($"已保存并校验剧情编辑控件：{PrefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidatePrefab(GameObject prefab)
        {
            var view = prefab == null ? null : prefab.GetComponent<StoryEditorView>();
            if (view == null) throw new InvalidDataException("Prefab 缺少 StoryEditorView。");
            if (view.fields == null || view.fields.Length != StoryDocument.Columns.Count || view.fields.Any(field => field == null))
                throw new InvalidDataException("Prefab 缺少台词或演出字段。");
            var references = new (string Name, Object Value)[]
            {
                ("graph", view.graph), ("graph.content", view.graph?.content), ("routingFields", view.routingFields),
                ("materialsPanel", view.materialsPanel), ("materialsPanel.apply", view.materialsPanel?.apply),
                ("exportMaterials", view.exportMaterials), ("speakerMap", view.speakerMap), ("uiFont", view.uiFont),
                ("editor", view.editor), ("preview", view.preview), ("returnButton", view.returnButton), ("listButton", view.listButton),
                ("newStory", view.newStory), ("addNode", view.addNode), ("deleteNode", view.deleteNode),
                ("authoringWorkspace", view.authoringWorkspace), ("authoringDialog", view.authoringDialog),
                ("authoringTitle", view.authoringTitle), ("authoringMessage", view.authoringMessage),
                ("storyName", view.storyName), ("confirmAuthoring", view.confirmAuthoring), ("cancelAuthoring", view.cancelAuthoring),
                ("nodeKindButton", view.nodeKindButton), ("nodeLevel", view.nodeLevel)
            };
            string[] missing = references.Where(reference => reference.Value == null).Select(reference => reference.Name).ToArray();
            if (missing.Length > 0)
                throw new InvalidDataException($"Prefab 缺少引用：{string.Join(", ", missing)}");
        }

        private static void VerifyNewPath(string relativePath) => VerifyPath(relativePath, true);

        private static void VerifyPath(string relativePath, bool requireNew)
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string target = Path.GetFullPath(Path.Combine(project, relativePath));
            if (!target.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("生成位置必须位于当前项目中。");
            if (requireNew && (File.Exists(target) || Directory.Exists(target) || File.Exists(target + ".meta")))
                throw new IOException($"目标已存在：{target}");
            if (File.Exists(target + ".meta") && (File.GetAttributes(target + ".meta") & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"元数据路径包含链接：{target}.meta");
            for (string candidate = target; candidate != null; candidate = Path.GetDirectoryName(candidate))
            {
                if ((File.Exists(candidate) || Directory.Exists(candidate)) &&
                    (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException($"生成位置包含链接：{candidate}");
            }
        }

        private static void Configure(StoryEditorView view)
        {
            view.canvas = view.GetComponent<Canvas>();
            view.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = view.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1600, 900);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            view.uiFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/MiSans-Light.ttf");
            view.speakerMap = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/StoryEditor/Runtime/SpeakerMap.bytes");
            view.assets = StoryAssetCatalog.Read();

            RectTransform editor = Node(view.transform, "Editor");
            Stretch(editor);
            Fill(editor, Background);
            view.editor = editor.gameObject;
            RectTransform page = Node(editor, "Stage");
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.sizeDelta = new Vector2(1600, 900);
            page.anchoredPosition = Vector2.zero;

            Label(page, "标题", "剧情演出编辑器", 28, 20, 510, 44, 31);
            view.exportMaterials = MakeButton(page, "导出素材清单", 742, 22, 165, 42, Control);
            view.open = MakeButton(page, "导入 JSON / Excel", 920, 22, 195, 42, Accent);
            view.export = MakeButton(page, "导出 Excel", 1128, 22, 165, 42, Control);
            view.preview = MakeButton(page, "从此行试玩", 1306, 22, 265, 42, Accent);

            RectTransform flow = Place(page, "剧情流程图", 28, 90, 1000, 752);
            Fill(flow, Panel);
            view.chapterLabel = Label(flow, "章节", "剧情流程图", 16, 10, 425, 38, 24);
            view.previousChapter = MakeButton(flow, "上一章", 445, 14, 86, 32, Control);
            view.nextChapter = MakeButton(flow, "下一章", 540, 14, 86, 32, Control);
            view.findLine = Input(flow, "输入节点 ID、角色或台词", 16, 58, 326, 34);
            view.findNode = MakeButton(flow, "定位", 352, 58, 66, 34, Accent);
            view.findBranch = MakeButton(flow, "下个分支", 428, 58, 104, 34, Control);
            Label(flow, "操作说明", "拖动画布 · 滚轮缩放", 672, 58, 310, 34, 17);
            RectTransform viewport = Place(flow, "画布视口", 12, 104, 976, 636);
            viewport.gameObject.AddComponent<RectMask2D>();
            Fill(viewport, Background, true);
            view.graph = viewport.gameObject.AddComponent<StoryGraphView>();
            view.graph.content = Node(viewport, "图层");
            view.graph.content.anchorMin = view.graph.content.anchorMax = new Vector2(0.5f, 1);
            view.graph.content.pivot = new Vector2(0.5f, 1);
            view.graph.content.anchoredPosition = Vector2.zero;
            view.graph.content.sizeDelta = Vector2.zero;
            var empty = Label(viewport, "空状态", "导入剧本后，在这里查看台词与分支。", 193, 241, 590, 60, 22);
            empty.alignment = TextAlignmentOptions.Center;
            view.graph.empty = empty.gameObject;
            Button zoomOut = MakeButton(flow, "缩小", 719, 14, 66, 32, Control);
            Button zoomIn = MakeButton(flow, "放大", 858, 14, 66, 32, Control);
            Button center = MakeButton(flow, "居中", 932, 14, 56, 32, Control);
            view.graph.scaleText = Label(flow, "缩放比例", "100%", 793, 14, 62, 32, 17);
            view.graph.scaleText.alignment = TextAlignmentOptions.Center;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(zoomOut.onClick, view.graph.ZoomOut);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(zoomIn.onClick, view.graph.ZoomIn);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(center.onClick, view.graph.CenterSelection);

            RectTransform inspector = Place(page, "节点检查器", 1046, 90, 526, 752);
            Fill(inspector, Panel);
            view.rowLabel = Label(inspector, "位置", "节点详情", 16, 8, 494, 38, 23);
            view.sceneTab = MakeButton(inspector, "台词与演出", 16, 52, 156, 33, Accent);
            view.routingTab = MakeButton(inspector, "选项与分支", 185, 52, 156, 33, Control);
            view.materialsTab = MakeButton(inspector, "资源协作", 354, 52, 156, 33, Control);
            RectTransform detail = Node(inspector, "台词与演出内容");
            Stretch(detail);
            view.sceneFields = detail.gameObject;
            view.fields = new TMP_InputField[StoryDocument.Columns.Count];
            Field(StoryField.ID, 16, 94, 76);
            view.fields[(int)StoryField.ID].readOnly = true;
            Field(StoryField.Speaker, 104, 94, 192);
            Field(StoryField.HeadProfile, 308, 94, 202);
            Field(StoryField.Text, 16, 153, 494, 62);
            Field(StoryField.CharLeft, 16, 245, 154);
            Field(StoryField.CharMid, 186, 245, 154);
            Field(StoryField.CharRight, 356, 245, 154);
            Field(StoryField.Background, 16, 305, 154);
            Field(StoryField.BGM, 186, 305, 154);
            Field(StoryField.Voice, 356, 305, 154);
            Field(StoryField.Command, 16, 365, 494, 60);
            Field(StoryField.Note, 16, 454, 494, 42);

            view.presets = new[] { "背景淡入", "立绘淡入", "移动立绘", "音效", "等待", "黑幕淡入" }
                .Select((label, index) => MakeButton(detail, label, 16 + index * 83, 528, 79, 31, Control)).ToArray();
            view.presetName = Label(detail, "命令名", "", 16, 565, 494, 22, 16);
            view.parameterLabels = new TMP_Text[4];
            view.parameters = new TMP_InputField[4];
            for (int i = 0; i < view.parameters.Length; i++)
            {
                view.parameterLabels[i] = Label(detail, $"参数标签 {i + 1}", "", 16 + i * 125, 592, 116, 24, 15);
                view.parameters[i] = Input(detail, $"参数 {i + 1}", 16 + i * 125, 618, 119, 33);
            }
            view.addSerial = MakeButton(detail, "追加动作", 16, 660, 127, 31, Accent);
            view.addParallel = MakeButton(detail, "与上一动作并行", 155, 660, 174, 31, Control);

            RectTransform routing = Node(inspector, "选项与分支内容");
            Stretch(routing);
            view.routingFields = routing.gameObject;
            view.choiceStatus = Label(routing, "选项位置", "选项", 16, 101, 300, 36, 20);
            view.previousChoice = MakeButton(routing, "上一项", 330, 104, 83, 31, Control);
            view.nextChoice = MakeButton(routing, "下一项", 425, 104, 85, 31, Control);
            Label(routing, "选项文字", "选项文字", 16, 157, 494, 24, 17);
            view.choiceText = Input(routing, "玩家看到的文字", 16, 189, 494, 43);
            Label(routing, "目标章节", "目标章节", 16, 256, 494, 24, 17);
            view.choiceChapter = Input(routing, "留空代表当前章节", 16, 288, 494, 43);
            Label(routing, "目标节点", "目标节点 ID", 16, 355, 494, 24, 17);
            view.choiceId = Input(routing, "留空则顺序播放或从目标章节开头播放", 16, 387, 494, 43);
            view.applyChoice = MakeButton(routing, "应用选项", 16, 458, 234, 39, Accent);
            view.newChoice = MakeButton(routing, "新增一项", 266, 458, 244, 39, Control);

            RectTransform material = Node(inspector, "资源协作内容");
            Stretch(material);
            view.materialsPanel = CreateMaterialPanel(material);
            material.gameObject.SetActive(false);

            Label(inspector, "分支标签", "试玩标签", 16, 704, 104, 35, 17);
            view.previewTags = Input(inspector, "多个标签用逗号分隔", 119, 704, 391, 35);

            RectTransform resources = Place(page, "资源选择", 647, 190, 371, 644);
            Fill(resources, Panel);
            view.assetPopup = resources.gameObject;
            view.assetLabel = Label(resources, "资源类型", "背景", 16, 13, 224, 32, 21);
            view.closeAssets = MakeButton(resources, "关闭", 285, 13, 70, 31, Control);
            view.findAsset = Input(resources, "搜索资源名称", 16, 55, 339, 35);
            view.assetList = Scroll(resources, "资源列表", 16, 103, 339, 526);
            view.assetPopup.SetActive(false);
            view.routingFields.SetActive(false);

            view.status = Label(page, "状态", "打开原始 JSON 或已有 Excel。", 28, 853, 1544, 42, 17);
            view.listButton = MakeButton(page, "列表项", 0, 0, 340, 31, Control);
            view.listButton.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.MidlineLeft;
            view.listButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 31;
            view.listButton.gameObject.SetActive(false);
            view.returnButton = MakeButton(view.transform, "返回剧情编辑器", 20, 16, 186, 43, Accent);
            view.returnButton.gameObject.SetActive(false);
            ConfigureAuthoringControls(view);
            ConfigureNodeKindControls(view);

            void Field(StoryField field, int x, int y, int width, int height = 32)
            {
                string label = FieldLabels[(int)field];
                Label(detail, label, label, x, y, width, 22, 16);
                view.fields[(int)field] = Input(detail, label, x, y + 22, width, height, height > 34);
            }
        }

        private static void ConfigureNodeKindControls(StoryEditorView view)
        {
            Transform inspector = view.rowLabel.transform.parent;
            view.rowLabel.rectTransform.sizeDelta = new Vector2(210, view.rowLabel.rectTransform.sizeDelta.y);
            Label(inspector, "节点层级标签", "层级", 242, 11, 39, 32, 16);
            view.nodeLevel = Input(inspector, "—", 285, 11, 61, 32);
            view.nodeKindButton = MakeButton(inspector, "节点类型", 358, 11, 152, 32, Control);
        }

        private static void ConfigureAuthoringControls(StoryEditorView view)
        {
            Transform page = view.open.transform.parent;
            Transform flow = view.graph.transform.parent;
            if (!page.TryGetComponent(out CanvasGroup workspace)) workspace = page.gameObject.AddComponent<CanvasGroup>();
            view.authoringWorkspace = workspace;
            view.newStory = MakeButton(page, "新建剧本", 573, 22, 155, 42, Accent);
            view.addNode = MakeButton(flow, "新增节点", 546, 58, 100, 34, Accent);
            view.deleteNode = MakeButton(flow, "删除节点", 656, 58, 100, 34, Control);
            if (flow.Find("操作说明") is RectTransform instructions)
            {
                instructions.anchoredPosition = new Vector2(778, -58);
                instructions.sizeDelta = new Vector2(206, 34);
            }

            RectTransform overlay = Node(view.editor.transform, "剧本编辑对话框");
            Stretch(overlay);
            Fill(overlay, new Color32(7, 11, 18, 194), true);
            RectTransform panel = Node(overlay, "对话框内容");
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(520, 258);
            Fill(panel, Panel, true);
            view.authoringDialog = overlay.gameObject;
            view.authoringTitle = Label(panel, "对话框标题", "新建剧本", 28, 20, 464, 36, 24);
            view.authoringMessage = Label(panel, "对话框提示", "", 28, 66, 464, 62, 17);
            view.authoringMessage.enableWordWrapping = true;
            view.storyName = Input(panel, "例如 第一章", 28, 137, 464, 38);
            view.cancelAuthoring = MakeButton(panel, "取消", 254, 196, 112, 38, Control);
            view.confirmAuthoring = MakeButton(panel, "创建", 380, 196, 112, 38, Accent);
            overlay.gameObject.SetActive(false);
        }

        private static StoryMaterialPanel CreateMaterialPanel(RectTransform parent)
        {
            var panel = parent.gameObject.AddComponent<StoryMaterialPanel>();
            panel.heading = Label(parent, "占位状态", "请选择剧情节点", 16, 102, 326, 32, 19);
            panel.previous = MakeButton(parent, "上一项", 350, 103, 76, 31, Control);
            panel.next = MakeButton(parent, "下一项", 434, 103, 76, 31, Control);
            panel.newBackground = MakeButton(parent, "新增背景", 16, 150, 157, 34, Control);
            panel.newMusic = MakeButton(parent, "新增 BGM", 185, 150, 156, 34, Control);
            panel.newSound = MakeButton(parent, "新增音效", 354, 150, 156, 34, Control);
            Label(parent, "需求名", "需求名（同名同类合并）", 16, 197, 494, 25, 17);
            panel.key = Input(parent, "如 旧校舍走廊_傍晚", 16, 226, 494, 36);
            Label(parent, "制作说明", "制作说明", 16, 275, 494, 25, 17);
            panel.brief = Input(parent, "场景、氛围或声音要求", 16, 303, 494, 70, true);
            panel.delayLabel = Label(parent, "延迟单位", "本行动作后延迟（秒）", 16, 385, 232, 27, 17);
            panel.fadeLabel = Label(parent, "淡入单位", "背景淡入（秒）", 269, 385, 241, 27, 17);
            panel.delay = Input(parent, "0", 16, 415, 241, 34);
            panel.fade = Input(parent, "1", 269, 415, 241, 34);
            Label(parent, "临时素材", "临时素材", 16, 460, 241, 25, 17);
            Label(parent, "成品素材", "成品素材", 269, 460, 241, 25, 17);
            panel.temporary = Input(parent, "选择可替代的素材", 16, 489, 241, 35);
            panel.final = Input(parent, "选择正式素材", 269, 489, 241, 35);
            panel.import = MakeButton(parent, "导入成品", 16, 539, 156, 32, Control);
            panel.refresh = MakeButton(parent, "刷新资源", 185, 539, 156, 32, Control);
            panel.apply = MakeButton(parent, "保存占位", 354, 539, 156, 32, Accent);
            panel.nextPending = MakeButton(parent, "定位下一项待完成", 16, 594, 241, 35, Control);
            panel.saveDraft = MakeButton(parent, "保存草稿 Excel", 269, 594, 241, 35, Control);
            return panel;
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Place(Transform parent, string name, int x, int y, int width, int height)
        {
            RectTransform rect = Node(parent, name);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect, int inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static TextMeshProUGUI Text(RectTransform rect, string text, int size, Color color)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/MiSans-Light Project SDF.asset");
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.richText = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.enableWordWrapping = false;
            return label;
        }

        private static TMP_Text Label(Transform parent, string name, string label, int x, int y, int w, int h, int size) =>
            Text(Place(parent, name, x, y, w, h), label, size, Ink);

        private static Button MakeButton(Transform parent, string label, int x, int y, int width, int height, Color color)
        {
            RectTransform rect = Place(parent, label, x, y, width, height);
            Image background = Fill(rect, color, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            RectTransform caption = Node(rect, "标签");
            Stretch(caption, 6);
            caption.offsetMin = new Vector2(6, 1);
            caption.offsetMax = new Vector2(-6, -1);
            Text(caption, label, 17, Ink).alignment = TextAlignmentOptions.Center;
            return button;
        }

        private static TMP_InputField Input(Transform parent, string name, int x, int y, int width, int height, bool multiline = false)
        {
            RectTransform rect = Place(parent, name, x, y, width, height);
            Image background = Fill(rect, Control, true);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            RectTransform area = Node(rect, "视口");
            Stretch(area, 6);
            area.gameObject.AddComponent<RectMask2D>();
            RectTransform text = Node(area, "文本");
            Stretch(text);
            RectTransform placeholder = Node(area, "提示");
            Stretch(placeholder);
            input.targetGraphic = background;
            input.textViewport = area;
            input.textComponent = Text(text, "", 16, Ink);
            input.placeholder = Text(placeholder, name, 16, Muted);
            input.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            input.textComponent.enableWordWrapping = multiline;
            input.textComponent.overflowMode = TextOverflowModes.Overflow;
            return input;
        }

        private static Transform Scroll(Transform parent, string name, int x, int y, int width, int height)
        {
            RectTransform area = Place(parent, name, x, y, width, height);
            Fill(area, Background, true);
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Node(area, "视口");
            Stretch(viewport, 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Node(viewport, "内容");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0, 1);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 24;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }
    }
}
