# 来源与改动

## 代码（MIT）

`gpt-pet/` 和 `gemini-pet/` 的代码改自 [anananlisr/claudia-pet-codex](https://github.com/anananlisr/claudia-pet-codex)（基于 claudia-pet 0.4.2，2026-12-25 取得）。它的上游依次是 [kirito1207/claudia-pet](https://github.com/kirito1207/claudia-pet) 和 [lokicorvus/crosspet](https://github.com/lokicorvus/crosspet)。版权声明见 [LICENSE](LICENSE) 和 [licenses/CrossPet-LICENSE](licenses/CrossPet-LICENSE)。

- `web/dsh-physics.js` 摘自 [PC2005-cloud/dsh-pet](https://github.com/PC2005-cloud/dsh-pet)，右键菜单的交互和样式也参照了它。MIT 全文见 [licenses/dsh-pet-LICENSE](licenses/dsh-pet-LICENSE)。
- `web/line-model.js` 改自 [bloc97/Anime4K](https://github.com/bloc97/Anime4K)，MIT 全文见 [licenses/Anime4K-LICENSE](licenses/Anime4K-LICENSE)。

本仓库的主要改动：

- 换成 GPT 娘和 Gemini 娘的角色、台词和动作菜单，去掉 Claude 娘的素材和音效。
- GPT 版：命令行里跑的 Codex 任务也会让她动起来。
- Gemini 版：改为跟随反重力窗口、读取反重力的对话步骤；额度改读 AntigravityContextMeter 插件的本机数据，没有插件就不显示。

## 角色与动画（CC BY-NC-SA 4.0，禁止商用）

- 来源：[hunmer/aboutme-pets](https://github.com/hunmer/aboutme-pets) 的 `pets/gpt` 和 `pets/gemini`，2026-12-25 取得。原仓库说明：动作由该仓库基于 [CrossPet](https://github.com/lokicorvus/crosspet) 的立绘生成，采用 CC BY-NC-SA 4.0，禁止商用，公开使用须署名该仓库。
- 角色设定：GPT 娘「御姐白龙」来自 B 站 ZipZipPipe；Gemini 娘来自社区流行设定（猫耳、异色瞳、四芒星发饰），CrossPet 列出的参考是 [ai-school-op](https://github.com/lshhhhhhh/ai-school-op) 和 [openpet-ai-girls](https://github.com/AwesomeHou/openpet-ai-girls)，最初由谁创作未能确认。原文见 [licenses/CrossPet-characters-LICENSE.md](licenses/CrossPet-characters-LICENSE.md)。
- 改动：动画图集原样使用；`characters/claude/` 下的静态图是从动画里截帧、放大、对齐得到的，`AppIcon.ico` 由头像转换而来；`character.json` 里的台词和动作对应关系是新写的。这些衍生内容同样采用 CC BY-NC-SA 4.0。

## 其他

- 可选的额度插件是 [elviscjn-cjn/antigravity-context-viewer](https://github.com/elviscjn-cjn/antigravity-context-viewer)（MIT）。本项目只读它存在本机的数据，没有使用它的代码。
- 编译好的程序会带上 Microsoft WebView2 的运行组件，其许可在成品文件夹的 `WebView2-LICENSE.txt`、`WebView2-NOTICE.txt`。
- [licenses/claudia-pet-codex-NOTICE.md](licenses/claudia-pet-codex-NOTICE.md) 是上游说明的原文，其中的 Claude 娘素材本仓库没有收录。
- GPT、ChatGPT、Codex 是 OpenAI 的商标；Gemini、Antigravity 是 Google 的商标；Claude 是 Anthropic 的商标。本项目和这些公司无关。
