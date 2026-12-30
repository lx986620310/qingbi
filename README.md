# 轻壁 · 轻量桌面壁纸 v1.6

Windows 轻量桌面壁纸软件：无广告、无弹窗、无捆绑、无需管理员权限。

- 开源主页：<https://github.com/lx986620310/qingbi>
- 最新版下载：<https://github.com/lx986620310/qingbi/releases/latest>

## v1.6 更新

- **新增打赏支持**：侧边栏「♥ 打赏支持」或「轮播设置 → 支持作者 → 打赏支持」；弹窗内可分别设置微信 / 支付宝收款码图片（仅保存在本机 `%LocalAppData%\QingBi\donate_wechat.png`、`donate_alipay.png`），也可把同名图片放到程序目录随软件分发。打赏全凭自愿，不影响任何功能。
- **壁纸版权合规**：移除必应每日一图与 360 壁纸，不再抓取第三方版权图库；启动时自动清理旧版必应 / 360 缓存。

## 壁纸版权说明

软件内置与在线展示的每一张壁纸均为 CC0 公共领域或原创 AI 生成，免费、可商用、无需署名：

- **随软件附带的 18 张精选壁纸**（`精选壁纸/`）：本项目 AI 生成并整理，以 CC0 1.0 公共领域贡献。包括 10 张 3840×2160 简约壁纸与 8 张 1920×1080 分类壁纸（雪山、银河、建筑、红狐、人像、跑车、樱花、霓虹）。
- **在线精选**：只请求 Openverse API 且强制 `license=cc0,pdm`，仅显示 CC0 / 公共领域（PDM）图片；接口不可用或限流时自动回退到随软件附带的原创 CC0 壁纸。
- **壁纸示例** 4 张同为原创 AI CC0 壁纸。
- 用户自己添加或上传的图片版权归用户本人，软件只在本地处理，不上传。

## 功能

- **壁纸库**：本地添加 / 拖拽导入、收藏、筛选、一键设为壁纸。
- **精选壁纸**：12 个分类（推荐、风景、自然、动物、美女专区、汽车、小清新、炫酷、星空、建筑、简约4K、4K专区）；全部 CC0 / 公共领域；换一批、设为壁纸、保存到壁纸库。
- **自动轮播**：5 分钟到每天多档间隔；来源可选本地壁纸库或在线精选（CC0 免版权）；随机顺序、立即换一张。
- **铺满方式**：填充 / 适应 / 拉伸 / 居中 / 平铺。
- **图片工具**：上传/拖拽本地图片；涂抹去水印；本地 AI 高清修复（4K / 2K / 1080P / 2 倍）；保存 PNG/JPEG/BMP、设为壁纸、原图对比、6 步撤销；不联网不上传。
- **检查更新**：侧边栏「↑ 检查更新」或设置页「版本与更新」；优先 GitHub Raw 的 `update.json`，GitHub raw / jsDelivr / Releases API 多路回退；只手动检查，不后台自动下载安装。
- **深浅主题、托盘菜单、开机自启**。

![打赏支持](src/shot_donate.png)

## 源码结构

- `src/MainForm.cs`、`UiControls.cs`、`Theme.cs`、`Wallpaper.cs`、`OnlineCc0.cs`、`DonateForm.cs`、`ImageToolsCore.cs`、`ImageToolsPanel.cs`、`UpdateService.cs`、`Program.cs`、`app.manifest`
- `update.json`：检查更新版本清单；`versions.json`、`CHANGELOG.md`：版本记录

## 编译

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ `
  /out:轻壁.exe /win32icon:app.ico /win32manifest:src\app.manifest `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
  src\Theme.cs src\UiControls.cs src\Wallpaper.cs src\OnlineCc0.cs src\DonateForm.cs src\ImageToolsCore.cs src\ImageToolsPanel.cs src\UpdateService.cs src\MainForm.cs src\Program.cs
```

## v1.6 下载

- `QingBi-v1.6-Setup.exe`：Windows 安装包（推荐）
- `QingBi-v1.6-Win.zip`：免安装版
- `QingBi-v1.6-Source.zip`：完整源码
- `QingBi-v1.6-Full.zip`：全部资料

安装包为自研安装向导，未做数字签名，SmartScreen 可能提示「未知发布者」，点「更多信息 → 仍要运行」即可。

## 版本记录

- v1.5：新增检查更新，源码与发布包上线 GitHub。
- v1.6（2026-12-30）：新增打赏支持；移除必应 / 360 壁纸，改为 Openverse CC0 / 公共领域 + 18 张原创 AI CC0 壁纸，启动清理旧缓存。
