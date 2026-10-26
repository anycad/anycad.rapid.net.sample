using System;
using System.Reflection;
using AnyCAD.Demo.Graphics;
using AnyCAD.Foundation;
using AnyCAD.Simulate;

internal static class PointCloudDemoTests
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static T Field<T>(PointCloudCollisionDemo demo, string name) =>
        (T)typeof(PointCloudCollisionDemo).GetField(name, Hidden).GetValue(demo);

    internal static void Missing()
    {
        foreach (var backend in new[] { "Bullet", "FCL" })
        {
            int errors = 0;
            using var demo = new PointCloudCollisionDemo(backend, (title, message) => {
                Require(message.Contains("relative.dll"), message); errors++;
            });
            var view = DispatchProxy.Create<IRenderView, RecordingRenderView>();
            demo.Run(view);
            Require(errors == 1 && !demo.IsPrepared && !((RecordingRenderView)(object)view).AnimationEnabled,
                "Point-cloud missing plugin escaped lifecycle handling.");
        }
    }

    internal static void Run()
    {
        Environment.SetEnvironmentVariable("ANYCAD_COLLISION_BACKEND", "invalid");
        Environment.SetEnvironmentVariable("ANYCAD_COLLISION_PROXY", "TriangleMesh");
        foreach (var backend in new[] { "NativeMesh", "Bullet", "FCL" })
        {
            int errors = 0;
            using var demo = new PointCloudCollisionDemo(backend, (title, message) => errors++);
            var view = DispatchProxy.Create<IRenderView, RecordingRenderView>();
            var recording = (RecordingRenderView)(object)view;
            // Headless geometry preparation; actual overlay rendering is covered by WinFormsSmoke.
            demo.Prepare();
            Require(demo.IsPrepared && recording.AnimationEnabled, backend + ": " + demo.LastError);
            var world = Field<CollisionNodeWorld>(demo, "world");
            using (var descriptor = world.GetDescriptor())
            using (var bodies = descriptor.Bodies)
            using (var body = bodies[0])
            using (var shapes = body.Shapes)
            using (var shape = shapes[0])
            using (var points = shape.Vertices)
            {
                Require(points.Count == 1000000 && shape.Radius == 0.8, "Wrong point count or sampling radius.");
                using var first = points[0];
                using var last = points[points.Count - 1];
                Require(first.x == -60 && first.y == -30 && first.z == -30 &&
                    last.x == 60 && last.y == 30 && last.z == 30, "Wrong sampling bounds.");
            }
            float[] times = { 0, 0.75f, 1.5f, 2.25f, 3, 6 };
            bool[] expected = { false, true, false, true, false, false };
            for (int i = 0; i < times.Length; ++i)
            {
                demo.Animation(view, 100 + times[i]);
                Require(demo.InCollision == expected[i] && demo.PairCount == (expected[i] ? 1 : 0),
                    backend + " wrong state at " + times[i]);
                Require(Math.Abs(demo.ProbeX - 90 * Math.Cos(2 * Math.PI * times[i] / 6)) < 0.001, "Wrong absolute pose.");
                using var all = world.CheckAll();
                Require(all.Succeeded && all.InCollision == expected[i], "CheckAll disagrees with CheckPair.");
                using var pairs = all.Pairs;
                Require(pairs.Count == demo.PairCount, "Pair counts disagree.");
                using var material = Field<BrepSceneNode>(demo, "probe").GetFaceMaterial();
                var expectedMaterial = Field<MaterialInstance>(demo, expected[i] ? "warning" : "moving");
                using var actualColor = material.GetColor();
                using var expectedColor = expectedMaterial.GetColor();
                Require(Math.Abs(actualColor.x - expectedColor.x) + Math.Abs(actualColor.y - expectedColor.y) +
                    Math.Abs(actualColor.z - expectedColor.z) < 0.001,
                    "Probe color disagrees with query.");
                Require(demo.PairCountText.Contains(expected[i] ? "COLLISION" : "separate"), "Status overlay is stale.");
                if (pairs.Count != 0)
                {
                    using var pair = pairs[0];
                    using var first = world.FindNode(pair.FirstId);
                    using var second = world.FindNode(pair.SecondId);
                    Require(first != null && second != null, "Point pair cannot map to nodes.");
                }
            }
            world.Clear();
            demo.Animation(view, 107);
            Require(errors == 1 && !demo.IsPrepared && !recording.AnimationEnabled && recording.ClearCount == 1 &&
                demo.LastError.Contains("InvalidInput"), "Query failure did not clean up and report a status.");
            demo.Animation(view, 108);
            Require(errors == 1, "Failed demo kept querying.");
            demo.Prepare();
            Require(demo.IsPrepared && demo.LastError == null, "Cannot recover after query failure.");
            demo.Animation(view, 500);
            Require(!demo.InCollision && Math.Abs(demo.ProbeX - 90) < 0.001, "Re-entry time origin was not reset.");
            demo.Animation(view, 500.75f);
            Require(demo.InCollision, "Re-entry animation missed collision.");
            demo.Exit(view);
            Require(!demo.IsPrepared && !recording.AnimationEnabled, "Exit did not release the point scene.");
            Console.WriteLine(backend + ": million points, bounds, seconds callbacks, gap, pair/all, colors, text, failure and re-entry passed.");
        }
    }
}
