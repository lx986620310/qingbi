# 轻壁 · 轻量桌面壁纸 v1.8

参考小鹅桌面的「换壁纸 + 轮播 + 小工具」思路做的 Windows 轻量桌面壁纸软件：无广告、无弹窗、无捆绑、无需管理员权限。

- 开源主页：<https://github.com/lx986620310/qingbi>
- 最新版下载：<https://github.com/lx986620310/qingbi/releases/latest>

## v1.8 更新

- **打赏收款码内置**：微信、支付宝两张收款码已放进安装包与程序目录（`donate_wechat.png`、`donate_alipay.png`），打赏弹窗打开就能直接扫码，并放大到更方便扫码的尺寸；仍可通过按钮更换成本机收款码。
- **Pexels 分类图库**：随软件附带 100 张来自 Pexels 的精选壁纸，按 11 个分类整理（风景 12、自然 10、动物 8、美女专区 10、汽车 8、小清新 8、炫酷 8、星空 8、建筑 8、简约4K 8、4K专区 12），推荐分类自动混合展示；无需联网即可在每个分类里看到图片。
- **每天自动上新 10 张**：软件每天首次启动后自动从 Pexels 拉取 10 张新图加入对应分类（11 个分类轮换），保存在本机；当天网络失败会在 30 分钟后重试。「换一批」还会继续从 Pexels 在线补充下一页。
- 精选页文案与卡片来源已统一改为 Pexels License，并显示摄影师署名。

## 壁纸版权与许可说明

- **随软件附带的 18 张原创精选壁纸（`精选壁纸/`）**：由本项目用 AI 生成并整理，作者放弃全部权利，以 CC0 1.0 公共领域贡献；包括 10 张 3840×2160 简约壁纸与 8 张 1920×1080 分类壁纸（雪山、银河、建筑、红狐、人像、跑车、樱花、霓虹）。
- **随软件附带的 100 张 Pexels 壁纸（`Pexels壁纸/`）与每日新增的 10 张 Pexels 壁纸**：图片来自 <https://www.pexels.com>，适用 **Pexels License**——免费可商用、无需署名，版权归摄影师与 Pexels 所有；请勿原样转售或暗示摄影师/ Pexels 为你的产品背书。许可全文：<https://www.pexels.com/license/>。每张图的 Pexels 编号、摄影师与来源链接记录在 `Pexels壁纸/index.json` 中，卡片上也显示摄影师信息。
- **壁纸示例（`壁纸示例/`）**：4 张 AI 生成的原创 CC0 壁纸。
- 用户自己添加的本地图片 / 自己上传到图片工具的图片，版权归用户本人所有，软件只在本地处理、不上传。
- 启动时会继续清理旧版留下的必应 / 360 缓存，不下载或展示非授权图库。

## 功能

- **壁纸库（本地）**：添加文件夹 / 添加图片 / 拖拽导入，缩略图网格，一键设为壁纸，收藏星标，仅看收藏筛选，右键定位文件。
- **在线精选（Pexels）**：12 个分类——推荐、风景、自然、动物、美女专区、汽车、小清新、炫酷、星空、建筑、简约4K、4K专区；随包 100 张 Pexels 图片离线可用，每天自动新增 10 张，点「换一批」可在线补充下一页；点「设为壁纸」直接设置，支持保存到壁纸库。
- **自动轮播**：5 分钟 / 15 分钟 / 30 分钟 / 1 小时 / 2 小时 / 6 小时 / 每天；来源可选本地壁纸库或在线精选（Pexels）；支持随机顺序、立即换一张。
- **铺满方式**：填充（推荐）/ 适应 / 拉伸 / 居中 / 平铺。
- **图片工具**：上传/拖拽本地图片；画笔涂抹去水印（本地内容识别填充）；AI 高清修复（4K / 2K / 1080P / 放大 2 倍，本地超分 + 锐化 + 色彩增强）；保存 PNG/JPEG/BMP、设为壁纸、对比原图、最多 6 步撤销。全程本地处理不联网。
- **打赏支持**：侧边栏「♥ 打赏支持」或「轮播设置 → 支持作者 → 打赏支持」；内置微信 / 支付宝收款码，弹窗打开即可扫码；也可点按钮更换为自定义收款码（保存在本机），打赏全凭自愿，不影响任何功能。
- **检查更新**：侧边栏「↑ 检查更新」或「轮播设置 → 版本与更新 → 检查更新」；优先读取 GitHub Raw 的 `update.json`（GitHub raw / jsDelivr / Releases API 多路回退）；有新版本时在客户端内一键下载、自动校验并覆盖安装，安装完成后自动重启新版。只手动检查，不后台自动更新。
- **深浅主题 / 托盘菜单 / 开机自启**：均保留。

## 打赏弹窗截图

![打赏支持](shot_donate.png)

## Pexels 精选页截图

![Pexels 在线精选](shot_online_pexels.png)

## 源码结构

- `src/MainForm.cs`、`UiControls.cs`、`Theme.cs`、`Wallpaper.cs`、`OnlineCc0.cs`、`DonateForm.cs`、`ImageToolsCore.cs`、`ImageToolsPanel.cs`、`UpdateService.cs`、`Program.cs`、`app.manifest`
- `installer/Setup.cs`、`installer/Uninstall.cs`：自研安装向导与卸载程序
- `tools/fetch_pexels.ps1`：重建 `Pexels壁纸/` 100 张离线壁纸包与 `index.json` 的脚本
- `donate_wechat.png`、`donate_alipay.png`：随软件分发的微信 / 支付宝收款码
- `update.json`：检查更新读取的版本清单（版本号、更新说明、下载地址、安装包大小与 SHA256）
- `versions.json`、`CHANGELOG.md`：版本记录

## 编译

在 Windows 上用 .NET Framework 4.x 自带的 `csc.exe` 编译（把 `src/` 与 `app.ico` 放在同一目录）：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ `
  /out:轻壁.exe /win32icon:app.ico /win32manifest:src\app.manifest `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
  src\Theme.cs src\UiControls.cs src\Wallpaper.cs src\OnlineCc0.cs src\DonateForm.cs src\ImageToolsCore.cs src\ImageToolsPanel.cs src\UpdateService.cs src\MainForm.cs src\Program.cs
```

## 安装与卸载

- 安装：双击 `轻壁-v1.8-安装包.exe`，选择安装位置和选项，点「立即安装」；默认装到 `%LocalAppData%\Programs\QingBi`，不需要管理员权限。
- 卸载：Windows「设置 → 应用 → 已安装的应用」找到「轻壁 · 轻量桌面壁纸」点卸载，或运行安装目录下的 `uninstall.exe`；`图片\轻壁` 壁纸库始终保留。
- 说明：安装包为自研安装向导，未做数字签名，Windows SmartScreen 可能提示「未知发布者」，点「更多信息 → 仍要运行」即可。

## 数据位置

- 配置：`%LocalAppData%\QingBi\config.json`
- 图片工具输出：`%LocalAppData%\QingBi\tools\`
- 每日新增的 Pexels 壁纸：`%LocalAppData%\QingBi\pexels\`（含 `daily.json` 记录日期、已新增图片与各分类翻页游标）
- 在线翻页缓存：`%LocalAppData%\QingBi\online\`
- 打赏收款码：安装目录下的 `donate_wechat.png`、`donate_alipay.png`；用户自行更换的收款码保存在 `%LocalAppData%\QingBi\donate_wechat.png`、`donate_alipay.png`
- 本地壁纸库：`%USERPROFILE%\Pictures\轻壁\`

## 版本

- v1.0（2026-12-30）：首个版本，本地壁纸库、轮播、深浅主题、托盘。
- v1.1（2026-12-30）：在线精选升级，多分类与换一批翻页。
- v1.2（2026-12-30）：去掉桌面便签，新增「图片工具」——上传图片、去水印、本地 AI 高清修复。
- v1.3（2026-12-30）：新增「简约4K」分类与 10 张内置 4K 简约壁纸。
- v1.4（2026-12-30）：新增「美女专区」分类。
- v1.5（2026-12-30）：新增「检查更新」功能，源码与发布包上线 GitHub。
- v1.6（2026-12-30）：新增「打赏支持」；清理第三方版权图库，改为 Openverse CC0 + 原创 AI CC0 壁纸。
- v1.7（2026-12-30）：检查更新升级为客户端内一键下载、校验并自动覆盖安装，安装后自动重启新版。
- v1.8（2026-12-30）：内置微信 / 支付宝收款码；精选壁纸升级为 Pexels 100 张分类图库并支持每天自动新增 10 张。