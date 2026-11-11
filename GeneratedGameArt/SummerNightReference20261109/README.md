# SummerNightTransition — 2026-11-09 reference revision

## 当前宽屏修订

`ReferenceLake20261109.png` 已通过内置 image_gen 向两侧扩图并导出为精确 **2400×1080（20:9）**；保留该素材原 GUID。Horizon 背景节点改为 2400×1080，前景根节点设计仍为 1920×1080，使标题和摩天轮维持原比例；在 20:9 屏幕中背景铺满，在 16:9 中仅裁去新增的两侧。纹理导入上限提高到 4096，避免 Unity 将 2400 像素图片降采样为 2048。

Unity 已完成 2400×1080 实际渲染、引用与竖直座舱检查。宽屏预览、修改前备份、扩图提示词和验证报告位于 `wide2400/`。下方原始版本预览与哈希为此前 16:9 的制作记录。

已修改原预制体 `Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab` 的视觉字段，所有现有 GameObject、组件和 fileID 保留，Prefab GUID 不变。

- `ReferenceLake20261109.png`：参考图风格的落日、城市剪影、水面倒影与金色弧线；无外围边框、角标、边缘刻度。
- `ReferenceTitleClean20261109.png`：独立透明标题，保持最上层。`ReferenceTitle20261109.png` 是未使用的发光标题初稿，保留而未删除。
- 沿用独立的摩天轮轮盘、固定支架、12 个竖直座舱、呼吸光晕、18 个动态光点。
- 原 Sunset 和 Cloud 的 Image 组件停用，节点和资产仍保留；Horizon 改为新版全屏背景。
- 保留用户已有 `Heartbeat`、2 秒停留、1 秒渐变和每秒 10 度旋转设置。
- 水面与城市为静态生成图；摩天轮、光晕与光点仍由现有运行时脚本控制。

新素材存于 `Assets/ArtResources/UI/SummerNightTransition/`；项目内素材与本目录原图一致。使用内置 image_gen；提示词见 `prompts.md`，来源与哈希见 `provenance.json`。修改前的 Prefab 文本见 `before.prefab.txt`。

调用保持 `blacktransition(prefab:SummerNightTransition)`。

已完成原项目 Unity 导入、引用与实际渲染核验，0 秒与 3 秒的轮盘/光点状态不同，座舱始终竖直。最终预览为 `unity-preview-final.png` 和 `unity-preview-final-t3.png`，报告为 `unity-validation.json`。未在完整剧情中重新播放试听。
