<div align="center">

<img src="docs/images/logo.png" width="96" alt="LLM Kıyas logo" />

# LLM Kıyas

**One prompt · three models · side-by-side comparison**

A Windows desktop app that sends the same question to three different large language models (LLMs) **at the same time**,
streams their answers **live** next to each other and compares them by speed, tokens and cost.

C# · .NET 10 · WPF (MVVM) · *Kıyas* is Turkish for "comparison"

[![Build and Test](https://github.com/egejpg/LLMKiyas/actions/workflows/build.yml/badge.svg)](https://github.com/egejpg/LLMKiyas/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Language](https://img.shields.io/badge/UI-T%C3%BCrk%C3%A7e%20%7C%20English-E30A17)

🇹🇷 [Türkçe](README.md) · 🇬🇧 **English**

</div>

![Main window (English, dark theme)](docs/images/en-main-dark.png)

---

## Contents

- [Features](#features)
- [Quick start](#quick-start)
- [Connecting to free models (5 minutes)](#connecting-to-free-models-5-minutes)
- [Supported providers](#supported-providers)
- [Usage](#usage)
- [Screenshots](#screenshots)
- [Project structure](#project-structure)
- [Tests](#tests)
- [Security and privacy](#security-and-privacy)
- [Troubleshooting](#troubleshooting)
- [Known limitations](#known-limitations)
- [License](#license)

The detailed guides are in Turkish: [Installation](docs/KURULUM.md) · [User guide](docs/KULLANIM.md) · [Architecture](docs/MIMARI.md).
Everything you need to get started is on this page.

---

## Features

| | Feature | Description |
|---|---|---|
| ⚡ | **Parallel, live answers** | The prompt goes to three models at once; answers stream in word by word. |
| 🔌 | **8 providers, one UI** | Google Gemini, Groq, Ollama (local), OpenRouter, OpenAI, DeepSeek, Anthropic Claude, LM Studio (local). |
| 📊 | **Performance metrics** | Time to first token, total time, input/output tokens, generation speed (tokens/s) and estimated cost. |
| 🏅 | **Automatic badges** | "Fastest", "First reply" and "Cheapest" are marked after every comparison. |
| ✍️ | **Formatted answers** | Markdown in answers is rendered: **bold**, *italic*, headings, lists, code blocks, tables, quotes and links. It formats live while streaming and can be turned off in Settings. |
| 🧠 | **Reasoning** | The thinking text of reasoning models is shown in a separate, collapsible section. |
| 🎛️ | **Parameters** | System prompt, temperature, max tokens and timeout. |
| 🔐 | **Secure key storage** | API keys are encrypted with Windows DPAPI and never written to the code or project folder. One-click "Test". |
| 🗂️ | **History** | Every comparison is saved to a local SQLite database: search, reload, re-run, delete. |
| 📤 | **Export** | Markdown, HTML (a styled report page) and CSV (Excel-friendly). |
| 📝 | **Prompt templates** | 12 built-in test prompts (coding, logic, translation, summarizing, JSON…) plus your own. |
| 🌐 | **Türkçe / English** | The UI is bilingual. The **TR/EN** button in the toolbar switches instantly, no restart needed. On first start the Windows display language is detected. Templates, error messages, reports and number formats follow the language. |
| 🌗 | **Dark / light theme** | Windows 11 Fluent look; panels stack vertically when the window gets narrow. |
| 🦙 | **One-click local models** | If Ollama is missing the panel shows **Install Ollama**, if it's stopped **Start**, if the model is missing **Download model**. No terminal: install (the official installer after its digital signature is verified, otherwise winget), start and model download all happen inside the app with a progress bar. |
| 🛡️ | **Fault tolerant** | If one model fails the others keep running; errors are explained with a fix. |

---

## Quick start

### Option 1: Download the ready-made exe (easiest)

> You do **not** need .NET or Visual Studio.

1. Download `LLMKiyas-x.y.z-win-x64.zip` from the [**Releases**](https://github.com/egejpg/LLMKiyas/releases/latest) page.
2. Extract it to a folder.
3. Double-click `LLMKiyas.exe`.
   - If Windows shows *"Windows protected your PC"* (SmartScreen): **More info → Run anyway**.
     It appears because the app is not code-signed; the full source code is in this repository.

### Option 2: Run from source

**Requirements:** Windows 10 or 11, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Git.

```powershell
# 1) Install the .NET 10 SDK if you don't have it (once):
winget install Microsoft.DotNet.SDK.10

# 2) Get the code
git clone https://github.com/egejpg/LLMKiyas.git
cd LLMKiyas

# 3) Run
dotnet run --project src/LLMKiyas
```

With Visual Studio 2026, open `LLMKiyas.sln` and press **F5**.
To build your own single-file exe: `.\publish.ps1` → see the `artifacts\` folder.

---

## Connecting to free models (5 minutes)

On first start the panels are set to **Google Gemini** (`gemini-flash-latest`), **Groq** (`openai/gpt-oss-20b`) and
**Groq** again (`openai/gpt-oss-120b`). So with **two free keys** you can compare three models without installing anything:

| Provider | What to do | Time |
|---|---|---|
| **Google Gemini** | [aistudio.google.com/apikey](https://aistudio.google.com/apikey) → sign in with Google → **Create API key** → copy | 1 min |
| **Groq** | [console.groq.com/keys](https://console.groq.com/keys) → sign up → **Create API Key** → copy | 1 min |

Then open **Settings → API Keys** in the app, paste the keys, check them with **Test** and click **Save**.
Type a prompt and press **Ctrl+Enter**. That's it.

### Optional: an offline, keyless local model (Ollama) in one click

Set a panel's provider to **Ollama (local)**. The app detects the state itself and shows a single button in the panel:

| State | Button | What it does |
|---|---|---|
| Ollama not installed | **Install Ollama** | Downloads the official installer (~2 GB) from ollama.com with a progress bar, **verifies that its digital signature is from "Ollama Inc."** and installs it silently; if that fails it tries the Windows Package Manager (`winget`). Then starts Ollama and downloads the model. No administrator rights needed. |
| Installed but stopped | **Start** | Starts Ollama in the background (the app also does this automatically when Ollama is installed). |
| Model not downloaded | **Download model** | Downloads the selected model (e.g. `llama3.2`, ~2 GB) with a progress bar. |

Before each step the app tells you what will be downloaded and how much space it needs; **Cancel** stops it at any time.
The same is available under **Settings → Server Addresses → Install Ollama / download model…**.

![Downloading an Ollama model from the panel](docs/images/ollama-setup.png)

> 💡 Only have one key? Switch the other panels to another provider or untick **Active** to turn them off.
> You can also compare three models of the same provider (e.g. three Groq panels with different models).

---

## Supported providers

| Provider | Price | API type | Example models | Key |
|---|---|---|---|---|
| Google Gemini | Free tier | Gemini API | `gemini-flash-latest`, `gemini-pro-latest` | [AI Studio](https://aistudio.google.com/apikey) |
| Groq | Free tier | OpenAI-compatible | `openai/gpt-oss-20b`, `openai/gpt-oss-120b` | [Groq Console](https://console.groq.com/keys) |
| Ollama | Free (local) | Ollama API | `llama3.2`, `qwen3`, `gemma3`, `mistral` | Not needed |
| LM Studio | Free (local) | OpenAI-compatible | Any model you have loaded | Not needed |
| OpenRouter | `:free` models are free | OpenAI-compatible | `openrouter/auto`, `...:free` | [OpenRouter](https://openrouter.ai/keys) |
| OpenAI | Paid | OpenAI | `gpt-5-mini`, `gpt-5` | [OpenAI](https://platform.openai.com/api-keys) |
| DeepSeek | Paid (low) | OpenAI-compatible | `deepseek-chat`, `deepseek-reasoner` | [DeepSeek](https://platform.deepseek.com/api_keys) |
| Anthropic Claude | Paid | Messages API | `claude-haiku-5-5`, `claude-sonnet-5-5` | [Anthropic](https://console.anthropic.com/settings/keys) |

Model names change over time, so every panel has a **⟳ (fetch models)** button that loads the provider's current
model list from its API. You can also type any model name by hand.

---

## Usage

| Shortcut | Action |
|---|---|
| `Ctrl + Enter` | Send the prompt to the active panels |
| `Esc` | Stop running requests (the text received so far is kept) |
| `Ctrl + H` | History window |
| `Ctrl + ,` | Settings |
| `Ctrl + +` / `Ctrl + -` | Bigger / smaller response font |
| 🌐 **TR / EN** button | Switch the UI language (also under Settings → General → *Dil / Language*) |

**What do the metrics mean?**

- **First token:** time from sending until the first word arrives (perceived speed).
- **Total:** time until the answer is complete.
- **Tokens (in → out):** token counts reported by the provider. A leading `≈` means the provider did not report them and they were estimated from the text length.
- **Speed:** output tokens per second, measured from the model's first output (for reasoning models, from when thinking starts).
- **Cost:** calculated from the prices you enter under Settings → Prices. Local models are always "Free".

**Language-dependent formats:** in English, decimals use a dot (`0.7`, `1.50 s`), dates are `2026-12-17 18:50`
and CSV files are comma-separated. In Turkish they are `0,7`, `1,50 sn`, `17.12.2026 18:50` and semicolon-separated,
so the CSV opens correctly in Excel set to the same language.

---

## Screenshots

**Formatted (Markdown) answers**: headings, lists, quotes, tables, code blocks and links:

![Markdown answers](docs/images/markdown.png)

| History | Settings — API keys |
|---|---|
| ![History](docs/images/en-history.png) | ![Settings](docs/images/en-settings-keys.png) |

| Light theme | Clear error messages |
|---|---|
| ![Light theme](docs/images/en-main-light.png) | ![Error message](docs/images/en-error.png) |

---

## Project structure

```
LLMKiyas/
├─ LLMKiyas.sln
├─ publish.ps1                      # Builds a single-file exe (artifacts/)
├─ src/
│  ├─ LLMKiyas.Core/                # UI-independent logic (testable)
│  │  ├─ Providers/                 # ILlmProvider + Gemini, OpenAI-compatible, Anthropic, Ollama
│  │  ├─ Comparison/                # StreamRunner (streaming + timing), metrics, records
│  │  ├─ History/                   # SQLite history repository
│  │  ├─ Export/                    # Markdown / HTML / CSV export
│  │  ├─ Templates/                 # Built-in (TR + EN) and user prompt templates
│  │  ├─ Formatting/                # Markdown parsing (Markdig) and safe HTML
│  │  ├─ Localization/              # Loc class + tr.json / en.json string tables
│  │  └─ Storage/                   # Settings model, JSON file store, data folder
│  └─ LLMKiyas/                     # WPF app (MVVM)
│     ├─ Views/                     # MainWindow, SettingsWindow, HistoryWindow, InputDialog
│     ├─ ViewModels/                # MainViewModel, PanelViewModel, SettingsViewModel, HistoryViewModel
│     ├─ Services/                  # DPAPI key store, theme, dialogs, logging
│     ├─ Helpers/                   # Converters, behaviors, {h:Tr} localization markup extension
│     └─ Themes/                    # Dark/light palettes and styles
├─ tests/LLMKiyas.Tests/            # xUnit tests (fake HTTP server, no keys needed)
└─ docs/                            # Installation, usage and architecture docs (Turkish) and images
```

**Adding a language:** copy `src/LLMKiyas.Core/Localization/en.json` to e.g. `de.json` and translate the values,
add the language to the `AppLanguage` enum and the mappings in `Loc`, then run `dotnet test`. The localization tests check
that every table has the same keys and placeholders and that every key used in code or XAML exists.

---

## Tests

```powershell
dotnet test
```

73 unit tests run **without any API key or internet connection**. They use a fake HTTP handler that reproduces the
providers' real streaming formats (SSE / NDJSON) and check:

- Streaming parsing and token usage for all four API families
- Turning HTTP errors (401, 404, 429…) into clear messages, in Turkish and English
- Automatic retry for models that don't support `temperature`
- Timeouts, user cancellation (partial answer kept) and empty answers
- SQLite history, including case-insensitive search that works for Turkish and English
- Markdown formatting: HTML conversion, neutralizing raw HTML and `javascript:` links, unfinished streaming text
- Markdown/HTML/CSV export in both languages (quote escaping, Excel formula injection protection, UTF-8 BOM)
- String tables: same keys and placeholders in both languages, every key used in the source exists
- Recovery from a corrupt settings file and clamping of setting values

GitHub Actions builds the project, runs the tests and produces the single-file exe as an artifact on every push.

---

## Security and privacy

- **API keys** are stored in `%APPDATA%\LLMKiyas\secrets.dat`, encrypted with Windows **DPAPI** (CurrentUser).
  The file cannot be decrypted on another Windows account or computer.
- Keys are **never** written to the project folder, the settings file, the history or exported reports.
  Sharing this repository does not leak your keys.
- Prompts are only sent to the providers you choose. With Ollama / LM Studio no data leaves your computer.
- History is kept in a local SQLite file (`history.db`); open its folder from Settings → General or delete entries in the History window.
- In CSV exports, cells starting with `=`, `+`, `-` or `@` are neutralized so Excel does not run them as formulas.

---

## Troubleshooting

| Symptom | Fix |
|---|---|
| `Invalid API key (HTTP 401)` | Copy the key again (no leading/trailing spaces) and press **Test** in Settings. |
| `Rate or quota limit reached (HTTP 429)` | You hit the free-tier limit; wait a minute or pick another model. |
| `Not found (HTTP 404)` | The model name is wrong or retired. Use the panel's **⟳** button to fetch the current list. |
| `Ollama is not installed` / `installed but not running` | Click **Install Ollama** / **Start** in the panel. |
| `The "x" model has not been downloaded yet` | Click **Download model** in the panel. |
| Ollama install fails | Check your internet connection and that about 8 GB is free; otherwise install it manually from [ollama.com/download](https://ollama.com/download). |
| `The model hit the token limit before writing an answer` | Reasoning models spend tokens on thinking; raise **Max tokens** (e.g. 8192). |
| `NETSDK1045` when building from source | The .NET 10 SDK is missing: `winget install Microsoft.DotNet.SDK.10` |
| Keys gone after reinstalling Windows | DPAPI keys are tied to your Windows account; enter them again. |

---

## Known limitations

- Math formulas (LaTeX, e.g. `$x^2$`) are not rendered and appear as text. Code blocks have no syntax highlighting.
- Cost is only an **estimate** based on the prices you enter in Settings → Prices (prices change often, so none are built in).
- If a provider doesn't report token counts (e.g. some local servers), the numbers are approximate and marked `≈` (4 characters ≈ 1 token).
- One-turn comparisons only; no chat history.
- Model answers and saved history are not translated when you switch the UI language.
- Windows only (WPF).

---

## License

[MIT](LICENSE): use, change and share it as you like.
