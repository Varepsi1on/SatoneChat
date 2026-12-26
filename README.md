# SatoneChat · 和聪音聊聊

《Chill with You : Lo-Fi Story》的非官方 Windows 插件。在房间里按 **F8**，可以打字，也可以对着麦克风说普通话。聪音的回复会显示为中文字幕，还可以用日语朗读。

**[下载 Windows 安装包](https://github.com/Varepsi1on/SatoneChat/releases/latest/download/SatoneChat-Windows-x64.zip)**　·　[版本记录与校验文件](https://github.com/Varepsi1on/SatoneChat/releases)

## 三步开始

1. 准备 Windows 10 / 11 x64、Steam 版游戏和自己的 [DeepSeek API 密钥](https://platform.deepseek.com/api_keys)。用自己的 Steam 账号正常安装游戏，至少启动一次后退出。
2. 下载上面的 **SatoneChat-Windows-x64.zip**，将整个压缩包解压到游戏目录以外的普通文件夹，双击 **Install.cmd**。安装器会从 Steam 库寻找游戏，找不到时请选择游戏的 `Chill With You.exe`。按 **1** 安装文字聊天和动作，按 **2** 另装本地朗读与麦克风。源码压缩包不带编译好的 DLL。
3. 通过 Steam 启动，进入房间，按 **F8**。只在游戏内填写密钥，选择自己看过的故事进度，保存后即可聊天。对话需要网络和 API 余额，安装程序不需要 Steam 密码或 API 密钥。

已经装好基础版，想补装语音？退出游戏后双击 **Voice.cmd** 即可。安装器会下载并校验默认的聪音音色；已经下载过的模型会复用。第一次加载模型可能较慢，之前用过基础版的玩家可在「…」菜单打开日语。已装语音的玩家更新后也请再运行一次 **Voice.cmd**，以补下新的默认音色。

## 有哪些变化

| 入口 | 用法 |
| --- | --- |
| Enter 或小键盘回车 | 房间空闲时直接展开并聚焦输入框，输入后再按回车发送。通话中按回车会挂断并转为打字。 |
| F8 或屏幕下方「聊聊」 | 展开或收起聊天。长字幕可以滚动，等待回复时可取消。 |
| 自由对话 | 参考角色性格、已选剧情阶段、当地时间和番茄钟状态回答。模型可能记错或提前透露情节。 |
| 时钟 | 翻看当前阶段最近 20 轮，点有配音的回复重听。更早的记录保留在本机。 |
| 设置 → 故事进度 | 五个阶段分别保存和检索对话。手动选择，不修改原作的剧情和存档。 |
| 麦克风 | 每次启动后首次使用需在 5 秒内再点一次确认。看到「正在听」再说普通话，停顿约 0.8 秒后自动发文字。每次说话请控制在 24 秒内。 |
| 日语开关与重听 | 本地日语合成，配简体中文字幕。点击字幕停止或重听。语音播放完毕才恢复收音。 |
| 游戏原声优先 | AI 在游戏台词结束约半秒后开口。朗读中遇到原声会暂停，之后从暂停处继续。点字幕可取消等待，发新消息会替换旧朗读。 |
| 动作开关 | 结合语境看向你、点头、摇头、眨眼或变换表情。嘴部动画跟随声音强弱。专注时动作更轻。原剧情、睡眠、移动等会限制动作。 |
| … → 听她说 | 让她先开口。也可以在设置中开启「休息时主动聊」，在前台聊天窗口展开、输入框空闲且番茄钟转入休息时尝试触发。 |
| … → 设置 | 切换 DeepSeek Flash 或 V4 Pro，修改密钥、移除密钥或清空当前进度的聊天。 |

**挂断通话**请点粉色方块。查看历史或菜单时暂停收音。切出游戏、开始打字、收起面板或持续约两分钟没有说话时自动结束。麦克风使用 Windows 默认输入设备，建议戴耳机，旁人说话和外放视频也可能触发自动发送。

## 语音、隐私和费用

- 语音组件建议预留至少 6 GB 空间。安装器会按需获取 uv、Python 3.11 及 PyPI 依赖，模型优先从 Hugging Face 下载，失败时尝试 hf-mirror.com。安装器校验模型和引导工具的 SHA-256。两套模型都在 CPU 上运行，无需单独配置显卡。
- 默认音色使用经授权提供的 **聪音（Satone）音色** `satone.safetensors`，安装器会从本仓库 Releases 下载并校验 SHA-256。也可选用自己有权使用的清晰单人 WAV 音频，转为单声道 24 kHz、16 位 PCM，命名为 `reference.wav` 放在游戏目录的 `SatoneChat\voice` 下；自定义音色优先于默认音色，移走后重启恢复默认音色。默认音色文件缺失时会回退到日语模型提供的 female_02 通用合成音色。请勿冒充真人或官方。
- 录音仅在本机内存处理，不保存或上传音频。发送时会向 DeepSeek 提交识别出的文字或手动输入、角色描述、当前阶段、时间和可取得的计时状态，以及近期和相关的历史。会参考最近 10 轮、最多 3 段相关旧对话和 8 条个人信息线索，不能保证每件事都记住。
- 发送、主动聊天和额外补译按 API 用量计费。开启日语后，如果回复缺少日文，会单独发送这条中文回复补译一次。已有日文的重听只在本机完成。
- 密钥和聊天使用 Windows 当前用户的数据保护功能加密，保存在 `%LOCALAPPDATA%\SatoneChat\session.bin`。**同一个 Windows 用户切换 Steam 账号时会共用这些数据**。多人共用电脑请使用不同的 Windows 登录账户。换电脑请自行填写密钥，聊天不会跨电脑同步。
- 不要发送密钥、会话文件或带有私人对话的截图到 Issues。若密钥泄露，请到服务商控制台撤销并更换。

## 维护与常见问题

- **按 F8 没反应**　先进入房间。Steam 更新或验证游戏文件后可能需要退出游戏并重装插件。仅支持与当前 Unity Mono 加载方式兼容的 Windows 版，游戏更新可能导致不兼容。
- **语音装不完**　文字版可先用。检查网络和磁盘空间，重新运行 Voice.cmd。无法获取解释器时可先安装 Python 3.11 x64。请勿移动安装后的虚拟环境或删除它所依赖的 Python。
- **麦克风没声音**　检查 Windows 默认输入、静音状态和桌面应用麦克风权限。换设备后重新开通话。
- **停用**　退出游戏，双击安装包中的 **Remove.cmd**。停用会移除插件加载项和相符的插件 DLL，保留聊天、模型及备份。确认停用后，可自行移除游戏目录里的 SatoneChat 文件夹释放空间。清空所有聊天和密钥需另行删除上述 session.bin。
- **更新人设**　可编辑游戏目录的 `SatoneChat\聪音.txt`，使用 UTF-8 保存，重启生效。重装遇到不同版本时会保留现有人设并提供 `.new` 文件。

## 从源代码构建

准备 .NET SDK 8 或更新版本、已安装的 Steam 游戏。请在源码根目录运行 PowerShell，将示例路径改为本机的游戏目录。

```powershell
.\SatoneChat\build.ps1 -GamePath 'D:\SteamLibrary\steamapps\common\Chill with You Lo-Fi Story'
.\Pack.ps1
```

构建只引用本机游戏的托管程序集。发行包按固定清单打包，不分发游戏本体、第三方模型、虚拟环境、API 密钥或用户数据。

## 致谢

日语朗读使用 [Kyutai Pocket TTS](https://github.com/kyutai-labs/pocket-tts) 和 [takuma104 的 Pocket TTS Japanese CC](https://huggingface.co/takuma104/pocket-tts-ja-cc)。日语权重按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 授权，权重未改动，配置中的模型和分词器路径改为本地路径。默认聪音音色 `satone.safetensors` 由项目维护者提供并获授权使用；相关权利归其权利人所有。中文识别使用 [faster-whisper](https://github.com/SYSTRAN/faster-whisper)、[Whisper small](https://huggingface.co/Systran/faster-whisper-small) 和 [Silero VAD](https://github.com/snakers4/silero-vad)。

本项目与游戏开发商、发行商及配音演员没有隶属关系。原作名称、角色和素材归各自权利人所有。请自备正版游戏，并遵守各依赖及服务的使用条款。
