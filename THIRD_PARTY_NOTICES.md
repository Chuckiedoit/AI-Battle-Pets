# Third-party notices · 第三方声明

## Runtime

The portable program targets Windows x64 and the installed Microsoft .NET Framework 4.8 runtime. The build references the system libraries mscorlib, System, System.Core, System.Drawing, System.Windows.Forms, System.Net.Http, System.Web.Extensions and System.Xml. Platform calls use Windows components such as User32, GDI32, Kernel32, WinTrust and Advapi32. The user supplies the OS and runtime under Microsoft's applicable terms. No redistributable runtime, provider SDK, NuGet binary, JavaScript dependency or native third-party DLL is bundled.

The interface requests installed Microsoft YaHei UI and Segoe UI fonts and can use Windows fallback fonts. No font file is copied. See [Microsoft's Windows font redistribution FAQ](https://learn.microsoft.com/en-us/typography/fonts/font-faq). Rendered previews use the system fonts already present on the test machine.

The optional weekly reading uses a separately installed, signed OpenAI Codex Windows client under its own terms. No CLI binary or account data is bundled.

## Development and CI

The source build uses Windows PowerShell, the Windows .NET Framework C# compiler and Git. The workflow references [actions/checkout](https://github.com/actions/checkout/blob/3d3c42e5aac5ba805825da76410c181273ba90b1/LICENSE) and [actions/upload-artifact](https://github.com/actions/upload-artifact/blob/cf430e030ddbb5b0abf93d22962f4752f3646cd9/LICENSE). Both actions are MIT-licensed upstream and pinned to commits in the workflow. Their code is fetched by GitHub runners and is absent from the application and portable archive. Re-evaluate notices if vendoring any dependency.

## Service names and content

OpenAI, Anthropic, Gemini, Google, DeepSeek, xAI, OpenRouter, Ollama, GitHub, Windows and other product names identify compatible services or platforms. Marks belong to their respective owners. No affiliation or endorsement is implied. No logos, model weights or provider services are supplied. Use of an API or local model is subject to its own terms.

The original installation's third-party animation collection and character images are excluded, together with its native messaging and browser components. Project artwork and its pending review status appear in [ASSET_LICENSES.md](ASSET_LICENSES.md).

## 中文说明

程序使用本机已安装的 Windows、.NET Framework 和系统字体，不再分发运行时、字体文件、服务商 SDK、旧版特效或旧版扩展。两项 GitHub Actions 仅用于构建，采用上游 MIT 许可，其代码未随本程序打包。服务商名称用于兼容性说明，各服务和本地模型仍适用各自条款。第三方工具的许可不会自动授予本项目 MIT 许可。
