# LightTranslate · 轻译

Press **F8** in a Windows text field to translate between Chinese and English. The translation replaces your draft. A small window translates it back so you can check the meaning before you send.

[Download for Windows x64](https://github.com/superming2026/LightTranslate/raw/refs/tags/v1.0.1-beta.1/dist/LightTranslate-Windows-x64-1.0.1-beta.1.zip) · [中文说明](README.md) · [Report an issue](https://github.com/superming2026/LightTranslate/issues)

## Try it

1. Use Windows 10 or 11 x64 with .NET Framework 4.8 and desktop Google Chrome 138+ with the Translator API enabled. Exit any earlier copy using the green tray icon.
2. Extract the ZIP and open `LightTranslate.exe`. The interface is in Chinese. Click **准备中英语言包** to download the language pack. If Chrome requests another click, choose **启用回译** to enable back-translation.
3. Wait for **已就绪**. Click the practice box and press **F8**. Check the popup and click **恢复原文** to restore the original. If F8 is taken, use the shortcut shown in the window.
4. Minimize the engine window and keep it open. Type or dictate into a supported input field. Select a phrase to translate just that part, or leave it unselected to translate the whole field. Pause typing while it works. You decide when to send.

## Why translate back?

“这款产品有库存，明天可以发货。” means the item **can ship** tomorrow. During a self-test, Chrome translated it as “This product is in stock and will be shipped tomorrow.” That wording makes a stronger promise. Check commitments, numbers and dates before sending.

![Chinese back-translation popup with example text](docs/preview.png)

## Before using the beta

Chrome manages the on-device models. Initial setup needs internet access. After setup you can translate offline without an API key. The app passes text to a local Chrome window over the loopback interface. It does not keep a translation log or fall back to a cloud translation service.

The Windows executable is unsigned. It uses UI Automation, simulated keystrokes and temporary clipboard access. Use plain text and test with non-sensitive examples first. Custom controls, elevated apps and remote desktops may not work. Rich formatting may be lost. Restoring a translated selection depends on the target application's undo support. Limit each request to 1,600 characters and 36 lines. Double-click the green tray icon to reconnect if the engine window closes.

## Build and test

Run `.\Source\build.ps1` in Windows PowerShell from the repository root. The executable is built in `Source`. With Node.js 22+ installed, run `.\Source\build.ps1 -test` for simulated translation, startup, bridge and Windows control tests. Real translations and cross-app replacement require separate testing.

When reporting a problem, include your Windows, Chrome and target app versions and a made-up example that reproduces the issue. Do not include private messages or credentials.

[MIT License](LICENSE) © 2026 superming2026. Chrome and its models are supplied separately.
