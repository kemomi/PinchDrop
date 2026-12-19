# PinchDrop Quest — Unity / C# OpenXR 移植

[English README](README.md)

> 上游项目：[xibihe/PinchDrop](https://github.com/xibihe/PinchDrop)（visionOS / Swift / Metal）。
> 本仓库把交互逻辑和场景加载流程移植为 Unity C#，面向 Meta Quest 3 及其他兼容 OpenXR 的头显；不复用上游 Metal 渲染器。

## 1. 目标设备

首要目标：**Meta Quest 3**。

| 优先级 | 设备 / 运行时 | 当前移植状态 |
| --- | --- | --- |
| 1 | Quest 3、Quest 3S、Quest 2、Quest Pro | OpenXR + XR Hands 关节轮询；Meta 透传相机桥接；图片追踪接口已预留 |
| 2 | PICO Android 头显 | 复用同一手部追踪接口；PICO 适配器为骨架 |
| 3 | 其他 OpenXR Android / Android XR 设备 | 核心状态机和场景加载通过 Stub 回退运行 |
| 4 | PC OpenXR / SteamVR 预览 | 仅在 OpenXR 运行时提供输入支持时作为编辑器预览 |

MacBook 负责编译 Android APK；Quest 头显安装并运行应用。本项目按已选定的路线 A 使用 Unity + C#，没有采用 Rust/C++。

## 2. 已移植内容

- 场景清单，以及 Editor / Android 兼容的 StreamingAssets 异步照片与模型加载。
- 中英文双语场景元数据。
- 上游“捏合 → 掌心 → 张开手”的揭示状态机。
- 照片颜色采样、粒子发光编排、揭示放置矩阵和阻尼增长曲线。
- 旧版二进制 SPLAT 读取器，以及常见 ASCII / 二进制 Gaussian PLY 读取器。
- 标准 Gaussian PLY 写出器、SplatXR 兼容 CSV 写出器，以及后端中立的渲染器桥接。
- 道具点云和秋季银杏落叶床生成。
- 手部追踪、参考图片追踪、透传的 XR 适配器接口；Meta XR Hands 轮询和相机绑定。
- Android VR Manifest、手部追踪权限和透传相关元数据。
- 编辑器纯逻辑测试和离线校验脚本。
- Quest 系统图库选图，以及单张照片在头显内实时生成的AI 相对深度驱动的三维高斯 投影。

## 3. 目录结构

```text
Assets/
  Plugins/Android/
    AndroidManifest.xml
    res/mipmap-*/    方形和圆形 Quest / Android 启动图标
  StreamingAssets/
    SceneAssets/      Scenes.json、照片、落叶数据、下载得到的 Gaussian 二进制
    Phone/            静态手机照片相册
Packages/
  manifest.json
  com.pinchdrop.quest/
    package.json     UPM 包标识、版本和 XR 依赖
    Runtime/          Core、XR、厂商适配器、编排、渲染和 UI
    Editor/           Quest APK 和主场景构建自动化
    Shaders/          玻璃 UI、发光粒子和照片平面 Shader
    Tests/            Unity Test Runner 运行的 NUnit 编辑器测试
ProjectSettings/    Unity 6000.0 工程和构建场景引用
Tools/
  add_scene.py       为新场景配对照片和 Gaussian 模型
  fetch_assets.sh    下载未纳入 Git 的上游大型 Gaussian 二进制
  validate_project.py 离线 JSON / 包元数据 / 路径 / C# 括号平衡 / 配置校验
```

## 4. MacBook 准备步骤

### 4.1 Unity 与 Android 工具

1. 安装 Unity Hub 和 **Unity 6000.0.x**。
2. 添加 Android Build Support 模块，包含 Unity 使用的 Android SDK、NDK 和 OpenJDK。
3. 在 MacBook 上克隆本仓库。
4. 下载未纳入 Git 的 Gaussian 二进制：

```sh
cd PinchDropQuest
bash Tools/fetch_assets.sh
```

大型 `.splat`、`.sog` 二进制不纳入 Git；`fetch_assets.sh` 会保留已有本地文件，并下载缺失的上游资产。

### 4.2 创建主场景

Unity 保存时会生成 `Assets/Scenes/Main.unity`；该场景二进制不能作为手写文本提交。

1. 在 Unity 6000.0 中打开工程，等待包解析完成。
2. 执行编辑器菜单 **PinchDrop → Create Main Scene**。`MainSceneBuilder.cs` 会创建主相机、启动 GameObject、控制器 / 渲染器组件、预览 MeshFilter、照片材质和 Build Settings 场景条目，并完成序列化引用接线。
3. 把 `XR Origin placeholder` 替换为项目的 XR Origin / XR Rig 预制体，并添加 XR Ray Interactor，使手部或控制器射线可以点击按钮和操作滑杆。
4. 只有在图片追踪 Provider 可用时，再添加 AR Foundation `ARTrackedImageManager` 和参考图片库；没有 Provider 时，`QuestImageTrackingAdapter` 使用相机前方的手动回退姿态，保证捏合和揭示流程仍可运行。
5. 在 **Project Settings → XR Plug-in Management → OpenXR** 中启用 OpenXR Loader 和 Meta Quest 功能组；启用 Hand Tracking 与 Camera (Passthrough)。
6. 确认 **Build Profiles → Scenes** 中列出 `Assets/Scenes/Main.unity`。
7. 可选：从本地磁盘包安装 SplatXR，分别创建世界场景和道具场景的 SplatXR renderer，并连接到 `SplatXRBindingAdapter`。

## 5. 头显内最小操作流程

1. 启动后用左手或右手控制器射线指向“从图库选择照片”（Choose Photo），按扳机。也可看向按钮并捏合，或使用外接键盘 G 键。启动时不自动加载示例。
2. 在 Quest 系统图库中选取 JPEG/PNG；应用会在本机生成最多 115k 个前景点和额外的遮挡补点，形成具有方向和三轴尺度的 Gaussian splats，并投影到视野前方。成功后菜单隐藏，按 A 或 X 重新打开菜单。
3. 上一张、下一张切换内置照片。切换时保留当前画面，等待 AI 处理完再替换。翻页不加载大型点云，不遍历私人图库。
4. 用 +、− 或摇杆上下调节大小，点击百分比恢复 100%。也可按住左或右手柄握把键，向前推放大、拉回缩小。范围是 45%～225%。

高度和深度放置滑杆属于可选高级控制，不是 Quest 基础体验的必需操作。

## 6. 构建 Quest APK

1. 将活动平台切换到 **Android**。
2. 目标架构选择 **ARM64**。
3. 选择兼容 Quest 的 OpenXR / XR Plug-in 设置。
4. 可以通过 **File → Build Profiles → Build** 构建，也可以执行编辑器菜单 **PinchDrop → Build Quest APK**。`QuestApkBuilder.cs` 选择 Android ARM64，并把 APK 输出到 `Builds/Quest/PinchDropQuest.apk`。
5. 使用 Unity 安装，或通过 ADB 安装：

```sh
adb devices
adb install -r PinchDrop.apk
```

安装前需要开启 Quest 开发者模式，并通过 USB 或 WiFi ADB 连接头显。

## 7. 离线校验

当前沙盒不包含 Unity Editor、Android SDK/NDK、C# 编译器或 ADB，因此 APK 编译和真机验证必须在 MacBook 上完成。源码树可先运行：

```sh
python3 Tools/validate_project.py
```

脚本校验：

- `Scenes.json` 结构、唯一 ID 和引用的本地照片。
- 支持的模型 / 道具扩展名；缺失二进制属于下载前 warning。
- C# 文件大括号、圆括号、方括号平衡和 `PinchDrop` 命名空间覆盖。
- Unity 包清单和运行时 asmdef JSON。
- Android XML Manifest 解析和启动图标资源完整性。
- `add_scene.py` 的 Python 语法和编译。

NUnit 检查需在 Unity 的 **Window → General → Test Runner → EditMode** 中运行。

## 8. 已知实现边界

- **SOG v2 与 SPZ 解码**：旧版 32 字节 SPLAT 和常见 Gaussian PLY 解析已经实现。SOG v2 把量化后的位置、缩放、四元数和 SH0 数据保存在 WebP 归档图片中，仍需要 Unity / WebP 解码器，或离线归档转 PLY / SPLAT 的步骤；SPZ 依赖单独的 SPZ codec，同样仍是解码接口。
- **单图深度边界**：任意一张照片没有背面和遮挡区域信息。图库路径使用 Depth Anything V2 Small 预测相对逆深度，按 1.28 至 2.22 米的虚拟范围反投影。距离未经标定，MI-GAN 估算深度边缘后方的背景，不能恢复真实背面，大角度仍可能有空隙，适合小范围移动观察。
- **内置 Gaussian 渲染器**：图库模式按视角分桶排序，按双眼投影三维协方差并做透明度合成。旧示例仍使用 24k 预览。构建前执行 `bash Tools/fetch_assets.sh` 以获取模型和 Android 推理库。键盘 D 可用内置照片测试推理。
- **推荐 Quest 渲染器 SplatXR**：MIT Unity 工具包；其 README 标注 Quest 3 完全支持。BaseRenderer 在 PLY 转 CSV 后消费 CSV TextAsset；可见场景建议控制在约 200k splats 以内。建议从本地磁盘包安装，而不是把源码 vendoring 进本仓库。
- **照片平面覆盖层**：`PhotoSurfaceRenderer` 跟随追踪到的手机姿态，并接收纯编排输出的 peel 阶段、稳定状态和可见性。它目前是诊断 Quad；最终实现应使用 Unity 材质 / Shader，按 peel 进度显示所选照片纹理。
- **参考图片追踪**：`TrackedImagePoller` 通过反射读取 AR Foundation `ARTrackedImageManager`，并把姿态、物理宽度和参考名称转发给 `MetaImageTrackingAdapter`；后者保留上游确认延迟和平滑。没有追踪 Provider 时，`ManualForwardImageTrackingAdapter` 在主相机前方保持手机姿态，使状态机可以运行。
- **透传合成层**：`MetaPassthroughAdapter` 保持相机背景透明并切换 AR Camera Manager；后续可通过同一适配器接口添加自定义 Meta 合成层混合。
- **Quest 手势系统接入边界**：`MetaHandTrackingAdapter` 已完成 XR Hands 关节读取、左右手识别、掌心姿态、捏合/张开稳定帧防抖和抑制开关；XR Hands 子系统本身不直接暴露 Meta 系统菜单手势事件，因此系统手势自动避让需要后续通过 OpenXR/Meta 扩展或平台回调接入。菜单按钮和缩放滑杆的射线点击仍由 XR Interaction Toolkit 的手部/控制器 Ray Interactor 在 Editor 场景中接线。

不要在 `Core` 或 `Choreography` 命名空间中用厂商专属代码替换这些适配器接口。

## 9. 添加自定义场景

在仓库根目录执行：

```sh
python3 Tools/add_scene.py "my-photo.jpg" "World.sog" --id my-trip --title "我的旅行" --title-en "My Trip"
```

脚本会写入 `Assets/StreamingAssets/SceneAssets` 和 `Assets/StreamingAssets/Phone`，与 Unity StreamingAssets 加载方式保持一致。场景 ID 必须唯一；手机图片必须与注册参考图像素一致。

## 10. 许可与资产

- 原始代码和文档：PolyForm Noncommercial 1.0.0，详见 `LICENSE`。
- 四张配套照片及其配对模型、道具仅用于 PinchDrop 的非商业演示；单独复用或商业使用需要取得上游作者同意。
- 第三方声明保留在 `NOTICE` 和 `Assets/StreamingAssets/SceneAssets/SPZ-LICENSE.txt`。
- 本移植不包含 Apple ML-SHARP 代码或预训练权重。
