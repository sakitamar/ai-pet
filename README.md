# GPT 娘 / Gemini 娘 桌宠

两只会跟着 AI 编程工具动的 Windows 桌宠：GPT 娘跟着 **Codex**，Gemini 娘跟着 **反重力（Antigravity）**。工具在思考、读代码、写代码、跑命令时，她们会换成对应的动作；闲着的时候自己玩，也能拖、能摸头、能点右键选动作。

<p><img src="gpt-pet/characters/claude/idle.webp" width="260" alt="GPT 娘"> <img src="gemini-pet/characters/claude/idle.webp" width="260" alt="Gemini 娘"></p>

> 非官方同人项目，和 OpenAI、Google、Anthropic 都没有关系。
> **角色和动画禁止商用**，见下面的「许可」和「致谢与来源」。

## 使用

需要 Windows 10/11、.NET Framework 4.8 和 Edge WebView2 Runtime（Win11 一般都自带）。

1. 按下面的「自己编译」得到 `dist` 里的文件夹，或者在 Releases 里下载（如果有）。
2. 双击 `gpt-pet.exe` 或 `gemini-pet.exe`。两只可以同时开。
3. 想让她跟着工具一起开关，在她的文件夹里运行：

```powershell
powershell -ExecutionPolicy Bypass -File autostart.ps1
```

取消就在后面加 `-Remove`。右键桌宠可以换动作、开设置、退出。

## 额度显示

| | 从哪来 | 需要装什么 |
|---|---|---|
| GPT 娘 | 用本机 Codex 已登录的账号查询 | 只要有 Codex |
| Gemini 娘 | 读 [AntigravityContextMeter 插件](https://github.com/elviscjn-cjn/antigravity-context-viewer)存在本机的数据 | **可选**。不装就不显示额度，动作照常 |

## 她会读什么

- GPT 娘：读 Codex 在本机的任务状态数据库，用来判断现在是哪种动作；额度通过本机的 `codex app-server` 查询。
- Gemini 娘：读反重力写在 `~/.gemini/antigravity/brain` 里的对话记录，只用每一步的类型、状态、工具名和时间。
- 设置和日志分别放在 `~/.gpt-pet` 和 `~/.gemini-pet`。

这些都依赖工具的内部文件，工具更新后可能失灵。

## 自己编译

要装 .NET SDK（6 或更新），只用它的 C# 编译器。第一次会从 nuget.org 下载 WebView2 SDK。

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

只编一只就加 `-Pet gpt` 或 `-Pet gemini`。成品在 `dist\`。

代码里还留着上游的名字（`Claudia`、`CodexQuota`、角色目录 `characters/claude`），那是程序写死的编号，不用改。

## 许可

- **代码：** MIT，见 [LICENSE](LICENSE)。
- **角色、动画、图标**（各 `characters/` 和 `AppIcon.ico`）：[CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/deed.zh-hans)，**必须署名、禁止商用、改编后用同样的许可**。

## 致谢与来源

转载或改编时，请把这一节一起保留。

**角色、动画、图标（CC BY-NC-SA 4.0，署名、禁止商用、相同方式共享）**

| 谁 | 用在哪 |
|---|---|
| [hunmer/aboutme-pets](https://github.com/hunmer/aboutme-pets) | GPT 娘、Gemini 娘的全部动画和头像 |
| [lokicorvus/CrossPet](https://github.com/lokicorvus/crosspet) | 两只的基准立绘，上面的动画据此生成 |
| B 站 **ZipZipPipe** | GPT 娘的角色设定「御姐白龙」 |
| 社区流行的 Gemini 娘设定 | Gemini 娘的形象；CrossPet 列出的参考是 [lshhhhhhh/ai-school-op](https://github.com/lshhhhhhh/ai-school-op) 和 [AwesomeHou/openpet-ai-girls](https://github.com/AwesomeHou/openpet-ai-girls)，最初由谁创作未能确认 |

**代码（MIT）**

| 谁 | 用在哪 |
|---|---|
| [anananlisr/claudia-pet-codex](https://github.com/anananlisr/claudia-pet-codex) | 直接上游，Codex 适配版 |
| [kirito1207/claudia-pet](https://github.com/kirito1207/claudia-pet) | Windows 桌宠主体 |
| [lokicorvus/CrossPet](https://github.com/lokicorvus/crosspet) 及其贡献者 | claudia-pet 的基础代码和设计 |
| [PC2005-cloud/dsh-pet](https://github.com/PC2005-cloud/dsh-pet) | 拖拽、抛掷的物理公式；右键菜单参照了它的样式 |
| [bloc97/Anime4K](https://github.com/bloc97/Anime4K) | 动画放大算法 |

**运行时用到**

| 谁 | 用在哪 |
|---|---|
| Microsoft WebView2 | 显示画面；编译时下载，仓库里不含，许可随成品附带 |
| [elviscjn-cjn/antigravity-context-viewer](https://github.com/elviscjn-cjn/antigravity-context-viewer) | 可选的额度插件；本项目只读它存在本机的数据，没有使用它的代码 |

以上作者没有为本项目背书。

更细的出处和改动记录见 [NOTICE.md](NOTICE.md)，各项目的许可原文在 [licenses/](licenses)。如果你是素材或代码的作者，对使用方式有意见，请提 Issue，会马上修改或移除。
