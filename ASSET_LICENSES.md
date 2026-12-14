# Asset register · 素材与授权清单

**Internal preview, 2026-12-14.** These are newly authored project materials produced with AI assistance. No third-party character images, animation sheets, fonts, sampled audio or icon packs are included. Project authorship, license scope and the rights holder's approval remain open. No MIT grant is made here.

| Material | Inventory | How it was made | Rights and distribution status |
| --- | --- | --- | --- |
| Tidebell · 汐铃 | `assets/tidebell/` · 23 PNG files and one `pet.json` | Original pixel geometry for a floating sea bell with ribbon fins and a pearl clapper. Eight idle and eight attack frames, three hurt and four down frames | Created for this preview. Review authorship and final terms before publication |
| Kilnkin · 陶栗 | `assets/kilnkin/` · 23 PNG files and one `pet.json` | Original pixel geometry for a clay kiln crab with chimney, pincers and sparks. Same frame counts | Same pending status |
| Interaction sounds | Two `hit.wav` files in the two packs | Original synthesized tones, no external recordings. 16-bit mono PCM at 22,050 Hz | Same pending status |
| Application and tray icon | `assets/app.ico` | Original multi-size badge drawn from a separate grid. Also embedded in the executable | Same pending status |
| Battle effects and HUD | `src/Desktop/ArenaPainter.cs` and `QuestionBubble.cs` | Runtime geometry and text drawn with Windows graphics APIs. No external effects atlas | Review with application code |
| Documentation images | `docs/images/battle.png`, `bubble.png` and `settings.png` | Off-screen renders from the application tests with default artwork and synthetic text. No account data | Review together with artwork. No font files embedded |

[ASSETS.sha256](ASSETS.sha256) identifies all 54 bundled asset and preview files by exact bytes. The two source generators are `tools/ArtForge.cs` and `tools/ArtIcon.cs`. See [formats and regeneration](docs/ART.md). The build validates the allowlist and refuses unreviewed additions to the packaged media directories.

## Publication checklist

1. Record who directed, authored and reviewed the code, artwork, sounds, text and names. Preserve ownership agreements and any relevant tooling terms.
2. Review the final designs for similarities to existing characters. Check the project and character names in the target regions and relevant product classes. A general web search cannot establish clearance. See the [WIPO search guidance](https://www.wipo.int/en/web/global-brand-database).
3. Decide whether the same license should cover code and media. If different, record the scope in each manifest and the root license documentation. Update checksums after review.
4. Keep imported user packs, screenshots of private sessions and the old release archives outside all distributions. An importer's declaration is not proof of permission to distribute.

## 中文摘要

默认角色、动画帧、音效、图标和预览图均为本次项目新制作的素材，清单按文件和 SHA-256 固定版本。现阶段只供本地审阅。未继承原角色图、外部特效包或旧程序中的任何文件。素材清单和生成代码可追溯制作过程，不能单独证明著作权归属、商标可用性或独占权。正式发布前需确认创作贡献、使用条款、署名与分发许可，并复查目标市场的名称和视觉相似性。
