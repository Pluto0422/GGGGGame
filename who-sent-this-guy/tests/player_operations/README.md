# D 首轮玩家操作测试场

在 `who-sent-this-guy/` 下执行。使用 Godot 4.7.2 **.NET 版**和 .NET 8 SDK。下文的 `godot` 指向该版本的可执行文件。

```sh
dotnet build Who_sent_this_guy.csproj
godot --headless --editor --import --rendering-method gl_compatibility
godot res://tests/player_operations/player_operations_test.tscn
```

也可在 Godot 编辑器打开该场景并按 F6。场景启动后默认选择普通模拟服务。WASD 移动，鼠标瞄准，Esc 释放鼠标，单击画面恢复控制。

## 人物与场景

配送员沿用 [尺寸验证场景](../../greybox/scale_validation.tscn) 的 `PersonD` 比例。帽檐、发际线和肩袖构成角色轮廓，手套、袖口、工靴和后背邮包随对应部位移动。下图是同一角色在 Godot 内的正面、抓持侧面、背面和装备凝胶枪时的外观。

![配送员模型与手势](evidence/courier-poses.jpg)

空手走动时双臂摆动。用 **E** 抓住货物后，两臂会随确认的抓持状态向前抬起。按 **V** 可以从背后观察，再按一次返回第一人称。松手后按 **Q** 装备凝胶枪，两种视角分别显示镜头工具和右手工具。按 **1** 重置，双手恢复空手姿势。

![港湾配送站实机画面](evidence/courier-yard.jpg)

| 用例 | 操作 | 验收时观察 |
|---|---|---|
| D01、D03 | 走近货车车厢，按 V 两次 | 人物实际移动，第一人称切到模拟座位观察镜头，再恢复第一人称 |
| D04 | 空手瞄准笼体边缘按 E，移动，按 E 松手 | 准星显示实体 101。101 同时显示 P2、P1，离笼鸡 102 显示 P3。松手后两个队友继续持有各自实体 |
| D05 发射 | 按 1 复位，Q 装备，对准笼体裸露表面按 F 或单击 | 显示 Fired，库存 2/3 → 1/3，新胶块出现在命中点 |
| D05 回收 | 准星移到新胶块，按 R | 显示 Recovered，库存回到 2/3，胶块消失 |
| D05 满枪 | 按 2，再按 Q，对准笼前橙色胶块按 R | 显示 GelGunFull，保持 3/3，胶块保留 |
| D05 抢收 | 按 3，再按 Q，对准笼前橙色胶块按 R | 模拟另一人抢先回收，显示 GelAlreadyRecovered，保持 2/3，胶块消失 |

1、2、3 会重建对应场景状态并递增回合编号。每回合从空手开始，持货时须先 E 松手再切枪。本轮测试配置采用站高 1.20 米、眼高 1.02 米、碰撞直径 0.80 米、移动速度 3 米/秒、瞄准距离 5 米、抓持距离 1.6 米和容量 3。P1 是本地玩家，P2 和 P3 是模拟抓持者。

## 独立复跑

```sh
godot --headless res://tests/player_operations/player_operations_test.tscn -- --verify
```

自动回归以 Godot 的物理帧推进同一个场景，驱动移动、镜头、射线命中和交互入口，核对按实体分组的参与者、枪库存及胶块保留或移除。另行检查双手抓持、第一人称与第三人称各自的工具挂点，以及回合重置后的空手姿势。失败退出 1，通过打印 `P1 PASS` 并退出 0。录像使用兼容渲染器和相同的回归入口，以半速回放方便读 HUD。

## 回交记录

| 项目 | 结果 |
|---|---|
| 分支 / 采用基线 | `d/player-p0-p1`，上游 main 的 `151bd700bc4c095db73ab5a7adc154fe5120ac1f`，与 E 的共同起点待 B 确认 |
| 测试代码 | `6324ee729c69174a6583d2a20afa53f0aab14ea8`，API v0.6，Godot 4.7.2.stable.mono.official.ed1daf0bf，SDK 8.0.428 |
| P0 / D11 | 共同工程和玩家分支均构建成功，0 警告、0 错误 |
| P1 / D01、D03、D04、D05、D11 | 1 个本地玩家，2 个模拟 ID。普通图形启动、无窗口回归及图形回归退出 0 |
| 验收 | D 自测通过，E 互审、B 验收待办。P2～P4 随后续派发。真实服务、车辆座位、联网竞争和 CI 待验 |

- [基线构建](evidence/baseline.log) · [D 分支构建](evidence/build.log)
- [回归与请求记录](evidence/p1.log) · [场景录像](evidence/p1.mp4)

`PlayerOperations` 只依赖共享的抓持、凝胶接口和请求键工厂。测试场的 `Reset` 注入 `MockServices`，HUD 读取确认的参与者与绝对库存。后续真实联调由装配处传入 E 的服务、会话请求键工厂和玩家 ID。本场的胶块为交互占位；凝胶约束、货物受力和真实座位确认在 E 服务就绪后验证。
