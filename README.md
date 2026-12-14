# FieldView Live

Windows 单机游戏实验工具。选择游戏主程序，先浏览静态索引，再在独立虚拟机里启动游戏、读取数值并确认写入。界面提供中文字段名和新值回读。

## 0.5 翻译与地图

仅用于已配置的 GAMELAB VirtualBox 虚拟机，关闭旧工具后将 Guest 文件夹内容复制到虚拟机桌面 FieldView 文件夹，保留 Offline。游戏测试前保存快照。

选择 Unity 游戏，打开「翻译 / 二维地图」，提取文本或勾选采集界面。点击「导出原文」生成空白译文模板，或「导出对照表」保留现有译文。可使用 UTF-8 CSV（原文、译文或简体中文）或 JSON 数组（original、zh）。请保留标签、占位符、换行和原文，CSV 中的游戏文字应按纯文本处理。

点击「加载译文」合并有效译文并开启替换。相同原文使用相同译文，空译文不覆盖。取消「替换原文」可关闭，重启游戏可恢复。运行时改写支持的 Unity 文本控件，部分字体、图片、动态文本和压缩资源不支持。关闭翻译窗口后保留主程序运行。

Host 是可选的独立翻译助手，仅在宿主机运行，不需要共享账号或填写密钥。需要 PowerShell 7.1+ 和官方 Codex CLI。双击 Translate-FieldView.cmd，按提示用自己的账号登录，选模型和导出的 JSON 文件。仅在确认后分批发送未翻译原文给模型服务，受账号权限和额度限制。超过 2000 字符的单条跳过。结果保存为新的 .zh-xxxxxxxx.json，传回虚拟机并加载。文件传输由用户自行控制，无需开启共享目录。



二维地图按坐标投影场景对象，玩家和事件按名称或标签推测。0.5 已用样本验证 CSV / JSON 合并和替换开关，登录助手未完成端到端验证。

## 使用范围

| 引擎 | 可用功能 | 约束 |
| --- | --- | --- |
| Unity Mono | 读取程序集的数值字段。插件提供目标帧率，部分配置支持金币和角色参数 | 需要 BepInEx 5 x64 |
| Unity IL2CPP | 筛选 v29/v31 元数据字段名。插件对特定数据模型读取金币、体力或流程变量 | 需要 BepInEx 6 IL2CPP x64，首次生成接口可能耗时数分钟 |
| Electron | 对支持的 f 对象、TyranoScript 变量和文本设置提供读写 | 需运行时允许本地调试连接 |
| Godot 4 | 读取内嵌 PCK v3/v4 脚本路径，通过插件调整帧率上限和主音量 | 需要项目支持 override.cfg 和自动加载脚本 |

仅用于有权测试的本地离线游戏。未适配 RPG Maker、联机游戏或反作弊环境。引擎识别和字段名索引不能证明可以修改。插件只显示当前场景中可用的值，可能包含界面、临时变量和多个同名实例。

## 0.3 样本验证

以下为虚拟机内的实际改值和恢复记录。每行代表一个样本。测试核对了对应的运行时变量或引擎设置，未逐项验证场景切换、持久化或所有界面显示。

| 平台 | 检查项 | 原值 → 写入 → 还原 |
| --- | --- | --- |
| Electron | f.money | 30000 → 30120 → 30000 |
| TyranoScript | config.chSpeed | 30 → 31 → 30 |
| Unity IL2CPP | AccountData.NowMoney | 200 → 201 → 200 |
| Unity IL2CPP | PlayerData.gold | 500 → 501 → 500 |
| Unity IL2CPP | NowMoney.Value | 0 → 1 → 0 |
| Unity Mono | 目标帧率 | -1 → 60 → -1 |
| Unity Mono | ScenarioParameter.money | 0 → 1 → 0 |
| Godot 4.7 | 帧率上限 | 0 → 60 → 0 |
| Godot 4.6 | 帧率上限 | 30 → 60 → 30 |

两款 Godot 测试使用无画面模式，未验证图形渲染。无画面模式下可在工具中读取引擎设置，退出需要在来宾内结束游戏进程。Unity Mono 的 -1 和 Godot 的 0 为各自引擎的默认帧率选项。TyranoScript 的文字间隔可能在下一句对话生效。

## 安装与测试

1. 在 VirtualBox 新建独立 Windows x64 虚拟机，在 Windows 设置中将来宾计算机名称设为 GAMELAB，重启后建立干净快照。使用本地账户，关闭网络、共享目录、拖放及共享剪贴板。只向来宾复制游戏副本和工具。程序会检查计算机名与 VirtualBox 产品名，这项检查本身不提供隔离。
2. 在来宾内完整解压 Release 中的 zip。使用可写的普通目录，保留同目录的插件、脚本和 Mono.Cecil.dll。程序不需要管理员权限。
3. Unity 先按下方说明准备框架。关闭已有游戏进程，打开 FieldViewLive.exe，选择或拖入游戏主程序。点击启动游戏并确认是否安装插件。Godot 会在来宾游戏目录添加 override.cfg 和 FieldViewLive.gd，遇到已有不同配置会停止。Electron 启动期间会开放临时本地调试端口，请不要同时运行其他不受信任的程序。
4. 等待加载，进入存档或实际场景，点击读取数值。按字段名、中文名称或数值筛选，选择一项，输入新值并确认。先做很小的改动。读数过期时刷新再试。帧率是引擎目标设置，实际帧率会受垂直同步和硬件影响。
5. 测试完恢复原值，关闭游戏，回滚虚拟机快照。游戏可能自动保存，勿使用唯一存档。遇到读写超时需重新核对值。

## Unity 离线准备

可以自行安装框架，或将下列压缩包放在工具旁的 Offline 文件夹，工具会在来宾内校验 SHA-256 并征求安装确认。将框架包分别命名为 Mono.zip、IL.zip，Unity 库保留原名。自动安装仅适用于干净的 Windows x64 游戏副本。IL2CPP 库已配置 2021.3.8、6000.0.40 和 6000.0.60。程序不会连接外网下载依赖。

- Mono 使用 [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) 的 win_x64 版本。
- IL2CPP 使用 [BepInEx 6 构建 793](https://builds.bepinex.dev/projects/bepinex_be) 的 Unity.IL2CPP-win-x64 版本。另从 https://unity.bepinex.dev/libraries/ 下载对应 Unity 编辑器版本的 zip，例如 6000.0.60.zip。原名放进游戏副本的 BepInEx/unity-libs/，保持压缩状态。
- 在来宾游戏副本根目录解压对应框架。不要混用两个版本或覆盖现有模组。工具得到确认后会将对应 DLL 放到 BepInEx/plugins。框架和 Unity 库不随包分发。不同游戏版本可能需要重新适配。

## 源码

- Live.cs 是 Windows Forms 界面和适配器。Bridge.cs 是 Unity 插件。FieldViewLive.gd 是 Godot 自动加载脚本。
- 在隔离开发环境编译，见 build.ps1。需要 .NET Framework 4.8、Roslyn 4.12、Mono.Cecil 0.11.6 和对应 Unity/BepInEx 程序集。仅引用本地程序集，勿提交游戏文件和运行日志。
- Release 含 Mono.Cecil 及其许可证。无游戏程序、游戏资源、存档或第三方游戏框架。