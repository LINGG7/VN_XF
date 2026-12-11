# 剧情编辑器 COS 素材库

当前项目 `zybcqdxy` 对应成都（`ap-chengdu`）的 `game-res-1437342219` 桶。上传位置是 `vn/zybcqdxy/editor/resources/` 下的 `backgrounds/`、`audio/bgm/` 和 `audio/sfx/`。接口按文件名生成背景、BGM 和音效列表，编辑器选中素材后仍从原 COS 下载域名加载文件。文件名去掉后缀后写入剧本，同类素材请使用不同的文件名。

## 部署到腾讯云

1. 在 [云函数控制台](https://console.cloud.tencent.com/scf) 切换到成都，创建 Web 函数 `vn-story-cos-catalog`，运行环境选择 Node.js 18.15，上传 ZIP。ZIP 根目录应包含 `scf_bootstrap`、`index.js`、`projects.json` 和 `node_modules`。部署包中的 `scf_bootstrap` 已使用 LF 换行和 755 权限。[腾讯云 Web 函数创建说明](https://cloud.tencent.com/document/product/583/56125)
2. 为函数指定一个信任云函数服务的专用运行角色，并关联 [只读 COS 策略](./cam-list-policy.json)。该策略只允许在三个分类前缀下调用 `GetBucket`，文件下载继续使用现有域名的读权限。SCF 会为运行角色提供临时凭据。[角色与策略](https://cloud.tencent.com/document/product/583/47933) · [按前缀限制 COS 列表权限](https://cloud.tencent.com/document/product/436/71307)
3. 给函数开启公网 HTTPS 函数 URL。当前实现通过项目 ID 返回目录。如果该目录的素材名称和下载地址可以公开，函数 URL 授权类型可选「开放」。此模式下，拥有函数地址的人可以查询已配置项目的目录。`EDITOR_ORIGINS` 环境变量填写 WebGL 站点的 Origin，例如 `https://editor.example.com`，多个用英文逗号分隔。函数处理 CORS，函数 URL 中的 CORS 保持关闭，以免重复添加响应头。[创建函数 URL](https://cloud.tencent.com/document/product/583/100227)
4. 浏览器访问函数 URL 加 `?projectId=zybcqdxy`，应看到 `schema` 为 `vn-story-assets/v1` 的列表。把 HTTPS 函数地址填进 [素材库配置样例](./zybcqdxy.catalog.example.json) 后，通过 Unity 剧情编辑器的「打开」导入该 JSON。选择背景、BGM 或音效会联网更新列表，「资源协作」也可手动刷新。COS 对象刚上传后可能要稍候才能被列出。[COS List Objects](https://cloud.tencent.com/document/product/436/7734)

同一套 WebGL 可分发多个项目链接。在编辑器页面 URL 加 `?projectId=zybcqdxy&catalogUrl=<经过 URL 编码的函数地址>`，会自动加载对应项目的素材。增加项目时，在 `projects.json` 配置该项目的桶、地域、资源前缀和下载域名，并在函数角色的 CAM 策略中增加对应的三条分类前缀。后续可用同一个函数地址查询新的 `projectId`。
