# 夏夜动态过渡

> 2026-11-09：已按用户参考图更新现有预制体，新增落日城市水面背景和独立透明标题，去掉外围边框。当前素材、提示词和备份见 `../SummerNightReference20261109/`。以下为最初版本制作记录；当前用户设置为 `Heartbeat` 音效、2 秒停留。

已创建的预制体：`Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab`。

剧本 Command 列使用：

```text
blacktransition(prefab:SummerNightTransition)
blacktransition(prefab:SummerNightTransition,1920,1080,center,0,0,FireBurn)
```

填在需要过渡的上一句对话。确认文字后播放黑幕，内容开始渐入时触发音效；内容开始渐出时进入下一句，内容完全退出后黑幕才渐出。整个过程保持顶层遮罩和 UI 输入锁。

选中预制体根节点：

- `TransitionContent`：内容渐变时间（默认 1 秒）、停留时间（默认 4.5 秒）、默认音效、设计尺寸。命令第七个参数可覆盖默认音效。
- `SummerNightTransitionMotion`：摩天轮转速（默认每秒 10 度）、光晕亮度与频率、薄云漂移、光点周期与上升距离。运行时使用非缩放时间，座舱反向补偿以保持竖直。
- 各个子物体的 RectTransform、Image：位置、尺寸、颜色和透明度。

素材：`Assets/ArtResources/UI/SummerNightTransition/` 下 8 张透明 PNG。SVG 源文件在本目录 `src/`，导出 PNG 在 `png/`；这些装饰是由 `game-svg-art` 制作的矢量图形，没有调用图片生成模型。标题直接引用项目原有图片。

预览：`preview.html` 是连续动态构图预览；`unity-preview.png` 与 `unity-preview-t3.png` 来自已保存 Prefab 的 Unity 离屏渲染。GIF 是短时运动示意。

验证：43 项独立模拟回归检查；Editor/WebGL 条件编译；原项目 PrefabUtility 保存、重新加载、37 个 Image 的 Sprite 引用、12 个座舱、18 个光点、脚本引用和座舱竖直检查；两张 Unity 渲染图已查看。未替换剧本中任何现有 Command，也未完成实际剧情内播放与试听。

Editor 生成器只接受精确批准的路径，拒绝覆盖任何已有 Prefab、PNG 或其 meta；生成和检查均在原项目完成，无临时 Unity 项目、目录链接、素材删除或场景保存。
