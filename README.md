# Codex Glass 0.2 · Windows x64

让 Codex 浮在其他窗口上方，单击右键切换操作对象。上下两种模式可以分别设置不透明度。适合一边查看 Codex 回答，一边操作网页、编辑器或文档。

[下载 Windows 便携程序](https://github.com/nemuritotonou-byte/CodexGlass/raw/refs/heads/main/plugins/codex-glass/CodexGlass.exe) · [SHA-256](plugins/codex-glass/SHA256.txt) · [下载插件及完整源码](https://github.com/nemuritotonou-byte/CodexGlass/archive/refs/heads/main.zip)

非 OpenAI 官方项目。面向 Windows 11 x64 的商店版 Codex，需与 Codex 在同一交互式桌面上运行。程序未做代码签名，可先审查源码并自行构建。

## 开始使用

1. 将记事本或浏览器放到 Codex 后面，显示要控制的 Codex 窗口。多个 Codex 窗口同时打开时，助手选择最靠前的可见主窗口。
2. 双击 `CodexGlass.exe`。新用户默认不透明度为 85% 和 30%。需要看清下层视频或图片时，把第二条滑块调至 **0%**。
3. 可勾选 **增强文字、代码和按钮清晰度**。点击 **开启并收起**，随后在 Codex 窗口范围内右击。绿色提示代表操作下层，蓝色提示代表操作 Codex。0% 时不显示下层提示，以免遮挡画面。
4. 下层模式可直接点击不同窗口。再次右击回到 Codex。切换时会请求键盘焦点，具体插入点由应用决定。首次输入前请检查光标位置。

| 操作 | 效果 |
| --- | --- |
| 单击右键 | 在目标窗口区域内切换。窗口外不拦截 |
| Shift + 右键 | 放行原应用的组合右键，部分应用会打开扩展菜单 |
| Ctrl + Alt + T | 备用切换。进入穿透时鼠标须位于 Codex 范围内 |
| **Ctrl + Alt + R** | **停用并尝试恢复原窗口属性** |
| 双击托盘图标或再次启动 | 打开面板，当前模式的修改即时生效 |
| 恢复并退出 | 撤销窗口改动，关闭助手 |

## 透明与画质

- 普通模式调节整窗不透明度。实验增强功能默认关闭。启用后，Windows Graphics Capture 只采集所选 Codex 窗口，在本机内存中按背景主色提取高对比文字、彩色代码和控件，并绘制不可交互的前景层。系统可能显示捕获边框。
- 该方法无法逐个识别界面元素。低对比度控件、非中性主题、图片、阴影和快速滚动可能出现误差或短暂重影。高分辨率下会增加 CPU 和 GPU 占用，卡顿时可关闭增强。超过 1200 万像素或不支持捕获时会尝试退回普通模式。
- 下层不透明度高于 0% 时，Codex 会与下方画面混合。设为 0% 会隐去 Codex 并停止增强图层，保留切换区域。在下层画面出现后可按原样查看。助手不调节音量、音频输出设备、下层应用的透明度或分辨率。播放器仍可能根据自身焦点策略暂停或改变音量。

## 安装为本地 Codex 插件

只使用便携程序可跳过本节。插件提供打开设置和恢复窗口的技能入口，实际右键和透明度功能由同一个 Windows 助手完成。无需启动网络服务。

下载完整源码，解压至固定目录，在包含 `.agents` 的根目录运行以下命令。需要已安装并可调用的 Codex CLI。

```powershell
codex plugin marketplace add .
codex plugin add codex-glass@codex-glass-tools
```

刷新插件目录或重启桌面客户端。可以在 Codex 里请求“打开 Codex Glass 透明度设置”或“停用 Codex Glass，恢复正常窗口”。插件执行本地程序时可能需要桌面权限。仅安装不会改变右键行为。卸载前请先恢复并退出助手。

```powershell
codex plugin remove codex-glass@codex-glass-tools
codex plugin marketplace remove codex-glass-tools
```

## 安全与故障恢复

- 不修改 Codex 安装文件，不启动调试端口，不添加登录任务，不发送模拟点击，不监听键盘文本。运行时无需联网。插件下载和 Codex 自身的网络活动另计。
- 启用期间使用系统低级鼠标钩子，过滤目标区域的右键手势。普通右键拖动会被拦截。助手不记录鼠标轨迹、不保存或上传捕获画面。配置仅含两个数值和增强开关，保存在 `%LOCALAPPDATA%\CodexGlass\settings.json`。首次可读取旧版同目录配置。
- 启用前检查紧急恢复键。焦点请求失败时尝试撤销。管理员窗口、独占全屏、系统安全桌面、其他置顶工具或特殊控件可能影响切换。Codex 最小化时暂停响应，关闭或重建后需重新启用。
- 独立同名进程在主程序意外退出后尝试恢复原窗口。若两者同时关闭或恢复失败，请重新启动 Codex。保持普通用户权限即可。

## 构建与测试

在 Windows 11 x64 上使用系统 .NET Framework 4.x 编译器、WinMetadata 和 Direct3D 11。先退出助手，在项目根目录运行下列命令。打包命令会用本次构建更新插件目录中的程序和校验值。

```powershell
.\build.ps1
.\tests\run.ps1
.\package.ps1
```

可选桌面测试会短暂显示窗口。运行前请先停用助手并保存工作。

| 命令 | 检查内容 |
| --- | --- |
| `.\tests\integration.ps1 Optics` | 用自建黑白条纹窗比较 0% 和 30% 下的可见像素 |
| `.\tests\integration.ps1 FrameTest` | 自建色块窗的单窗口捕获及前景图层 |
| `.\tests\integration.ps1 Desktop` | 临时调整真实 Codex，在独立静音测试窗间切换并检查焦点、音频时钟、音量及恢复 |

桌面集成测试通过内部切换方法发起，不模拟用户输入。音频时钟与音量检查无法证明所有播放器都不会丢帧、静音或降质。
