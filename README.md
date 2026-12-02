# BingWallpaper2
必应每日壁纸2，基于WPF重构，全新界面

![网站截图](/example.png)

### 软件介绍
利用Bing每日图片每天自动设置电脑壁纸

### 主要功能
- 获取当天Bing每日图片并下载
- 设置电脑壁纸
- 修改图片尺寸
- 更改电脑壁纸契合度
- 开机自动设置壁纸
- 后台常驻，每天零点更新壁纸
- 近期壁纸一键下载
- 在「相册」浏览最近 30 天的壁纸，点击缩略图查看大图，可将选中的图片设为壁纸

### 更新内容：
- 将WinForm项目BingWallpaper重构，基于WPF开发，采用更合理的架构设计，全新视觉体验；
- 增加下载近七天壁纸功能；
- 修复大量Bug；
- 更夺功能正在添加。

### 从源码构建

在 Windows 上安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，然后在仓库根目录运行下列命令。

```powershell
dotnet build BingWallpaper2/BingWallpaper2.sln --configuration Release
dotnet test BingWallpaper2/BingWallpaper2.sln --configuration Release --no-build
```

生成的程序位于 `BingWallpaper2/Release/`。运行 `必应每日壁纸.exe`，并将同目录下的 `AutoRunning.exe` 和依赖文件一起保留。程序运行需要 Windows 提供的 .NET Framework 4.7.2 或更高版本。

### 运行和迁移

- 壁纸默认保存到 `%LOCALAPPDATA%\BingWallpaper2\Image`，设置和日志也存放在此应用的用户数据目录。首次保存时会沿用当前安装目录中的旧 `Config\Setting.config` 配置。已有图片目录可在设置中继续选择使用。
- 开机启动和开机换壁纸按 Windows 用户分别配置。旧版本若设置过全局启动项，可在 Windows 启动应用设置中关闭旧条目。
- 相册优先使用 Bing 中国版的近期记录，并通过 [Bing Wallpaper Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive) 补齐历史日期。缩略图和大图均从 Bing 加载。
- 后台程序会在设定时间更新壁纸。休眠错过时间时，程序会在恢复后尝试补跑，直到取到当天图片并成功设置。
- 程序内的更新按钮打开 [GitHub 发布页](https://github.com/Lichtung-cahm/BingWallpaper2/releases)。Windows 构建产物也可在成功的 GitHub Actions 运行中下载。
