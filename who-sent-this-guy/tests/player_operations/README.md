# D 首轮玩家操作测试场

在 `who-sent-this-guy/` 下执行。使用 Godot 4.7.2 **.NET 版**和 .NET 8 SDK。下文的 `godot` 指向该版本的可执行文件。

```sh
dotnet build Who_sent_this_guy.csproj
godot --headless --editor --import --rendering-method gl_compatibility
godot res://tests/player_operations/player_operations_test.tscn
```

也可在 Godot 编辑器打开该场景并按 F6。场景启动后默认选择普通模拟服务。WASD 移动，按住 Shift 冲刺，空格跳跃，鼠标左右移动可转向，上下移动可抬头、低头，两种视角都支持直接环顾。Esc 或切出窗口会释放鼠标，单击游戏画面即可恢复。

## 鼠标灵敏度与流畅画面

按 **Esc** 打开「视角设置」。拖动滑块可以在 **0.25×～2.50×** 之间调节，第一人称和第三人称同步生效。「默认灵敏度」恢复 1.00×。点「返回游戏」或再按 Esc 即可继续。两项偏好会自动写入本机的 `user://player_view.cfg`，下次启动自动载入。

「流畅画面」将 3D 渲染宽高各降至原来的 60%，让远景使用较少的网格细节，并关闭太阳实时阴影和天空镜面反射。HUD、准星和设置面板按窗口分辨率显示。首次在 llvmpipe 等软件渲染器上启动时会自动开启，玩家可以手动切换。

本机在 Godot Compatibility / llvmpipe、1040×650 窗口下，以同一转头轨迹测量。每种模式预热 25 帧后采集 90 帧。标准模式帧时间中位数为 168.8 ms，第 95 百分位为 197.1 ms；流畅模式分别为 49.0 ms 和 65.3 ms。测量覆盖引擎绘帧，远程视频传输延迟另计。[实测记录](evidence/view-settings.log)

## 人物与场景

配送员沿用 [尺寸验证场景](../../greybox/scale_validation.tscn) 的 `PersonD` 比例。帽檐、发际线和肩袖构成角色轮廓，手套、袖口、工靴和后背邮包随对应部位移动。下图是同一角色在 Godot 内的正面、抓持侧面、背面和装备凝胶枪时的外观。

![配送员模型与手势](evidence/courier-poses.jpg)

空手走动时双臂摆动。用 **E** 抓住货物后，两臂会随确认的抓持状态向前抬起。按 **V** 可以从背后观察，再按一次返回第一人称。松手后按 **Q** 装备凝胶枪，两种视角分别显示镜头工具和右手工具。按 **1** 重置，双手恢复空手姿势。

### 移动与跳跃

按 **V** 从背后观察角色，再用 **WASD** 侧移、倒走或换向。起步和松键会经历加速和制动，步幅与身体倾斜随实际移动方向变化。按住 **Shift** 可冲刺。按一下 **空格** 起跳，腾空时保留水平惯性，仍可小幅调整方向。角色落地时屈腿缓冲，头顶有障碍时由角色碰撞体截停上升。

普通场的笼体按 10 kg 试装，离笼鸡按 2 kg 试装。抓住轻货后仍可低跳。按 **4** 切到 60 kg 重笼，用 **E** 抓住，再按 **空格**，等本人抓持解除后起跳。P2 继续抓笼，P3 继续抓鸡。35 kg 分界和轻货起跳速度 2.8 m/s 是本测试场的调试值。模拟场以角色抓点更新货物位置，真实货物受力需在联调时验证。

[移动与跳跃实机录像](evidence/movement.mp4) · [物理帧回归记录](evidence/movement.log)

![港湾配送站实机画面](evidence/courier-yard.jpg)

| 用例 | 操作 | 验收时观察 |
|---|---|---|
| D01、D03 | 走近货车车厢，按 V 两次 | 人物实际移动，第一人称切到模拟座位观察镜头，再恢复第一人称 |
| D04 | 空手瞄准笼体边缘按 E，移动，按 E 松手 | 准星显示实体 101。101 同时显示 P2、P1，离笼鸡 102 显示 P3。松手后两个队友继续持有各自实体 |
| D05 发射 | 按 1 复位，Q 装备，对准笼体裸露表面按 F 或单击 | 显示 Fired，库存 2/3 → 1/3，新胶块出现在命中点 |
| D05 回收 | 准星移到新胶块，按 R | 显示 Recovered，库存回到 2/3，胶块消失 |
| D05 满枪 | 按 2，再按 Q，对准笼前橙色胶块按 R | 显示 GelGunFull，保持 3/3，胶块保留 |
| D05 抢收 | 按 3，再按 Q，对准笼前橙色胶块按 R | 模拟另一人抢先回收，显示 GelAlreadyRecovered，保持 2/3，胶块消失 |

1、2、3、4 会重建对应场景状态并递增回合编号。每回合从空手开始，持货时须先 E 松手再切枪。本轮测试配置采用站高 1.20 米、眼高 1.02 米、碰撞直径 0.80 米、步行、冲刺、持货速度分别为 4、6、3 米/秒、瞄准距离 5 米、抓持距离 1.6 米和容量 3。P1 是本地玩家，P2 和 P3 是模拟抓持者。

## 凝胶拖动

按 **Q** 装备凝胶枪，瞄准鸡笼或离笼鸡，按 **F** 或单击鼠标左键发射。出生点的准星对着笼上的旧胶块，直接发射也能拖动整个笼子。确认抓持后，枪口与目标之间出现青绿色胶丝，HUD 显示「拖动中 · E 脱离」。用 **WASD** 移动，目标会稍稍落后，再追上人物。切换 **V** 镜头仍可拖动。按原抓放键 **E** 就地放开，无需重新瞄准。此时枪仍在手中，胶块仍附在目标上。瞄准自己的胶块按 **R** 可以回收，回收正在使用的胶块也会结束拖动。目标抓持已满时，已发射的胶块仍可回收。

下图从默认站位单击发射，按 V 切换第三人称，侧移后按 E 松开并继续走。可以用车尾和地上的黄线观察鸡笼的位置。

![鸡笼跟随人物横移和换向，松开后人物独自走远](evidence/gel-follow.gif)

图形输入回归使用真实的按键和鼠标事件。修复前，同一路径上的鸡笼位移为 0.00 米。修复后，鸡笼向左跟随 3.18 米。换向再松开，人物继续走了 2.70 米，笼体位移为 0.000 米。运行命令如下。

```sh
godot --rendering-method gl_compatibility --fixed-fps 30 --script res://tests/player_operations/gel_follow_test.gd
```

## 独立复跑

```sh
godot --headless res://tests/player_operations/player_operations_test.tscn -- --verify
godot --headless res://tests/player_operations/player_operations_test.tscn -- --verify-movement
godot --headless res://tests/player_operations/player_operations_test.tscn -- --verify-drag
```

自动回归以 Godot 的物理帧推进同一个场景，驱动移动、镜头、射线命中和交互入口，核对按实体分组的参与者、枪库存及胶块保留或移除。另行检查双手抓持、第一人称与第三人称各自的工具挂点，以及回合重置后的空手姿势。失败退出 1，通过打印 `P1 PASS` 并退出 0。录像使用兼容渲染器和相同的回归入口，以半速回放方便读 HUD。

拖动专项通过时打印 `GEL DRAG PASS`。它从仓库灰盒加载 PersonD，比对站立碰撞胶囊及眼点，并检查两种目标、抓持已满、空处脱离、胶块回收和迟到的发射确认。[拖动与人物核对记录](evidence/gel-drag.log)

移动专项通过时打印 `MOVEMENT PASS`。检查包括冲刺与斜向限速、空中惯性、防二段跳、落地前 0.10 秒按键缓冲、低顶棚碰撞和两种负重跳跃。

在带图形显示的环境验证鼠标输入、切换视角及窗口焦点行为：

```sh
godot --rendering-method gl_compatibility --script res://tests/player_operations/mouse_look_test.gd
```

通过时打印 `MOUSE LOOK PASS`。[镜头测试记录](evidence/mouse-look.log)

## 回交记录

| 项目 | 结果 |
|---|---|
| 分支 / 采用基线 | `d/player-p0-p1`，上游 main 的 `151bd700bc4c095db73ab5a7adc154fe5120ac1f`，与 E 的共同起点待 B 确认 |
| 测试代码 | `13eff2bc4f9e5f371eee3f9d7780169a1eca3a5c`，API v0.6，Godot 4.7.2.stable.mono.official.ed1daf0bf，SDK 8.0.428 |
| P0 / D11 | 共同工程和玩家分支均构建成功，0 警告、0 错误 |
| P1 / D01、D03、D04、D05、D11 | 1 个本地玩家，2 个模拟 ID。普通图形启动、无窗口回归及图形回归退出 0 |
| 验收 | D 自测通过，E 互审、B 验收待办。P2～P4 随后续派发。真实服务、车辆座位、联网竞争和 CI 待验 |

- [基线构建](evidence/baseline.log) · [D 分支构建](evidence/build.log)
- [回归与请求记录](evidence/p1.log) · [场景录像](evidence/p1.mp4)

`PlayerOperations` 只依赖共享的抓持、凝胶接口和请求键工厂。测试场的 `Reset` 注入 `MockServices`，HUD 读取确认的参与者与绝对库存。后续真实联调由装配处传入 E 的服务、会话请求键工厂和玩家 ID。本场的胶块为交互占位；凝胶约束、货物受力和真实座位确认在 E 服务就绪后验证。
