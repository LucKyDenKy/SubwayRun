# 轨道疾行 1.0.0 · 开发与构建

## 工程入口

使用与 ProjectSettings/ProjectVersion.txt 一致的 Unity 6000.7.1f1 打开包含 Assets、Packages、ProjectSettings 的工程根目录。Windows x64 使用 Mono、URP 17.7.0 和 Input System 6.7.0。具体版本由 Packages/manifest.json 和 packages-lock.json 固定。初次打开需生成 Library。工程未打包 Unity 编辑器、机器缓存、个人进度、参考视频或旧版本。

场景入口为 Assets/Scenes/SampleScene.unity。场景提供相机、光照、音频监听器和全局后处理，场景加载后 TrainingRun.Boot 自动创建运行时根对象。编辑模式下看不到完整的程序化赛道，进入 Play 后即可看到。中文字体由操作系统提供。

## 构建和分发

在编辑器选择 Build → Windows x64。或关闭该项目的编辑器窗口，在工程根目录的 PowerShell 中运行下列命令，按实际安装路径调整 Unity.exe。

```powershell
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
$job = Start-Process $editor -ArgumentList "-batchmode -quit -projectPath `"$PWD`" -buildTarget Win64 -executeMethod WindowsBuild.Run -logFile `"$PWD\build.log`"" -Wait -PassThru
if ($job.ExitCode -ne 0) { throw 'Unity build failed' }
.\Tools\Package.ps1 -Kind Win64
.\Tools\Package.ps1 -Kind Source
```

Unity 生成 Builds/Windows/SubwayRun.exe。使用干净的输出目录，避免把上次手工放入的文件打包。Package.ps1 输出到 Releases，若存在同名包，请用 -Output 指定新的项目子目录。脚本排除 Unity 标注不可分发的备份目录，并通过 SHA-256 逐文件验证 ZIP。解压后须保留整个目录。版本号由 Assets/Editor/WindowsBuild.cs 和 Tools/Package.ps1 同步维护。版本以 Application.version 为准，Windows 属性里可能显示 Unity 播放器的引擎版本。

## 模块与数据流

| 文件，路径相对 Assets/Runner | 职责 |
| --- | --- |
| TrainingRun.cs、Stride.cs | 读取键盘，按最长 8 毫秒的步长推进控制器，用落地事件驱动手臂和镜头。 |
| Route.cs | 通过路线编号、段序号和前一段出口生成 116 米路段。四段轮转，障碍物共 96 个复用槽位。Guide 与 HazardAt 决定可通过路线。变更时同步验证金币和提示。 |
| Yard.*.cs | 轨道、高架桥、远景、列车、手套和道具的程序化几何。城市每 864 米循环，树叶按距离切换细节。静态网格上传后释放可读副本，列车主体保留读访问供几何检查。 |
| PickupLine.cs、RunRewards.cs | 收集、计时、积分、外观价格以及存档读写。结算具有防重复机制。 |
| Lobby.cs、LobbyView.cs、Options.cs、GraphicsPanel.cs、RewardHud.cs | 菜单状态、中文界面、输入重映射、图形档位和局内提示。 |
| RunAudio.cs、ListenerCapture.cs | 实时碰撞和接触音、环境音混合、验证模式中的游戏监听器采样。 |
| RouteVerification.cs | 键盘模拟、连贯性检查、画面采样、实际渲染和压力测试。 |

Assets/Resources 下的 Yard.shader 和 Canopy.shader 负责材质及植被。Terminus.wav、Airflow.wav 和 Wheelset.wav 为本项目通过 Sound 生成并处理的菜单音乐、风声和轮轨声。图标原图 TransitMark.png 已包含。需要修改图标时可编辑 Tools/DrawIcon.ps1 并在 Windows PowerShell 中重新生成，再构建。

## 验证

在可写的测试副本目录中运行。每次只启动一个测试实例并等待退出。使用 -verifyRun 启用独立测试数据。示例命令如下。

```powershell
$exe = (Resolve-Path .\Builds\Windows\SubwayRun.exe).Path
$p = Start-Process $exe -ArgumentList "-verifyRun -metroShots -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile `"$PWD\checks.log`"" -Wait -PassThru
$p.ExitCode
```

将 -metroShots 换成 -verifyLobby 可验证外观、存档和重跑，换成 -qualityBench 可按高、平衡、性能依次跑固定场景，换成 -endurance 可连续渲染 600 秒。不要同时传多个模式。退出码 0 表示通过。截图写在 EXE 同级。-verifyDisplay 是独立的显示模式检查，单独使用。检查日志中的 FAIL、异常和退出码。正式游玩请直接启动，不加测试参数。

## 数据兼容

保持公司和产品标识 SubwayRun 不变。进度文件 runner-v2.json 与 .bak 位于 Application.persistentDataPath。仅读取进度时不会写入旧档。有效结算和确认装备都会触发保存。若两个新版文件都不存在，可导入 v1 的余额、最佳分数、最远距离和总局数。若主文件异常，优先加载同版本备份。两份均损坏时阻止覆盖。增加外观时保留原物品编号和所有权位，避免旧装备错位。偏好设置由 PlayerPrefs 保存。

玩家说明见 [README.txt](README.txt)，本次实测见 [Validation.md](Validation.md)。
