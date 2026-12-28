# 轻译 · LightTranslate

在 Windows 输入框里写中文，按 **F8** 换成英文。右下角会显示英文重新翻回的中文，方便你在发送前核对意思。英文也能翻成中文。

**[下载 Windows 免安装版](https://github.com/superming2026/LightTranslate/raw/refs/tags/v1.0.1-beta.1/dist/LightTranslate-Windows-x64-1.0.1-beta.1.zip)**　·　[版本说明](https://github.com/superming2026/LightTranslate/releases/tag/v1.0.1-beta.1)　·　[English](README.en.md)　·　[反馈问题](https://github.com/superming2026/LightTranslate/issues)

Windows 10 / 11 x64　·　Chrome 138+　·　下载语言包后可离线使用　·　无需 API 密钥

## 试试这句话

| 步骤 | 输入框与浮窗 |
| --- | --- |
| 输入中文 | 这款产品有库存，明天可以发货。 |
| 按 F8 后 | This product is in stock and will be shipped tomorrow. |
| 中文回译 | 该产品有货，明天发货。 |

这次自检里，“明天**可以**发货”变成了“明天**会**发货”。如果还没确定发货时间，发给客户之前就要再改一下。这也是轻译把回译放在你眼前的原因。

下图是回译浮窗的界面示例，使用固定测试文字。

![轻译回译浮窗，包含恢复原文、重新翻译和关闭按钮](docs/preview.png)

## 第一次使用

1. 下载上方的 Windows 压缩包，解压后双击 `LightTranslate.exe`。从旧版升级时，请先右键托盘里的绿色「译」，退出旧程序。
2. 首次联网点击「准备中英语言包」。如果出现「启用回译」，再点一次。两个翻译方向自检通过后，窗口会显示「已就绪」。
3. 在安全练习区点击一句话，按 **F8**。检查原地替换和回译，再试一下「恢复原文」。笔记本可能要按 **Fn + F8**。若快捷键被占用，以轻译窗口显示为准。
4. 最小化并保留 Chrome 引擎窗口。回到聊天框打字或完成语音输入，按同一个快捷键翻译。只想翻一句时先选中它，没选中时会处理整个可读取的输入框。

轻译不会替你按发送键。请等替换完成再编辑。若关闭了引擎窗口，双击托盘「译」重连。

## 测试版使用边界

- 需要 .NET Framework 4.8 和支持本地翻译的桌面版 Google Chrome。Chrome 管理语言包，首次下载和重新下载需要联网。程序本身未做商业代码签名。
- 以普通纯文本框为主。自绘聊天框、富文本、远程桌面、管理员权限窗口可能无法读写。请用无敏感内容的短句先试。每次限 1600 个字符、36 行。
- 通过 Windows 辅助功能读取文字，使用模拟按键或剪贴板写回。程序会尝试还原普通文本剪贴板。部分选区的恢复依赖原软件的撤销功能。富文本格式可能丢失。
- 文字通过本机回环地址传给 Chrome 的本地翻译功能。轻译没有云端翻译后备服务，不主动保存翻译历史。其他软件、语音输入法和剪贴板工具有各自的设置。
- 回译只能辅助核对。请特别确认数字、币种、否定词和承诺措辞。不同模型版本的结果可能不同。

## 查看源码与反馈

在 Windows PowerShell 中进入项目目录，运行 `.\Source\build.ps1`，生成 `Source\LightTranslate.exe`。安装 Node.js 22 或更高版本后可运行 `.\Source\build.ps1 -test`，测试模拟翻译、连接、超时和 Windows 输入框读取。实际的翻译效果和写回兼容性需要单独验证。

[提交反馈](https://github.com/superming2026/LightTranslate/issues/new) 时，请写明 Windows、Chrome、目标软件版本，以及在练习区能否复现。请用虚构例句，避免上传聊天记录、个人信息或密钥。

[MIT License](LICENSE) © 2026 superming2026。Chrome 和语言包由浏览器提供，未包含在发布包中。
