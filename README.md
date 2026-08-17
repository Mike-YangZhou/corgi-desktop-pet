# Q版柯基桌宠

这是一个 Windows 免安装桌宠。双击 `release\CorgiDesktopPet.exe` 即可运行，无需安装 .NET，也不会添加开机启动项。

## 操作

- 左键点击：随机触发摇尾巴或歪头。
- 左键拖拽：把柯基移动到任意显示器。
- 右键：暂停/继续、切换置顶、调整大小、恢复位置或彻底退出。
- 右键“拿出食物”：选择狗粮、肉骨头或小饼干，再把食物拖到柯基嘴边。
- 重复启动：不会产生多个实例，会唤醒已有的柯基。

饱腹度会在约两小时内从满值降到 0；程序关闭期间也会按时间自然下降。设置与饱腹值保存在 `%LOCALAPPDATA%\CorgiDesktopPet\settings.json`。删除该文件即可恢复默认设置。

## 重新构建

在项目目录执行：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o release
```

项目不访问网络、不播放声音，也不写注册表、启动文件夹或计划任务。
