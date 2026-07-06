````markdown
<div align="center">
  <img src="src/SnipTex/Assets/SnipTex.png" width="128" alt="SnipTex icon">

# SnipTex

A lightweight Windows tool for converting math screenshots into Obsidian-ready Markdown and LaTeX.

将数学截图转换为 Obsidian Markdown 与 LaTeX 的轻量 Windows 工具。

[中文](#中文) · [English](#english)
</div>

---

## 中文

### 功能

- 使用 Windows 截图工具选取数学公式或教材内容
- 调用兼容的 Qwen OCR API 识别图片
- 输出适用于 Obsidian 的 Markdown 与 LaTeX
- 自动区分并规范行内公式与块级公式
- 自动将识别结果复制到剪贴板
- 使用 Windows Credential Manager 保存 API Key
- 支持单次请求和每月费用限制
- 支持编辑完整的转换提示词
- 支持自定义快捷键和开机启动

### 系统要求

- Windows 10 或 Windows 11 x64
- 阿里云百炼 Model Studio API Key
- 兼容 OpenAI Chat Completions 格式的 OCR 接口

### 安装

1. 打开 [GitHub Releases](https://github.com/HetongLin/SnipTex/releases)。
2. 下载最新的 `SnipTex-*-win-x64.exe`。
3. 运行安装程序。
4. 按照安装向导完成安装。

> 当前安装包尚未进行代码签名，Windows SmartScreen 可能显示安全提示。继续安装前，请确认文件来自本仓库的 Releases 页面。

### 使用方法

1. 从系统托盘打开 SnipTex Settings。
2. 填写 API Endpoint、Model 和 API Key。
3. 复制一张测试图片，然后点击 `Test Clipboard`。
4. 测试成功后点击 `Save`。
5. 按下默认快捷键 `Alt+Shift+X`。
6. 使用 Windows 截图工具框选公式或教材内容。
7. 等待识别完成，然后直接粘贴到 Obsidian。

识别成功时，结果会静默复制到剪贴板。

识别失败时，SnipTex 会显示 Windows 通知并提供重试操作。

### 隐私

SnipTex 只会上传你主动截图或选择的剪贴板图片。

- 图片会发送到你配置的 OCR API 服务
- API Key 保存在 Windows Credential Manager
- SnipTex 不会将截图或识别结果保存到本地文件
- 本地只保存设置和用量统计

请同时阅读所使用 API 服务商的隐私政策。

### 开发

需要安装 .NET 10 SDK。

运行测试：

```powershell
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
```

构建程序：

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
```

构建完成后，自包含程序会生成到：

```text
artifacts/publish/win-x64
```

安装包使用 `installer/SnipTex.iss` 和 Inno Setup 生成。

### 项目结构

```text
src/          程序源码
tests/        自动测试
docs/         产品与实施文档
scripts/      测试和构建脚本
installer/    Inno Setup 打包配置
artifacts/    本地生成的程序与安装包
```

### 许可证

本项目采用 [MIT License](LICENSE)。

---

## English

### Features

- Capture formulas and textbook content with the Windows Snipping Tool
- Recognize images using a compatible Qwen OCR API
- Generate Obsidian-ready Markdown and LaTeX
- Automatically normalize inline and display math
- Copy recognition results directly to the clipboard
- Store API keys in Windows Credential Manager
- Enforce per-request and monthly cost limits
- Support a fully editable conversion prompt
- Support a configurable hotkey and Windows startup

### Requirements

- Windows 10 or Windows 11 x64
- An Alibaba Cloud Model Studio API key
- An OCR endpoint compatible with OpenAI Chat Completions

### Installation

1. Open [GitHub Releases](https://github.com/HetongLin/SnipTex/releases).
2. Download the latest `SnipTex-*-win-x64.exe`.
3. Run the installer.
4. Follow the installation wizard.

> The installer is currently unsigned. Windows SmartScreen may display a warning. Verify that the file comes from this repository's Releases page before continuing.

### Usage

1. Open SnipTex Settings from the system tray.
2. Configure the API endpoint, model, and API key.
3. Copy a test image and select `Test Clipboard`.
4. Select `Save` after the test succeeds.
5. Press the default hotkey `Alt+Shift+X`.
6. Capture a formula or textbook region.
7. Wait for recognition, then paste directly into Obsidian.

Successful recognition is copied silently to the clipboard.

Failed recognition displays a Windows notification with a retry action.

### Privacy

SnipTex uploads only images that you explicitly capture or select from the clipboard.

- Images are sent to the OCR endpoint you configure
- API keys are stored in Windows Credential Manager
- Screenshots and recognized text are not stored locally by SnipTex
- Only settings and usage statistics are stored locally

Please also review the privacy policy of your API provider.

### Development

Install the .NET 10 SDK.

Run tests:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
```

Build the application:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
```

The self-contained application is generated under:

```text
artifacts/publish/win-x64
```

The installer is built with Inno Setup using `installer/SnipTex.iss`.

### Project Structure

```text
src/          Application source code
tests/        Automated tests
docs/         Product and implementation documents
scripts/      Test and build scripts
installer/    Inno Setup packaging configuration
artifacts/    Locally generated builds and installers
```

### License

This project is licensed under the [MIT License](LICENSE).
````