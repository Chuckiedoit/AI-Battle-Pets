# Pet packs · 角色素材包

| Pack | Character | Movement | Sound |
| --- | --- | --- | --- |
| [`tidebell`](../assets/tidebell/pet.json) | ![Tidebell](../assets/tidebell/idle1.png) Tidebell · 汐铃 | A sea bell floats on ribbon fins. The clapper swings behind each turn. | Two rising and falling chimes with a low pulse |
| [`kilnkin`](../assets/kilnkin/pet.json) | ![Kilnkin](../assets/kilnkin/idle1.png) Kilnkin · 陶栗 | A walking clay kiln lifts a pincer and emits sparks from a tilted chimney. | Three staggered, descending tones |

Both packs were created for this project with AI assistance. [ArtForge.cs](../tools/ArtForge.cs) contains the original pixel geometry, palettes, keyframe poses and audio synthesis. It uses the Windows drawing library to encode PNGs. All sound comes from sine waves, with no samples. The generator reads no source artwork, fonts, online resources or previous project files. The two packs contain 46 sprites and two PCM sound effects plus their two manifests. Their rights and distribution terms await review. A manifest declaration alone cannot establish ownership.

两套默认角色均为本项目在 AI 辅助下新设计的像素动画，音效通过合成波形生成。素材生成器无需外部图片、字体或音频采样。默认角色的权属和分发许可仍待确认，清单中的文字不能替代授权证明。

The executable and tray use a separate [Tidebell badge](../assets/app.ico). [ArtIcon.cs](../tools/ArtIcon.cs) draws it from a 16 × 16 pixel grid with a coral crest. The icon contains 16, 32, 48, 64, 128 and 256 pixel sizes. It shares the same provenance and pending rights status as the two packs.

## Make a pack in Settings · 用图片制作

1. Select a pet in Settings and click **用图片制作**. Enter a pack name and author. Keep the generated ID or enter your own unique ID.
2. Pick one or more PNGs for **待机**. Add separate sets for **攻击**, **受击** and **倒地** if desired. Files sort alphabetically within each action. Use names such as `01.png`, `02.png`, `10.png`. Click the frame counts to preview and adjust FPS. A single idle image is sufficient.
3. Optionally choose a WAV. Enter the actual rights declaration and confirm you have permission to use every file. Click **创建并导入**, then **保存两侧设置** to apply the selected pack.

The wizard accepts local Unicode filenames. It gives imported files simple names, generates the manifest, and saves the pack to the local library. Canceling the surrounding settings dialog leaves imported packs available for later use. A pack name and a pet's display name can differ.

在设置中选中一个桌宠，点击 **用图片制作**。填写名称和作者，可保留自动生成的 ID。至少选择一张待机图片，按需分别选择攻击、受击和倒地帧。每组按文件名排序，建议使用两位数字编号。点击帧数预览动画，可调帧率并添加 WAV 音效。填写真实授权说明，确认使用权后点击 **创建并导入**，再点击 **保存两侧设置**。角色包和桌宠显示名称独立。导入后即使取消本次设置，素材仍会保留在本地素材库。

## Import an existing pack · 导入现有角色包

1. Assemble a local folder containing `pet.json`, your PNG frames and an optional WAV. Extract archives before importing. Keep a record of authorship and permission for every file.
2. In Settings, choose the pet to change, click **导入角色包** and open that folder's `pet.json`. Choose the new ID and save the settings.
3. Give each new pack its own ID. Import copies validated, referenced files into the local library. A duplicate ID will be rejected, including one matching a default pet.

已有角色包可直接解压到本机文件夹。在设置中选择要更换的宠物，点击 **导入角色包** 并打开其中的 `pet.json`，选择新角色并保存。以下为 UTF-8 清单示例。导入时请使用全新的 ID，保留原作者和授权凭据。导入素材仅用于本机，公开分发前需要单独核对许可。

```json
{
  "id": "studio_01",
  "name": "Studio Pet",
  "author": "Your name",
  "license": "Your actual usage terms",
  "idle": ["rest1.png", "rest2.png"],
  "attack": ["cast1.png", "cast2.png"],
  "hurt": ["flinch.png"],
  "down": ["resting.png"],
  "fps": 8,
  "sound": "tap.wav"
}
```

- Use a unique ID of 1–40 lowercase ASCII letters, digits, underscores or hyphens, starting with a letter. Supply a name up to 40 characters, an author up to 200 and a license statement up to 250. Use plain filenames with a 1–48 character stem of ASCII letters, digits, underscores or hyphens. Avoid reserved Windows device names, subdirectories, links and network shares.
- Each action accepts 1–12 filenames in display order. Only `idle` is required. Omitted actions reuse its frames. At 1–24 FPS, idle loops and other actions hold their final frame. Face right. The desktop mirrors the second pet automatically.
- All PNGs must be square, the same size, at most 128 × 128 pixels and at most 131,072 bytes each. Export standard 8-bit RGBA, non-interlaced, without text or profile metadata. Only optional gAMA, pHYs, sRGB and cHRM chunks are accepted.
- Omit `sound` for a silent pet. A WAV must have a 44-byte header, mono 16-bit PCM at 8,000–48,000 Hz, a duration up to two seconds, and a file size up to 200,000 bytes. Omit extra tags and chunks.

角色默认朝右绘制，右侧角色会自动镜像。每个动作支持 1–12 帧，帧率为 1–24 FPS。仅 `idle` 必填，其他动作缺省时使用待机帧。图片需为尺寸一致的正方形非交错 8 位 RGBA PNG，边长不超过 128 像素，单张不超过 128 KiB。可选音效为标准 44 字节头的 16 位单声道 PCM WAV，8–48 kHz、最长 2 秒、不超过 200,000 字节。请去掉额外元数据，使用简单的英文文件名和小写扩展名。

## Regenerate the bundled art · 重新生成默认素材

The generators are developer tools in the source repository. The portable edition includes the exported art. Run these PowerShell commands from the repository root on a 64-bit Windows machine with .NET Framework. Generated files, two pose sheets and an icon preview go into the ignored build directory. Existing files with the same names in that destination are replaced.

```powershell
New-Item -ItemType Directory -Path .\build -Force | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Drawing.dll /out:build\ArtForge.exe tools\ArtForge.cs
if ($LASTEXITCODE -ne 0) { throw 'Art generator compilation failed' }
& .\build\ArtForge.exe .\build\art .\build\sheets
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Drawing.dll /out:build\ArtIcon.exe tools\ArtIcon.cs
if ($LASTEXITCODE -ne 0) { throw 'Icon generator compilation failed' }
& .\build\ArtIcon.exe .\build\art\app.ico .\build\sheets\icon.png
```

Each 56 × 56 animation uses eight idle frames, eight attack frames, three hurt frames and four down frames. The cast begins on frame five at 8 FPS. Inspect both sheets before updating the tracked packs. PNG compression may vary across Windows versions, so review any changed hashes before updating the inventory.
