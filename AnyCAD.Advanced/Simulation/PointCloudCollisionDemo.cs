using System;
using System.Collections.Generic;
using AnyCAD.Foundation;
using AnyCAD.Simulate;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>三个入口共用的百万点场景；只在准备时生成点数据和构建索引。</summary>
    internal sealed class PointCloudCollisionDemo : IDisposable
    {
        internal const int PointCount = 1000000;
        internal const double PointRadius = 0.8;
        private readonly string backend;
        private readonly Action<string, string> showError;
        private readonly List<IDisposable> resources = new List<IDisposable>();
        private CollisionNodeWorld world;
        private PrimitiveSceneNode cloud;
        private BrepSceneNode probe;
        private MaterialInstance moving, warning;
        private TextSceneNode pairStatus;
        private int displayedPairCount = -1;
        private float? animationStartSeconds;

        internal bool IsPrepared { get; private set; }
        internal string LastError { get; private set; }
        internal bool InCollision { get; private set; }
        internal int PairCount { get; private set; }
        internal double ProbeX { get; private set; }
        internal string PairCountText => $"Status: {(InCollision ? "COLLISION" : "separate")}   Collision pairs: {PairCount}";

        internal PointCloudCollisionDemo(string backend, Action<string, string> showError = null)
        {
            this.backend = backend;
            this.showError = showError ?? ((title, message) => DialogUtil.ShowMessageBox(title, message));
        }

        private T Keep<T>(T value) where T : class, IDisposable
        {
            if (value == null) throw new InvalidOperationException("无法创建点云场景资源，请检查 SDK 及图形资源目录。");
            resources.Add(value); return value;
        }

        internal void Prepare()
        {
            Dispose();
            LastError = null;
            try
            {
                CollisionBackendDemo.EnsureBackend(backend, (uint)EnumCollisionCapability.PointCloud |
                    (uint)EnumCollisionCapability.PointCloudSolidPair | (uint)EnumCollisionCapability.ConvexHull);
                string key = "collision.points." + Guid.NewGuid().ToString("N");
                var blue = Keep(PointsMaterial.Create(key + ".blue"));
                blue.SetColor(ColorTable.RoyalBlue);
                blue.SetSizeAttenuation(false);
                blue.SetPointSize(2);
                moving = Keep(MeshPhongMaterial.Create(key + ".yellow"));
                moving.SetColor(ColorTable.Yellow);
                warning = Keep(MeshPhongMaterial.Create(key + ".red"));
                warning.SetColor(ColorTable.Red);

                // 一个 POINTS 节点，两个 100×100×50 采样块。半径是模型单位，不是像素大小。
                using var buffer = new Float32Buffer(0);
                buffer.Reserve(PointCount * 3);
                foreach (float start in new[] { -60f, 20f })
                    for (int x = 0; x < 100; ++x)
                        for (int y = 0; y < 100; ++y)
                            for (int z = 0; z < 50; ++z)
                                buffer.Append(start + 40f * x / 99, -30f + 60f * y / 99, -30f + 60f * z / 49);
                using var points = new Float32Array(buffer);
                using var geometry = GeometryBuilder.CreatePoints(points, null, null);
                cloud = Keep(PrimitiveSceneNode.Create(geometry, blue));
                cloud.SetName("1,000,000 sampling spheres");
                cloud.SetPickable(false);
                using var axis = new GAx2(new GPnt(-5, -5, -5), GDir.D.Z);
                using var box = ShapeBuilder.MakeBox(axis, 10, 10, 10);
                probe = Keep(BrepSceneNode.Create(box, moving, null));
                probe.SetName("Moving convex probe");
                probe.SetTransform(Matrix4d.makeTranslation(90, 0, 0));
                world = new CollisionNodeWorld();
                using var cloudOptions = new CollisionNodeOptions
                {
                    MotionType = EnumCollisionMotionType.Static,
                    GeometryPolicy = EnumCollisionGeometryPolicy.PointCloud,
                    PointRadius = PointRadius
                };
                using var boxOptions = new CollisionNodeOptions
                {
                    MotionType = EnumCollisionMotionType.Movable,
                    GeometryPolicy = EnumCollisionGeometryPolicy.ConvexHull
                };
                using var addedCloud = world.AddNode(cloud, cloudOptions);
                CollisionSampleSettings.Require(addedCloud);
                using var addedBox = world.AddNode(probe, boxOptions);
                CollisionSampleSettings.Require(addedBox);
                using var built = world.Build(backend);
                CollisionSampleSettings.Require(built);
                IsPrepared = true;
                Evaluate(0);
            }
            catch { Dispose(); throw; }
        }

        internal void Evaluate(double elapsedSeconds)
        {
            if (!IsPrepared) throw new InvalidOperationException("点云碰撞示例尚未构建。");
            ProbeX = 90 * Math.Cos(2 * Math.PI * elapsedSeconds / 6);
            probe.SetTransform(Matrix4d.makeTranslation(ProbeX, 0, 0));
            probe.RequestUpdate();
            using var result = world.CheckPair(cloud, probe);
            CollisionSampleSettings.Require(result);
            InCollision = result.InCollision;
            using var pairs = result.Pairs;
            PairCount = pairs.Count;
            probe.SetFaceMaterial(InCollision ? warning : moving);
            if (pairStatus != null && displayedPairCount != PairCount)
            {
                pairStatus.SetText(PairCountText);
                pairStatus.Update();
                displayedPairCount = PairCount;
            }
        }

        private TextSceneNode Overlay(IRenderView render, string text, float y)
        {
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
                render.ShowSceneNode(cloud);
                render.ShowSceneNode(probe);
                var lineMaterial = Keep(LineMaterial.Create("collision.points.path." + Guid.NewGuid().ToString("N")));
                lineMaterial.SetColor(ColorTable.Gray);
                using var line = GeometryBuilder.CreateLine(new Vector3(-100, -36, 0), new Vector3(100, -36, 0));
                var path = Keep(PrimitiveSceneNode.Create(line, lineMaterial));
                path.SetPickable(false);
                render.ShowSceneNode(path);
                Overlay(render, backend + " | PointCloud + ConvexHull | CheckPair", 28);
                Overlay(render, "1,000,000 points | Sampling radius: 0.8 model units | Period: 6 s", 52);
                Overlay(render, "Blue: cloud   Yellow: separate probe   Red: colliding probe", 76);
                pairStatus = Overlay(render, PairCountText, 100);
                displayedPairCount = PairCount;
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
                // 真实宿主传入秒；首帧确立起点，按时间计算绝对位姿。
                animationStartSeconds ??= timeSeconds;
                Evaluate(timeSeconds - animationStartSeconds.Value);
                render.RequestDraw(EnumUpdateFlags.Scene);
            }
            catch (Exception e) { Fail(render, e); }
        }

        private void Fail(IRenderView render, Exception error)
        {
            Exit(render);
            render.ClearAll();
            LastError = error.Message;
            showError("点云碰撞示例：" + backend, LastError);
        }

        internal void Exit(IRenderView render) { render.EnableAnimation(false); Dispose(); }

        public void Dispose()
        {
            IsPrepared = false;
            animationStartSeconds = null;
            pairStatus = null;
            displayedPairCount = -1;
            world?.Dispose(); world = null;
            for (int i = resources.Count - 1; i >= 0; --i) resources[i].Dispose();
            resources.Clear();
            cloud = null; probe = null; moving = warning = null;
            InCollision = false; PairCount = 0; ProbeX = 0;
        }
    }
}
