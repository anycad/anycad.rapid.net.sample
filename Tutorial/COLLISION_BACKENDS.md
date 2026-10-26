# 多后端碰撞与百万点点云示例

在“运动仿真 → 仿真”中选择以下入口，也可按中文标题、后端或“碰撞”“点云”标签搜索。入口共用 Advanced 场景代码，由 WinForms、WPF、Avalonia 自动发现，不依赖 Robot 或启动规划。

| 示例类（省略 Simulation_） | 后端 | 内容 |
| --- | --- | --- |
| BulletCollisionPair / FclCollisionPair | Bullet / FCL | 单凸包双体动画，直接调用 CheckPair |
| BulletCollisionAll / FclCollisionAll | Bullet / FCL | 多个 Body，CheckAll 后通过 FindNode 着色 |
| BulletCollisionDecomposition / FclCollisionDecomposition | Bullet / FCL | 同一 U 形节点的单凸包与 VHACD 多凸包对照 |
| NativePointCloudCollision | NativeMesh | 百万点采样球点云与可动凸包盒 |
| BulletPointCloudCollision | Bullet | 同一百万点场景 |
| FclPointCloudCollision | FCL | 同一百万点场景 |

这九个入口明确选择后端与几何策略，不受 `ANYCAD_COLLISION_BACKEND`、`ANYCAD_COLLISION_PROXY` 或 `ANYCAD_COLLISION_PLUGIN` 影响。两个原有入口 Collision / Collision2 继续支持这些配置，默认 NativeMesh / TriangleMesh。

## 看什么

CollisionAll 中，固定体为蓝色，分离的移动体为黄色，碰撞双方为红色。Pair 和 Decomposition 中，分离为蓝色，碰撞双方为红色。左上角显示后端、策略、图例和碰撞对象对数量。

多凸包对照左侧使用单凸包，右侧使用 VHACD。输入是一个布尔差生成的 U 形凹几何节点，不能用 Group 中三个独立盒子代替。探测体进入 U 形间隙时，单凸包填平了间隙而报告碰撞，多凸包仍然分离；进入实体壁面后两侧均碰撞。右侧显示实际生成的凸包数量。代理只在初始化时生成，动画中不会执行凸分解。

### 百万点场景

一个 POINTS 节点包含两个分离的采样块，每块 `100×100×50` 点，总计 **1,000,000 点**。左块 `x=[-60,-20]`，右块 `x=[20,60]`，两块 `y/z=[-30,30]`。点云静态，探测盒为可动的 `10×10×10` 单凸包。

节点选项显式使用 `PointCloud` 和 `PointRadius=0.8`。每个点表示一个半径为 0.8 **模型单位**的采样球，点云表示这些球的并集，保留间隙。屏幕上的点大小仅影响绘制，不改变碰撞半径；不会创建百万个球形渲染节点。

探测盒中心 `x=90*cos(2πt/6)`，6 秒往返。点云球心始终为蓝色，探测盒分离为黄色、碰撞为红色。初始化生成点数据并构建索引，运行期只更新盒的位姿并调用 `CheckPair`。

| 相对时间（秒） | 预期状态 |
| --- | --- |
| 0 | 右侧分离 |
| 0.75 | 进入右侧采样块，碰撞 |
| 1.5 | 中央间隙，分离 |
| 2.25 | 进入左侧采样块，碰撞 |
| 3 / 6 | 左端 / 返回右端，分离 |

采样球与实体相交或完全包含时碰撞；三角网格只表示表面，封闭网格内部未触及表面的球不碰撞。固定的正均匀缩放会烘焙到球心和半径，非均匀缩放、剪切和反射明确失败。修改几何或 Group 内部变换需要显式重建。

### 时间、视图与失败

真实宿主 `Viewer.GetTimeTicks` 和动画回调使用**秒**。控制器减去首帧时间建立相对时间，再设置绝对位姿；重新进入会重置起点。原六个控制器在入口转换为内部的毫秒约定，点云控制器直接使用秒。

文字使用固定 18 像素的 `WindowNode2D` 叠加层，不进入三维包围盒。灰线覆盖完整运动范围，防止 ZoomAll 裁掉另一端或文字挤压模型。

初始化前检查后端能力，多凸包另检查 VHACD。失败显示状态与诊断，停止动画、清理资源，允许切换或重新进入；不会自动切换后端或代理。

## 同批本地 SDK

本分支保留 dev 的 NuGet 版本，不猜测或发布新版本。**合并及运行前置依赖**：SDK 必须同时提供 `CollisionScene`、`CollisionNodeWorld`、PointCloud 形状/策略/半径选项以及匹配的原生插件。本轮以同批本地 SDK 验证；正式使用 NuGet 前须确认发布包已包含这些 API。

`AnyCADLocalSdkDir` 指向托管 SDK。WinForms 及实际依赖需要 `AnyCAD.*.NET.dll`：Foundation、Exchange、Platform、Simulate、PointCloud、Manufacturing、Engineering、QuickSolid、WinForms。MFG/PTC/FEM 保持 dev 的独立程序集结构。

`AnyCADNativeSdkDir` 指向匹配的原生运行目录，包含 NETHost、底层依赖、Physics/FCL 插件、JSON 和 assets。构建复制运行文件到隔离输出；本地 SDK 模式替换上述模块的包引用。更换 SDK 时清理该隔离输出，避免遗留旧 DLL；不要混用旧 NETHost 或插件。

```powershell
$managed = 'C:/path/to/managed-sdk'
$native = 'C:/path/to/native-sdk'
dotnet build AnyCAD.WinForms.App/AnyCAD.WinForms.App.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -p:AnyCADNativeSdkDir=$native
& ./artifacts/local-sdk/AnyCAD.WinForms.App/bin/Release/net8.0-windows/AnyCAD.WinForms.App.exe
```

## 插件配置

NativeMesh 内置。Bullet/FCL 优先查询注册表；尚未注册时，从应用目录组成完整路径并显式加载 `AnyCAD.Simulate.Physics.dll` / `AnyCAD.Simulate.FCL.dll`（其他平台使用对应库后缀）。可分别覆盖完整路径：

```powershell
$env:ANYCAD_COLLISION_BULLET_PLUGIN = 'C:/path/to/runtime/AnyCAD.Simulate.Physics.dll'
$env:ANYCAD_COLLISION_FCL_PLUGIN = 'C:/path/to/runtime/AnyCAD.Simulate.FCL.dll'
```

即使后端已注册，错误的显式路径也会报告失败。插件或 VHACD 不可用时保留示例入口，点击后显示原因，不导致应用退出。移动复杂体在 Bullet/FCL 示例中显式选择凸包代理。

## 验证

独立项目只引用 Foundation / Simulate，无需渲染视图。验证九个新入口的唯一性、构造与元数据，排除辅助类；运行真实后端的分离、相交、U 形间隙、对象映射、动画入口的秒单位、完整周期、失败清理和重入复位。百万点同时核对数量、采样范围、半径、各时间点的结果、CheckPair / CheckAll、材质与状态文字。

```powershell
dotnet run --project tests/CollisionSamples/CollisionSamples.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -- $native
# 新进程验证插件缺失、相对路径和初始化失败，不回退：
dotnet run --project tests/CollisionSamples/CollisionSamples.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -- $native --missing
# 只运行点云契约烟测：
dotnet run --project tests/CollisionSamples/CollisionSamples.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -- $native --point-cloud
# 使用完整、同 API 的 VHACD 关闭 SDK 检查分解不可用：
dotnet run --project tests/CollisionSamples/CollisionSamples.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -- C:/path/to/vhacd-off-sdk --no-vhacd
```

WinForms 验收驱动只在显式开关下编译。它通过示例树选择全部 11 个碰撞入口并重复切换，截图核对三维范围；另外保持真实宿主动画开启，让两个 All 示例及三个百万点示例各播放至少一个完整周期，确认出现红色后恢复，计数、颜色与查询一致。

```powershell
dotnet build AnyCAD.WinForms.App/AnyCAD.WinForms.App.csproj -c Release `
  -p:AnyCADLocalSdkDir=$managed -p:AnyCADNativeSdkDir=$native -p:AnyCADCollisionSmoke=true
& ./artifacts/local-sdk/AnyCAD.WinForms.App/bin/Release/net8.0-windows/AnyCAD.WinForms.App.exe `
  --collision-smoke C:/path/to/verification-output
```

本轮宿主运行验收范围是 Windows WinForms。WPF/Avalonia 共用入口与场景代码，未宣称完成这两个宿主的运行验收。截图、报告和构建输出留在忽略目录，不进入 MR。
