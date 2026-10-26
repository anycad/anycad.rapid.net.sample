using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using AnyCAD.Foundation;
using AnyCAD.Simulate;
using Path = System.IO.Path;

namespace AnyCAD.Demo.Graphics
{
    internal enum CollisionDemoMode { Pair, All, Decomposition }

    /// <summary>六个入口共用场景与生命周期；不继承 TestCase，避免被示例树发现。</summary>
    internal sealed class CollisionBackendDemo : IDisposable
    {
        private sealed class Panel
        {
            internal readonly CollisionNodeWorld World = new CollisionNodeWorld();
            internal readonly List<BrepSceneNode> Nodes = new List<BrepSceneNode>();
            internal BrepSceneNode Probe;
            internal double Offset;
            internal string Caption;
        }

        private readonly string backend;
        private readonly CollisionDemoMode mode;
        private readonly Action<string, string> showError;
        private readonly List<Panel> panels = new List<Panel>();
        private readonly List<IDisposable> resources = new List<IDisposable>();
        private MaterialInstance normal, moving, warning;
        private TextSceneNode pairStatus;
        private int displayedPairCount = -1;
        private float? animationStartSeconds;

        internal bool IsPrepared { get; private set; }
        internal string LastError { get; private set; }
        internal bool[] Collisions { get; private set; } = Array.Empty<bool>();
        internal int PairCount { get; private set; }
        internal string PairCountText => "Collision pairs: " + PairCount;
        internal int HighlightedCount { get; private set; }
        internal int HullCount { get; private set; }

        internal CollisionBackendDemo(string backend, CollisionDemoMode mode, Action<string, string> showError = null)
        {
            this.backend = backend;
            this.mode = mode;
            this.showError = showError ?? ((title, message) => DialogUtil.ShowMessageBox(title, message));
        }

        internal static void EnsureBackend(string backend, uint required = (uint)EnumCollisionCapability.ConvexHull)
        {
            if (backend != "NativeMesh" && backend != "Bullet" && backend != "FCL")
                throw new ArgumentException("示例后端必须明确为 NativeMesh、Bullet 或 FCL。");
            string configured = backend == "NativeMesh" ? null : Environment.GetEnvironmentVariable(
                backend == "Bullet" ? "ANYCAD_COLLISION_BULLET_PLUGIN" : "ANYCAD_COLLISION_FCL_PLUGIN");
            if (string.IsNullOrWhiteSpace(configured)) configured = null;
            using var before = CollisionBackends.Describe(backend);
            if (backend != "NativeMesh" && (!string.IsNullOrWhiteSpace(configured) || !before.Available))
            {
                string module = backend == "Bullet" ? "AnyCAD.Simulate.Physics" : "AnyCAD.Simulate.FCL";
                string file = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? module + ".dll" :
                    RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "lib" + module + ".dylib" : "lib" + module + ".so";
                string path = configured ?? Path.Combine(AppContext.BaseDirectory, file);
                if (!Path.IsPathFullyQualified(path) || !File.Exists(path) || !CollisionBackends.LoadPlugin(path))
                    throw new InvalidOperationException($"{backend} 插件无法加载。请使用同批 SDK，并提供完整路径：{path}");
            }
            using var info = CollisionBackends.Describe(backend);
            if (!info.Available || !info.Supports(required))
                throw new InvalidOperationException($"{backend} 不支持本示例所需的碰撞能力：{info.Diagnostic}");
        }

        private T Keep<T>(T resource) where T : IDisposable
        {
            resources.Add(resource);
            return resource;
        }

        private BrepSceneNode Add(Panel panel, TopoShape shape, string name, bool movable,
            EnumCollisionGeometryPolicy policy, double x = 0, double y = 0, double z = 0)
        {
            var node = Keep(BrepSceneNode.Create(shape, normal, null));
            node.SetName(name);
            node.SetTransform(Matrix4d.makeTranslation(x, y, z));
            using var options = new CollisionNodeOptions
            {
                MotionType = movable ? EnumCollisionMotionType.Movable : EnumCollisionMotionType.Static,
                GeometryPolicy = policy
            };
            // 小型教学模型：只在准备阶段分解，查询时不会再次执行 VHACD。
            using (var decomposition = options.Decomposition)
            {
                decomposition.Resolution = 100000;
                decomposition.MaxConvexHulls = 16;
            }
            using var added = panel.World.AddNode(node, options);
            CollisionSampleSettings.Require(added);
            panel.Nodes.Add(node);
            if (movable) panel.Probe = node;
            return node;
        }

        /// <summary>捕获并构建代理；无渲染视图也可执行，供实际后端验收复用。</summary>
        internal void Prepare()
        {
            Dispose();
            LastError = null;
            try
            {
                EnsureBackend(backend);
                if (mode == CollisionDemoMode.Decomposition && !ConvexDecompositionSession.IsAvailable())
                    throw new InvalidOperationException("VHACD 不可用，无法运行多凸包示例；不会替换为单凸包。");
                string key = "collision.demo." + Guid.NewGuid().ToString("N");
                normal = Keep(MeshPhongMaterial.Create(key + ".normal"));
                normal.SetColor(ColorTable.RoyalBlue);
                moving = Keep(MeshPhongMaterial.Create(key + ".moving"));
                moving.SetColor(ColorTable.Yellow);
                warning = Keep(MeshPhongMaterial.Create(key + ".collision"));
                warning.SetColor(ColorTable.Red);
                if (mode == CollisionDemoMode.Decomposition)
                    PrepareDecomposition();
                else
                    PrepareConvexScene();
                foreach (var panel in panels)
                {
                    using var built = panel.World.Build(backend);
                    CollisionSampleSettings.Require(built);
                }
                if (mode == CollisionDemoMode.Decomposition)
                {
                    using var descriptor = panels[1].World.GetDescriptor();
                    using var bodies = descriptor.Bodies;
                    using var body = bodies[0];
                    using var shapes = body.Shapes;
                    HullCount = shapes.Count;
                    panels[1].Caption += $" ({HullCount} hulls)";
                }
                Collisions = new bool[panels.Count];
                IsPrepared = true;
                Evaluate(0);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void PrepareConvexScene()
        {
            var panel = new Panel { Caption = backend + " / ConvexHull / " + (mode == CollisionDemoMode.All ? "CheckAll" : "CheckPair") };
            panels.Add(panel);
            using var axis = new GAx2(new GPnt(-15, -15, -15), GDir.D.Z);
            using var box = ShapeBuilder.MakeBox(axis, 30, 30, 30);
            if (mode == CollisionDemoMode.All)
            {
                foreach (double x in new[] { -60.0, 0, 60.0 })
                    Add(panel, box, "Fixed " + x, false, EnumCollisionGeometryPolicy.ConvexHull, x);
            }
            else
                Add(panel, box, "Fixed", false, EnumCollisionGeometryPolicy.ConvexHull);
            Add(panel, box, "Moving", true, EnumCollisionGeometryPolicy.ConvexHull, 100);
        }

        private void PrepareDecomposition()
        {
            using var outer = ShapeBuilder.MakeBox(GP.XOY(), 100, 100, 30);
            using var notchAxis = new GAx2(new GPnt(20, 30, -5), GDir.D.Z);
            using var notch = ShapeBuilder.MakeBox(notchAxis, 60, 80, 40);
            // 布尔差形成单个凹形 BRep 节点；Group 中三个盒子会丢失单凸包对照意义。
            using var uShape = BooleanTool.Cut(outer, notch);
            using var probeAxis = new GAx2(new GPnt(-7, -7, -7), GDir.D.Z);
            using var probeShape = ShapeBuilder.MakeBox(probeAxis, 14, 14, 14);
            foreach (var policy in new[] { EnumCollisionGeometryPolicy.ConvexHull,
                EnumCollisionGeometryPolicy.ConvexDecomposition })
            {
                var panel = new Panel
                {
                    Offset = panels.Count == 0 ? -120 : 20,
                    Caption = backend + " / " + policy
                };
                panels.Add(panel);
                Add(panel, uShape, "U shape", false, policy, panel.Offset);
                Add(panel, probeShape, "Probe", true, EnumCollisionGeometryPolicy.ConvexHull,
                    panel.Offset + 50, 140, 15);
            }
        }

        internal void Evaluate(float elapsedMilliseconds)
        {
            if (!IsPrepared) throw new InvalidOperationException("碰撞示例尚未构建。");
            double phase = elapsedMilliseconds * Math.PI / 3000;
            PairCount = HighlightedCount = 0;
            for (int i = 0; i < panels.Count; ++i)
            {
                var panel = panels[i];
                panel.Probe.SetTransform(mode == CollisionDemoMode.Decomposition
                    ? Matrix4d.makeTranslation(panel.Offset + 50, 77.5 + 62.5 * Math.Cos(phase), 15)
                    : Matrix4d.makeTranslation(100 * Math.Cos(phase), 0, 0));
                panel.Probe.RequestUpdate();
                foreach (var node in panel.Nodes)
                    node.SetFaceMaterial(mode == CollisionDemoMode.All && node == panel.Probe ? moving : normal);
                using var result = mode == CollisionDemoMode.All ? panel.World.CheckAll() :
                    panel.World.CheckPair(panel.Nodes[0], panel.Probe);
                CollisionSampleSettings.Require(result);
                Collisions[i] = result.InCollision;
                var highlighted = new HashSet<uint>();
                using var pairs = result.Pairs;
                PairCount += pairs.Count;
                foreach (var pair in pairs)
                {
                    using (pair)
                    {
                        foreach (var id in new[] { pair.FirstId, pair.SecondId })
                        {
                            using (id)
                            using (var node = panel.World.FindNode(id))
                            using (var brep = BrepSceneNode.Cast(node))
                            {
                                if (brep == null) throw new InvalidOperationException("碰撞对象对无法映射到节点。");
                                brep.SetFaceMaterial(warning);
                                highlighted.Add(brep.GetUuid());
                            }
                        }
                    }
                }
                HighlightedCount += highlighted.Count;
            }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (pairStatus == null || displayedPairCount == PairCount) return;
            pairStatus.SetText(PairCountText);
            pairStatus.Update();
            displayedPairCount = PairCount;
        }

        private TextSceneNode ShowOverlay(IRenderView render, string text, float y)
        {
            // 像素坐标的屏幕叠加层，不参加三维场景的包围盒和 ZoomAll。
            var label = Keep(TextSceneNode.Create(text, ColorTable.White, 18, true));
            label.SetPickable(false);
            var window = Keep(new WindowNode2D(label, 18, y));
            window.SetPickable(false);
            render.ShowSceneNode(window);
            return label;
        }

        internal void Run(IRenderView render)
        {
            try
            {
                Prepare();
                foreach (var panel in panels)
                {
                    foreach (var node in panel.Nodes) render.ShowSceneNode(node);
                }
                if (mode != CollisionDemoMode.Decomposition)
                {
                    // 轨迹标记包含完整往返范围，初始缩放不会裁掉另一端的移动体。
                    var lineMaterial = Keep(LineMaterial.Create("collision.path." + Guid.NewGuid().ToString("N")));
                    lineMaterial.SetColor(ColorTable.Gray);
                    using var path = GeometryBuilder.CreateLine(new Vector3(-120, -22, 0), new Vector3(120, -22, 0));
                    var guide = Keep(PrimitiveSceneNode.Create(path, lineMaterial));
                    guide.SetPickable(false);
                    render.ShowSceneNode(guide);
                }
                string caption = mode == CollisionDemoMode.Decomposition
                    ? backend + $" | Left: single hull | Right: VHACD ({HullCount} hulls)"
                    : panels[0].Caption;
                ShowOverlay(render, caption, 28);
                string colors = mode == CollisionDemoMode.All
                    ? "Blue: fixed   Yellow: moving   Red: collision"
                    : "Blue: separate   Red: collision";
                ShowOverlay(render, colors, 52);
                pairStatus = ShowOverlay(render, PairCountText, 76);
                UpdateStatus();
                render.ShowCoordinateGrid(false);
                render.EnableAnimation(true);
            }
            catch (Exception e) { Fail(render, e); }
        }

        internal void Animation(IRenderView render, float timeSeconds)
        {
            if (!IsPrepared) return;
            try
            {
                // Viewer.GetTimeTicks 和宿主回调传入秒；Evaluate 的内部协议为毫秒。
                animationStartSeconds ??= timeSeconds;
                Evaluate((timeSeconds - animationStartSeconds.Value) * 1000f);
                render.RequestDraw(EnumUpdateFlags.Scene);
            }
            catch (Exception e) { Fail(render, e); }
        }

        private void Fail(IRenderView render, Exception error)
        {
            Exit(render);
            render.ClearAll();
            LastError = error.Message;
            showError("碰撞示例：" + backend, LastError);
        }

        internal void Exit(IRenderView render)
        {
            render.EnableAnimation(false);
            Dispose();
        }

        public void Dispose()
        {
            IsPrepared = false;
            animationStartSeconds = null;
            pairStatus = null;
            displayedPairCount = -1;
            foreach (var panel in panels) panel.World.Dispose();
            panels.Clear();
            for (int i = resources.Count - 1; i >= 0; --i) resources[i].Dispose();
            resources.Clear();
            HullCount = PairCount = HighlightedCount = 0;
            Collisions = Array.Empty<bool>();
        }
    }
}
