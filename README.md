# 日富美桌宠 · Hifumi Desktop Pet

**NEW GAME! · 泷本日富美（滝本ひふみ / Takimoto Hifumi）** 的 Windows 桌面陪伴应用。支持经典 Q 版和动漫版，使用 C# 与 Windows Forms 实现。

![两套形象的跌坐、打字与起身动作](docs/preview.png)

## 桌面互动

- 鼠标轻拖即可移动。向上提起至少身高的 40% 再松开，她会跌坐、穿鞋、重新站起来。
- 拖到屏幕边缘可以藏起来。鼠标靠近时探头，拖出即可回到桌面。
- 番茄钟专注期间坐下陪伴。还能管理待办、喝水和久坐提醒。
- 可选的 Codex 本机会话状态提醒和飞书 Aily 对话入口。

## 在 Windows 上运行

需要 64 位 Windows 和 .NET Framework 4.x（含 WPF 组件）。在项目根目录用 PowerShell 执行以下命令。

```powershell
.\build.ps1
.\bin\Hifumi-3.2.exe
```

右键角色打开菜单。运行 ` .\test.ps1 ` 可以重新构建并执行 11 项检查，部分测试会短暂显示窗口。测试生成的离线动画预览位于 `work/drop31.html`。

<img src="docs/menu.png" alt="右键菜单" width="320">

[桌宠使用指南](docs/Guide.md) · [飞书 Aily 接入说明](docs/Aily.md)

## 数据与权限

打字联动仅使用键盘活动通知和控件状态。Codex 联动会读取本机会话文件来判断任务状态。两项均可在偏好设置关闭。飞书需要自行配置，应用凭证由 Windows 当前用户加密保存。仓库不包含个人配置、聊天记录或密钥。

## 项目说明

非官方同人项目。作品和角色的相关权利归各自权利人所有。仓库公开展示源码与素材，暂未附加开源许可证。

**关键词**　newgame · 泷本日富美 · takimoto-hifumi · desktop-pet
