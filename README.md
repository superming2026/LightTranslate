# 轻译 LightTranslate

Windows 桌面中英互译工具。在聊天输入框输入文字后按 F8，译文直接替换草稿，鼠标附近显示回译。发送由你决定。

## 下载与使用

[下载 Windows 1.1.1 Beta](https://github.com/superming2026/LightTranslate/raw/refs/heads/main/dist/LightTranslate-Windows-1.1.1-beta.zip) · [发布记录](https://github.com/superming2026/LightTranslate/releases)

1. 完整解压到固定文件夹，双击 `LightTranslate.exe`。
2. 首次点击「一键配置」，联网下载并校验约 177 MB 的组件。配置完成后可离线使用，无需 API 密钥或 Chrome。
3. 收起到托盘，在输入框按 F8。快捷键被占用时查看配置中心显示的按键。
4. 双击托盘绿色「译」，可勾选开机自动启动。默认关闭。

适用于 Windows 10/11 x64，需 .NET Framework 4.8 和 VC++ x64 运行库。程序未签名。微信兼容模式已在微信主窗口测试整段纯文字翻译和恢复，暂不支持局部选区、图片或附件。其他输入框的兼容性取决于其编辑接口。回译仅供核对，金额、时间和人名请自行确认。

短句浮窗显示 5 秒，较长内容显示 8～12 秒。鼠标移入暂停倒计时。微信兼容模式会临时使用剪贴板并尝试恢复原内容。

## 源码与许可

源码位于 `Source`。在 Windows PowerShell 中进入该目录运行 `.\build.ps1`。项目采用 MIT 许可，见 LICENSE。下载的第三方运行组件和模型适用各自许可，来源和校验值见 `Source/Packages.cs`。模型来自 Argos Translate / OPUS-MT。

旧版仍可在发布记录中找到。问题请提交至 [Issues](https://github.com/superming2026/LightTranslate/issues)。
