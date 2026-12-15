# FieldView Live 0.11 · Windows 单机版

[下载 Windows x64 安装程序](https://github.com/lsy511/FieldView-Live/raw/refs/heads/main/downloads/FieldView-Setup-0.11.exe) · [九款游戏的历史字段记录](FieldView-9.csv)

Windows x64 和 .NET Framework 4.8。使用时无需 VirtualBox 或特定计算机名。仅用于自己有权修改的离线单机游戏。启动前备份存档和游戏目录，不要载入不可信的 EXE。仅选择文件可查看静态索引，点击启动会运行该程序。

## 安装和使用

1. 如已安装旧测试版，先在 Windows 已安装的应用中卸载旧版。新版安装器默认联网下载并校验五份 Unity 依赖。网络受限时可取消勾选，之后按 [Setup.cs](Setup.cs) 的文件名、地址和 SHA-256 补齐安装目录 Guest/Offline 下的依赖。也可在安装器旁放置 Offline 文件夹供校验和复制。
2. 首页载入游戏 EXE，点击「启动游戏」。进入游戏或读档后点击「读取数值」。支持的引擎和版本才会提供实时值。Unity 可能提示安装 BepInEx 和插件，Godot 可能提示写入 override.cfg 和插件脚本。请使用干净副本，卸载工具不会还原游戏目录。部分 Electron 游戏启动时会开启本机调试端口。
3. 在数值修改或变量开关中选择一项，核实当前值和所属对象再写入。绿色分类和 ≈ 标签是推测。右键可指定游戏日文原文。修改可能被自动保存。
4. 翻译页支持文本对照、批量翻译和游戏词典。以 EXE 完整路径区分游戏，移动前先导出。支持的 Unity 游戏可采集界面和替换原文，地图为坐标投影。翻译可手动导入 CSV / JSON。可选 Codex 功能需自行安装 CLI 并登录，发送文本会使用个人账号额度，模型可用性取决于账号。
5. 退出程序后，从开始菜单、Windows 设置或安装目录 Uninstall.exe 卸载。保留个人译文和词典。

## 版本验证

在独立虚拟机中使用缓存依赖验证安装、自动退出、单个桌面快捷方式和卸载。模拟程序验证首页启动、常用项排序、搜索、开关和日文标签。没有重新测试全部游戏、在线依赖下载或账号翻译。部分 Unity Mono、IL2CPP、Godot 和 Electron 项目需要专门适配。历史记录不代表其他版本可用。

安装包 SHA-256 `8B2E42A7C8C50D74E7229877765DAD8EBDB88A101B02CD60F077DCC35B05671B`

## 构建

在独立 Windows 开发虚拟机使用 build.ps1，需 Roslyn、.NET Framework 4.8、Mono.Cecil 0.11.6 及对应的 Unity 和 BepInEx 引用。开发脚本保留隔离环境检查。桌面程序和安装器没有此限制。发布包沿用已有游戏插件及 Mono.Cecil 和许可证，未包含游戏程序、存档、模型凭据或 Unity 依赖压缩包。
