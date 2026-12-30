# 《雨落之后》v7.1 ｜ 温室合奏

《雨落之后》是一个为 Quest 3 制作的温室互动体验。用手柄引导水珠、吹开花朵、带着光虫在捕蝇草间穿梭，最后与希尔芙合奏。也可以在 Windows 桌面用鼠标和键盘预览。

## 下载与打开

1. 在仓库主页点击 **Code → Download ZIP** 并完整解压，或直接用 Git 克隆仓库。
2. 在 Unity Hub 安装 **Unity 6000.6.12f1**。选择 **Projects → Add → Add project from disk**，选中同时包含 `Assets`、`Packages` 和 `ProjectSettings` 的文件夹。
3. 首次打开时请联网，等待 Unity 恢复依赖并导入资源。仓库包含包清单、锁文件、场景、模型、纹理、字体和音频。无需另装 Git LFS 或运行素材生成脚本。
4. 打开 [AfterRain.unity](Assets/RainGarden/Scenes/AfterRain.unity)，关闭 Quest Link 后点击 **Play**。按 **Tab** 查看自动演示，再按一次回到手动模式。用鼠标左键拖动，按 **1–4** 跳到对应环节，按 **R** 重来。

## 构建与检查

| 目标 | 操作 |
| --- | --- |
| Windows 预览 | 在 Build Profiles 选择 Windows x64，关闭 Standalone 的 Initialize XR on Startup。使用 **Rain Garden → Windows → Build preview**。首次输出到 `Builds/Windows/RainGarden.exe`。 |
| Quest 3 | 安装 Android Build Support、SDK、NDK 和 OpenJDK，切换到 Android，选择 **Rain Garden → Quest 3 → Build APK**。现场校准请打印[定位墙码](Docs/BGQR-LAB-01-15x15cm.pdf)，保持 100% 实际大小。 |
| Windows 脚本 | [Open-RainGarden.cmd](Open-RainGarden.cmd) 直接打开主场景。[Check-RainGarden.cmd](Check-RainGarden.cmd) 在关闭编辑器后运行回放检查。若 Unity 使用自定义安装目录，可先将环境变量 `UNITY_EXE` 指向对应的 Unity.exe。 |

## 素材与版本记录

角色原模型由疲柚制作，角色版权依随附说明标注为《奶块》官方。详见[希尔芙模型说明](Assets/AfterRain/Sylph/Notes.txt)和[字体许可](Assets/StreamingAssets/GardenFonts-OFL.txt)。工程保留原录音、演奏分轨和节拍数据。

本仓库提供 Unity 源工程。下文记录了不同版本的测试、素材制作和现场操作。其中 `work/` 中的历史截图、原始日志、离线工具，以及已打包的 APK 和 Windows 播放器仅在原开发环境中使用，下载后可直接从上面的步骤开始。

## Quest 3 游客引导与三台交互更新

- 开机扫描墙码时，游客只看到取景与定位提示。已绑定的场地在定位成功后直接进入第一站。游客会看到「雨落之后　·　用右手柄和植物合奏」、1 号水弦台和当前方向或操作。无需等片头播完。第一滴水落入猪笼草后，原有片名淡入，光灵出现。
- A 台先指向发光叶尖。按住右手柄食指扳机，叶片轻弯，笼口亮起，向笼口拖动，水珠逐渐变大。松手过早可重试。迟疑时光点仍会示范。
- B 台按住右手柄扳机，在瓶口向上挑开一株，每株吹开下方相应的紫花。松开扳机，指向已开的紫花左右挥动，花朵顺风依次摇曳，花瓣、铃声与震动回应手势。横挥不会连开瓶盖。全部开花后，跟随花间亮点继续挥动，也可以点花演奏。正常停留约 7.5 秒，投入互动可延长，转向下一台可提前离开。
- C 台把光虫带近发光的夹叶。擦过边沿可能扑空，不增加进度。中央两株之后，在亮起的候选中亲自逗三株，光虫会绕手柄飞一圈。无需等待，任一端都可以起扫。八株追咬震动逐渐增强。过门时光粒汇成光球，希尔芙从球心显形，球面散成星点。合奏时间轴、谢幕和音乐沿用原版。
- 工作人员操作保留。扫描期间短按左手 Y 可跳过，按下左摇杆可重新扫描。第一次识别未绑定的墙码时，短按并松开左手 X 才会绑定。需先调整时，长按左手 X 2.5 秒直接进入摆放菜单，确认第三台后才写入。正常体验时仅在长按左手 X 进入的编辑菜单中显示左手柄指引。左手 Y 长按 2.5 秒仍可重玩。

## Quest 3 离线墙码定位版

左手扳机负责移动，摇杆前后调距离、左右转朝向，松开后短按 X 确认。详见下方操作说明。

先扫描墙上 BGQR-LAB-01，定位后进入用户模式。工作人员长按左手 X 2.5 秒进入编辑模式。左手柄负责摆台和管理，右手柄供游客演奏。详见[校准和运营](#quest-3-校准和运营)。下方 v6 系列的构建截图和验收日志仅供历史对照。

## 本版复核

- 手动和自动演示均使用现场单手柄文案。移除屏幕快捷键条、桌面操作说明和键鼠文案替换。按键只用于开发调试。
- 希尔芙在合奏开场时根据眼高和站位确定飞行弧线，之后不随抬头改变高度。默认台距 1.95 米、眼高 1.60 米时，视点到双眼中心的最大仰角约 29.5°。按每秒 72 帧测量，人体实际头颈角度和场地效果仍待现场复核。
- 双膝接近时按前后距离调整开度，保留有前后间隔的交叉步。修正猫跳、提膝旋转和侧伸方向，足背跟随屈膝平面。谢幕改为低位后撤、一次屈膝、起身送雨。增加裙摆、发束、袖缘和翼面避让。
- 保留合奏前 50 秒、原独奏、六个尾声事件和 55.5 秒的送雨声。只调整植物伴奏末段的低频、气流和水滴强度。若按下文旧流程重建音轨，请先恢复 v7 对应的原始伴奏和 CodaMap，再将备份目录下的 Assets/RainGarden/Resources/Ensemble/River 作为 `work/V71Tools/finish_tail.py --source` 的参数，附加 `--apply`。脚本会先比对输入与目标哈希。
- 本版测试摘要（`work/V71Tools/Review/Acceptance.log`）　音频实测（`work/V71Tools/TailQC.json`）　腿部与谢幕画面（`work/V71Tools/Review/`）

本次修改沿用 Unity 6000.6.12f1 和 AfterRain 场景。Quest 3 使用下文的三台校准、自动恢复和左右手分工。Windows 预览沿用模拟温室，台位供看效果，不代表场馆实测坐标。项目里已有的 Quest APK、旧录音、旧截图和 v6 验收报告都属于历史版本。

## Windows 开发调试

双击单文件版即可。首次启动会将 Unity 播放器和资源校验并释放至 `%LOCALAPPDATA%\RainGarden\Preview`，后续启动按内容版本复用。需要 64 位 Windows 和 .NET Framework 4.8。

| 操作 | 效果 |
| --- | --- |
| 按住鼠标左键拖动 | 将叶尖拖到笼口、连接亮珠、横挥琴弦、向上掀盖、横扫夹叶 |
| 移动鼠标 | 指向植物、带动光虫，合奏时跟随希尔芙挥动 |
| Tab | 从头自动演示，再按一次回到手动开场 |
| 1 / 2 / 3 / 4 | 手动进入接雨、管风、节拍、合奏 |
| 右键拖动，WASD，Q / E | 自由观察、移动、降低或升高视点 |
| F | 回当前展台，恢复自动跟随 |
| P | 暂停或继续 |
| R / F11 / Esc | 手动重开、全屏切换、退出 |

## v7 历史调整记录

- 新声部在加入时短暂突出，原有声部轻轻退让，在两拍内恢复。连弦时补上即时接触声。三次指挥可从原展台引出水滴、管风、夹叶的声音与植物动作。无动作时仍可听完原合奏。
- 自由演奏的 A 台基础停留约 3.53 秒，B 台约 4.55 秒。动态节奏开启时，继续演奏可多留一个小节。失去手柄追踪时暂停自动接力。第一滴需先有一次操作尝试，连续两次拖动失败时提前示范。
- 希尔芙的虹膜调为灰紫与湖蓝。抬腿时裙面根据双腿和小腿的体积让位，手臂、翅膀和发束按各自姿态避让。保留原来的舞蹈、音乐时间轴和掌心送雨。骨骼包络只近似真实表面。

## 重建 Windows 预览（单文件封装需要原开发环境）

切换至 Windows x64，保持 Standalone 的 Initialize XR on Startup 关闭。选择 Rain Garden → Windows → Build preview。在项目根目录中用 PowerShell 将输出封装为单文件。

```powershell
& .\work\V7Windows\Pack.ps1 -PlayerDir .\Builds\Windows -OutFile .\Builds\AfterRain-v7.1.exe -Icon .\work\V7Windows\Garden.ico
```

主程序名为 RainGarden.exe。重复构建会创建 Windows-2、Windows-3 等目录，请按控制台 GARDEN_WINDOWS 输出的路径更新 PlayerDir。包装器会包含运行目录下的文件。传入 `-smokeTest` 可走完整自动演示并记录 WINDOWS_TOUR，原始播放器传入 `-gardenControlsTest` 可通过 Unity 输入系统模拟键鼠检查。

## v6.1 历史说明


# 《雨落之后》v6.1 ｜ 宁波植物园食虫植物馆 MR

Unity 6000.6.12f1 · URP 17.6 · OpenXR · Meta XR Core 205.0.0 · Quest 3 内测版

希尔芙原画与 Unity 对照（`work/Review/Sylph-6.1.html`）　本次脸部源文件（`work/V6Tools/Sylph/README.md`）　v6 历史对照与音乐试听（`work/Review/V6-Review.html`）　验收摘要（`work/Review/V6-Acceptance.log`）　音频测量（`work/Review/AudioQC-v6.json`）　安装包验证（`work/Review/QuestApkVerification.log`）

在原工程目录中，安装包保存在 `Builds/Quest3/AfterRain-Quest3.apk`。独立交付的源工程压缩包省略 APK、Unity 缓存、本机用户设置与完整原始日志。操作与检查脚本、精修资源都在包内。下列日志路径对应本机完整工程，解压后可运行检查脚本重新生成。

## v6.1 希尔芙

按原画重塑眉弓、眼睑、面颊和耳尖，调整双眼主高光和嘴角，补充带轮廓线的银白发束。重新布置上翼、下翼水滴、袖口和立体花饰。迎接动作调整了手指、脚尖和头部朝向。角色当前为 50,001 个顶点、77,562 个三角面和 10 个子网格。描边有额外绘制开销，需在真机核验。保留原演出护裙、单扳机流程、校准和时间轴。两段 Unity 监听器输出与 v6 逐字节一致。

保留 v6 系列的脚本及日志文件命名。当前 V6-Acceptance.log 和 AudioQC-v6.json 来自 v6.1 的验证。角色主预制体仍是 Assets/AfterRain/Sylph/Sylph_Rain.prefab。

## v6 基础改动

- **希尔芙**　对照随附正视图，在原模型上调整头身、手脚和上下肢长度，修整眼形、鼻尖、嘴角、脸颊与卷发。三瓣花发饰并入原发网格。使用原服装贴图的紫粉色和半透明晶紫翅翼，保留演出护裙。迎接、邀请和回应三个姿势加强了正面轮廓。新增 正面（`work/MotionReview/Greeting-Portrait.jpg`） 与 侧面（`work/MotionReview/Response-Portrait.jpg`） 检查画面。
- **植物**　猪笼草加深笼口和笼翼，茅膏菜调整腺毛、茎叶和黏液高光，瓶子草细化盖片和管口，捕虫堇分瓣展开，捕蝇草细化叶缘、内侧纹理和感应毛。微风与局部声部脉冲只作用在有权重的部分。三个展台共有 61 个植物网格，面数从 144,668 增至 158,920。原有 93 个关键对象的变换和层级不变。详见 几何检查（`work/Review/botany-geometry.json`） 和 开场边界（`work/Review/botany-bounds.json`）。
- **界面与效果**　片名、校准、操作提示和谢幕采用深青底、暖金重点、叶饰及独立进度刻度。接雨回落、拨弦波动和管风旋升有不同反馈。更新目标环、雨丝、涟漪、双虹和舞迹。花瓣围绕自身主脉在三维空间中翻转。
- **音乐**　只对已存在的二十层植物循环与合奏伴奏做离线均衡、声像和动态处理，保留原独奏录音、过门、尾声最后 7.5 秒和节拍表。触发声音时雨声最多降低约 2.62 dB，随后平滑恢复。详见 声部对照（`work/V6Tools/MixQC-v6.json`）。`master.py` 核对处理前后的哈希，重复执行不会叠加效果。

## 建议试听点

两段均为 Unity 监听器输出，48 kHz、16 位双声道。为了辨别层次，录制时关闭了环境雨声和超时辅助。实际体验默认开启两项。

| 录音 | 试听点 | 真峰值 |
| --- | --- | --- |
| 从探索到合奏（`work/Review/Transition-Aria.wav`） | 7.06 秒过门，10.59 秒合奏，31.72 秒管风接住间隙，32.77 秒大提琴进入 | −4.97 dBTP |
| 完整终场（`work/Review/Finale-Aria.wav`） | 13 秒邀请，22.19 秒大提琴，39.5 秒穹顶，53.5 秒送雨，55.5 秒到达，57.5 秒谢幕 | −3.16 dBTP |

满编探索两小节与合奏前 10 秒的电平分别为 −20.51 和 −20.34 dBFS。两段录音中的共同 30 秒逐样本一致。监听器测得 56 个录音拍点与 6 个尾声事件无采样帧漂移。现场声音还受头显扬声器、环境噪声与硬件延迟影响。

## 游览与操作

用手柄指向发光位置。移动到下一个展台时仍可回头奏响已经唤醒的植物。光灵跟随游客的朝向领路，视点始终由游客控制。

| 阶段 | 动作与回应 |
| --- | --- |
| A 接雨与织弦 | 把两片叶尖分别拖到笼口。第一滴水带出片名和光灵，第二滴补齐左右声像。把三对亮珠逐对拉到另一端，可以反向拉。每连成一根就多一个声部。张力随距离增强，未连成时提前松手或拉偏会回弹。 |
| A 一挥清风（`work/Review/AHarpWind.jpg`） | 三根弦织成后，按住扳机沿横向光带从一边挥到另一边。左右均可，原地小幅晃动不会累计。三弦依次点亮并奏出上行分解和弦，还能再挥约 2.8 秒。 |
| B 单株掀盖（`work/Review/BLift1.jpg`） · 三株（`work/Review/BLift3.jpg`） · 六株（`work/Review/BBloom6.jpg`） | 金环和向上双弧提示左起第一株未开的瓶子草。可任选闭合的瓶盖，按住扳机向上挑或快速上拂，白絮只落向同一列的捕虫堇。每次增加一层管声和一个铃点，可连续掀盖。六朵盛开后跟随亮点横挥吹动花浪，也可轻触管口和花朵演奏。 |
| C 光虫（`work/Review/CLightBug.jpg`） · 两翼（`work/Review/CSides.jpg`） · 八株追咬（`work/Review/CChase.jpg`） | 先把小光虫移到中央第 3、4 号嘴边，或瞄准后扣扳机。触碰当下扑咬，之后在第一和第三拍交替开合。两侧 1、2、5、6 号任选三株，各逗一次。金弧亮起后从任一端按住扳机掠过八株，中途松开、换手或丢失追踪后可从下一株续扫。编号从 0 起。 |
| 双虹与合奏 | 光虫冲天，雨滴逆流，八次渐强追咬后希尔芙从光球中显形。第 13、27、39.5 秒可随舞姿抬手、横挥、上举，也可全程观赏。五族植物随乐演奏，一次穹顶飞升、四次对视、掌心送雨后浮现片名和谢幕卡。 |

回放日志（`work/Review/GardenPlay.log`）含连续操作、试拉、回访、断扫与等待辅助的路径。实际用时取决于操作、停留和走位。

## Quest 3 校准和运营

在头显的「应用库 → 未知来源 / Unknown Sources」中选择「雨落之后」。系统提示需要手柄时，先拿起并唤醒手柄。应用包名为 com.ningbo.raingarden.preview。

### 离线扫码定位

1. 将 [BGQR-LAB-01-15x15cm.pdf](Docs/BGQR-LAB-01-15x15cm.pdf) 按实际大小 100% 打印。用尺量黑色图案两边最外沿，宽高均应为 15 厘米，白边留足且不计入尺寸。平贴竖直墙面，三个大方框在左上、右上、左下，避免反光。固定后不要挪动。每个使用场地仅放一张这张码。
2. 打开应用，在头显系统提示中允许本应用访问头显摄像头。正对墙码，建议约 0.5 到 0.9 米，整张码放在视野中央，保持稳定。等待 9 帧确认。图像只在本机内存短暂处理，不保存、不上传，完成或取消后关闭相机读取。
3. 首次扫码后显示三台预览。位置正确时短按并松开左手 X 绑定。如需调整，长按左手 X 2.5 秒进入编辑模式，调整并确认三台后绑定。首次预览也可以短按左手 Y 跳过。游客界面不显示这些管理操作。
4. 以后每次启动，扫同一张码，三台自动就位。用户模式直接按下左摇杆也能重扫，完成后体验从头开始。左手 Y 跳过或约 35 秒未扫到时，沿用本机场地记录，须核对实际位置。若拒绝授权，启动时暂不再提示。可在系统的应用权限中允许头显摄像头，再回到程序按下左摇杆。已绑定但本次还没定位时，长按左手 X 会先要求重扫，保护原有墙码布局。
5. 绑定后在同一场地长按左手 X 2.5 秒编辑。第 3 台确认后，同步更新三台相对墙码的位置和朝向。长按左手 Y 2.5 秒重玩无需扫码。更换场地或发现漂移时先重扫，确认位置再接待游客。
6. 调音量用头显底部的＋／－。也可短按右手柄 Meta 键，打开时间或电量区域的快捷设置，拖动音量条。

墙码中心为原点，朝墙时向右为 +X、竖直向上为 +Y、垂直指入墙内为 +Z。使用 Meta PassthroughCameraAccess 的相机标定、曝光时刻的位姿和图案几何推算墙码位置。识别后依靠 Quest 跟踪，扫描者的站位不参与布局定义。纸张变形、贴歪、远处斜扫或房间跟踪变化都会影响精度。方向差 1° 时，距码 3 米处的横向偏差约为 5.2 厘米。

### 用户模式（默认）

扫墙码定位后自动进入体验。没有完整记录时，初始位置使用默认弧形布局。游客只拿右手柄。工作人员用左手柄长按 X 2.5 秒并松开进入编辑模式，长按 Y 2.5 秒并松开从头重玩。两种操作均保留原摆位。右手 A、B 和扳机都没有管理权限。

### 编辑模式（工作人员用左手柄）

1. 长按左手 X 2.5 秒，看到「编辑」松开。三台始终可见，依次调整水弦、风与花、捕蝇草。蓝框标出当前台。
2. 按住左食指扳机，光圈就是台面中心。手柄左右指向决定方向，抬高或压低决定高度。即使旧展台很远，也可以把它带回手边。上方显示当前台中心到手柄的直线距离、台高和相对场地的朝向。
3. 左摇杆前推更远、后拉更近，左右推控制旋转。金色箭头从展台中心向游客一侧伸出。不需要握住侧键。松开扳机和摇杆，台子留在最后预览的位置。单独动摇杆仍可微调。再次按住扳机可重新移动。
4. 松开扳机后短按左手 X 确认。前两台会切换到下一台，第 3 台才一起写入。只想改一台时，其他台直接短按 X 跳过。红框表示当前台和先前展位重叠或间距太小，按提示移开，变蓝再确认。
5. 第 2、3 台短按 Y 回上一台。第 1 台短按 Y 会预览默认弧形，需逐台短按 X 才保存。编辑中长按 X 2.5 秒可取消整次编辑并恢复进入前的位置。保存和取消都从第一站重新开始。

默认弧形按生成时的头显水平方向排列，水弦在右侧 68°，风与花在左侧 68°，距人各 1.65 米。捕蝇草在正前方 1.95 米，台高均为 0.70 米。自行摆放的展台按实际落点保存。

### 游客用右手柄

用右手柄指向光圈，按住食指扳机拖叶尖、连亮珠、横挥琴弦、上挑瓶盖。B 台松开扳机，指向紫花左右挥动。C 台松开扳机带动光虫，按金弧提示按住扳机扫过八株。第一滴雨需要先尝试一次。右手跟踪中断时，先将右手柄移到身前，松开扳机再继续。左手不会接管游客操作。

### 保存和恢复

- 按住扳机移动时，程序按手柄射线和距离计算台面中心。确认时不会重新取手柄位置。完成第 3 台后，用户体验从第 1 台开始，短时间内第 1 台为金框，其他台保留蓝框。
- 离线版将三台的位置、朝向和已有尺寸写入头显本机的 rain.ensemble.layout.v2。绑定后优先使用 wallId、wallPositions、wallRotations 保存的相对位姿，另存 Quest 当前游戏区域的 Stage 坐标供跳过时使用。以真实地面和桌边作为参照，转身、走动或重新戴上头显不会让展台自动跟着人走。
- 只有一套当前布局。同一张码搬到别处重扫会带走整套布局，在别处编辑保存会替换原布局。重设游戏边界、切换房间或头显重新识别空间时，请核对实际位置。要保留原房间的记录，异地预览后长按 X 取消。卸载或清除应用数据会移除本机记录。
- 本机测试时锚点服务对这个安装包报 ERROR_PACKAGE_UNTRUSTED。墙码独立于此服务，默认关闭额外的系统锚点写入。已保存的旧锚点仍可按原逻辑读取。若未来安装包具备 Meta 持久锚点授权，RainGarden 的 persistSpatialAnchors 可选择启用额外锚点存储。
- Unity 日志 RAIN_QR 的 bound 表示初次绑定，saved 表示编辑后写入，restored 表示通过墙码恢复，fallback 表示跳过或失败。测试入口为 Ningbo.Rain.Editor.WallQrChecks.Run，包含不同视角、错误图案、重定位和保存测试。
- Unity 日志 RAIN_LAYOUT 的 saved=stage 和 restored=stage 表示本机写入和恢复。handoff=checked 的 maxShiftMm 为切换体验后约 4 秒内三个台面相对原场地坐标的最大位置变化，不衡量头显对房间的识别误差。XR_POINT_PASS 是编辑器回放结果。
- 退出应用可短按右手 Meta 键，在系统菜单里选择「雨落之后」旁的「关闭」。编辑中要先完成第 3 台保存。

| RainGarden 参数 | 作用 |
| --- | --- |
| `adaptivePacing` | 默认 A 余韵 2.8 秒、B 花浪 4.55 秒。关闭时分别为 2.55 和 4.15 秒。 |
| `assistance` | 停滞 3 秒增强提示，6 秒示范，10 秒起放宽容差，15 秒后辅助接力。编辑由工作人员完成，转向由游客完成。 |
| `passthroughMood` | 默认 Light，LUT 权重上限 0.38。Medium 上限 0.72，Off 还原。使用冷暖两张 16³ 查找表，谢幕恢复中性。 |
| `staffRehearsal` | 默认关闭。启用后左手握住侧键并同时长按 X+Y 2.5 秒跳到下一段。营业时关闭。 |
| `strokeScale`、`levels` | 默认挥动阈值倍率 1。环境、五组植物、终场旋律均有独立增益。rainDucking 调节交互时环境雨声的退让幅度，默认 0.26，设为 0 关闭。 |

## 画面与构建

Android 版使用 ARM64、IL2CPP、Vulkan 和 OpenXR 单通道立体渲染，URP 保留 4× MSAA。Android 构建处理器只在构建场景副本中去掉桌面温室，保留三组展台和透明背景。Garden Sans 和 Garden Serif 分别来自 Google Fonts 的 Noto Sans SC 2.004 与 Noto Serif SC 2.003，字重 560 与 610。两个子集保留原有字形，加入声部名与引导文案。QuestPointerReview 通过 GardenGlyphs 遍历所有运行时代码字符串，逐个调用两套字体的 HasCharacter。字体许可见 `Assets/StreamingAssets/GardenFonts-OFL.txt`。

在 Unity 切换到 Android 后选择 **Rain Garden → Quest 3 → Build APK**。批处理入口为 `Ningbo.Rain.Editor.QuestGardenBuild.Build`，支持 `-gardenApk` 指定输出路径。默认包名为 `com.ningbo.raingarden.preview`。Gradle 对启动器的 DEX 做无损压缩，保留音频的 PCM 数据。当前构建用于内部验证，正式发布需使用项目方的发布签名并核对版本要求。

RainGarden 组件下的 Quest 3 选项控制动态固定注视点渲染、系统自动锐化和本机帧时间日志。设备支持时，外围着色最高设为 Medium。日志按演出阶段或约每 12 秒汇总，开发机可用 `adb logcat -s Unity | findstr RAIN_QUEST` 查看。记录不含图像、位置或手柄轨迹。

- `refreshHz` 是设备报告的刷新率。`updateHz` 是应用更新频率。`frameP95ms` 为帧间隔的第 95 百分位，按 0.5 毫秒分桶，100 毫秒及以上合并。
- `appGpuMeanMs` 是每八帧取样的应用 GPU 平均耗时，`gpuSamples` 是有效样本数。`dropped` 是设备报告的丢帧计数增量。数值为 -1 表示设备没有提供可用数据。
- 如遇 OpenXR 警告，当前 MetaXRFeature 请求 1.1.45，Unity OpenXR 1.18.0 推荐 1.1.54，校验器提示忽略较低补丁版本的请求。保留现有 SDK，并在设备上确认启动、透视和锚点。

## 音乐结构与演出时钟

沿用工程的 [aria.wav](Assets/RainGarden/Sound/aria.wav) 和 [AriaMap.json](Assets/RainGarden/Resources/Ensemble/AriaMap.json)。录音 SHA256 为 `84804a65c3135e1a125bbeac0cb59af8543701e7993232ea49c58886e4cbf1a4`。以原录音第 16,485 帧为第一个重拍。原录音与 [concert_plants.wav](Assets/RainGarden/Resources/Ensemble/River/concert_plants.wav) 共用 48 kHz 时钟。

- [RiverMixer](Assets/RainGarden/Runtime/RiverMixer.cs) 混合 2 层水滴、3 层弦、6 层管风、3 层木拍和 6 层铃。每拍 42,353 帧，每小节 169,412 帧，八小节共 1,355,296 帧。扫满后从下一小节开始完整过门，最后 960 帧衔接循环尾响。
- 伴奏长 2,760,000 帧。合奏原点延续四族植物，合成弦在 2.8 秒内让出音头。21.128250–22.072563 秒原有的 45,327 帧空白由管风和水滴托住，22.185563 秒起配合大提琴。51.8 秒起原录音在 48,795 帧内自然收尾。
- [RainAudio](Assets/RainGarden/Runtime/RainAudio.cs) 在 56 个实录拍点内逐拍细分，按 40 Hz 包络驱动舞者。[尾声事件表](Assets/RainGarden/Resources/Ensemble/River/CodaMap.json) 从 50 秒计时，52.5 秒接管包络。55.50 秒送雨，57.50 秒谢幕。监听器的逐拍偏移（`work/Review/MixerBeatOffsets.csv`）与硬件的显示、触觉、耳机延迟分开测量。

## 预览、回归与构建

使用 `Open-RainGarden.cmd` 或打开 `Assets/RainGarden/Scenes/AfterRain.unity`。关闭 Quest Link 即可桌面预览。精简源工程包首次打开时需要 Unity 恢复 Packages 中列出的依赖。隐藏调试映射保留 WASD 移动、右键拖动转向、Q / E 调高低、左键或空格模拟扳机、P 暂停、R 复位。所有游客提示统一使用手柄文案。

关闭当前工程的 Unity 窗口后，在有图形和声音输出的 Windows 桌面运行以下命令。批处理优先使用 `UNITY_EXE` 指定的编辑器。

```bat
Check-RainGarden.cmd
Check-RainGarden.cmd full
Check-RainGarden.cmd quest
```

默认运行交互回放、音乐实录及关键帧检查。full 增加布局、双眼、动作、美术与性能检查。quest 还切换 Android，构建 ARM64 APK 并执行 apksigner 验签与 zipalign 对齐检查。包名为 `com.ningbo.raingarden.preview`，沿用预览版本号 0.1.0 和 Android Debug 签名。v6.1 指体验版本。

| 验收记录 | 核验范围 |
| --- | --- |
| GARDEN_PASS（`work/Review/GardenPlay.log`） | 30、72、90、120、144 Hz 交互，主动和辅助路径，回访，天气，触觉，商业锁，演出完成。含 STEM_PCM_PASS、STEM_SYNC_PASS、STEM_WRAP_PASS、MIXER_SYNC、MUSIC_PASS、ORIGINAL_PASS。 |
| SPATIAL_PASS（`work/Review/QuestPointerReview.log`） | XR_ARC_PASS 三种头部姿态、手动重叠拦截、六组射线、暂停与长停留、两套字体、源码及最终显示的 VR 文案。锚点后端为模拟。新增 27 项 UI_PLATE_PASS，核验双眼覆盖与亮底明暗像素。 |
| COSTUME_PASS · MOTION_AUDIT（`work/Review/SylphMotionReview.log`） | DANCE_SYNC_PASS 逐帧核验 72 Hz 舞蹈相位、包络和植物事件，另测膝腿与裙摆、手指、视线、飞升、邀请和送雨。 |
| ART_PASS（`work/Review/QuestArtReview.log`） · GARDEN_BENCH_PASS（`work/Review/GardenCostReview.log`） | 明暗和透明背景、双眼构图、状态材质、互动图、动态网格及编辑器 CPU 计时。 |
| QUEST_BUILD（`work/Review/QuestBuild.log`） · 签名（`work/Review/Signature.log`） | Android 构建、场景引用、Vulkan / OpenXR 启动设置与签名校验。 |

### 重建音频和字库（需要原开发环境）

运行时不依赖 Python 或 Node.js。重建时从工程根目录执行。源工程包已含生成结果，可直接预览。下列命令按本机环境编写，使用其他电脑时按需调整 Unity 与 Python 路径，并创建 work/CheckTemp 临时目录。音频环境使用 Python 3.12、NumPy 2.3.5、SciPy 1.18.1。字库使用 FontTools 4.69.1 和 `work/V2Tools` 中的原始字体。此机的 SciPy 位于 `work/CheckTemp/analysis`，可加入 PYTHONPATH。

```powershell
$env:PYTHONPATH = (Resolve-Path work/CheckTemp/analysis).Path
python work/V5Tools/score.py
python work/V6Tools/master.py
python work/V2Tools/subset_fonts.py
# 仅在调整生成参数后，关闭当前工程再运行对应的重建命令
$env:TEMP = (Resolve-Path work/CheckTemp).Path
$env:TMP = $env:TEMP
& E:/unity6/Editor/Unity.exe -batchmode -quit -projectPath "$PWD" -executeMethod Ningbo.Rain.Editor.BotanicalBake.Refresh -logFile "$PWD/work/Review/BotanicalBake.log" | Out-Null
& E:/unity6/Editor/Unity.exe -batchmode -quit -projectPath "$PWD" -executeMethod Ningbo.Rain.Editor.SylphPortrait.Bake -logFile "$PWD/work/Review/Portrait.log" | Out-Null
.\Check-RainGarden.cmd quest
python work/V6Tools/audit.py --apk
.\work\V6Tools\verify.ps1

```

`score.py` 重建 20 条探索循环、合奏伴奏和尾声事件表，沿用现有过门、气声和单音。验收脚本从 APK 回读 16 份原声、29 份合奏资源和两张时间表。单独运行 Unity 音频验收时可给 `Ningbo.Rain.Editor.PreviewChecks.RunPlay` 增加 `-gardenMusicOnly` 参数。完整回放图位于 Review（`work/Review`），另有手柄射线（`work/SpatialReview`）、舞姿（`work/MotionReview`）、明暗与双眼图（`work/ArtReview`）。

希尔芙沿用 `Assets/AfterRain/Sylph/Sylph_Rain.prefab`，署名见 `Assets/AfterRain/Sylph/Notes.txt`。正式展出前请核对角色、音乐及录音的展演与分发授权，并使用项目方的正式签名。现场仍需佩戴 Quest 3 复核锚点保存和重定位、实体边界、双眼合成、透视调色、手柄触感、混音、帧时间及温度。
