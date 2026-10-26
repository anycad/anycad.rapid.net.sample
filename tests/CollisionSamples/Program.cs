using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Runtime.InteropServices;
using AnyCAD.Demo;
using AnyCAD.Demo.Graphics;
using AnyCAD.Foundation;
using AnyCAD.Simulate;
using Path = System.IO.Path;

internal static class Program
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void BindNative(string directory)
    {
        Environment.SetEnvironmentVariable("PATH", directory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        foreach (var assembly in new[] { typeof(Matrix4d).Assembly, typeof(CollisionNodeWorld).Assembly })
            NativeLibrary.SetDllImportResolver(assembly, (name, requester, flags) =>
            {
                string file = Path.Combine(directory, name.EndsWith(".dll") ? name : name + ".dll");
                return File.Exists(file) ? NativeLibrary.Load(file) : IntPtr.Zero;
            });
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) throw new ArgumentException("Pass the native SDK directory, optionally followed by --no-vhacd or --missing.");
            string directory = Path.GetFullPath(args[0]);
            BindNative(directory);
            foreach (string backend in new[] { "Bullet", "FCL" })
                Environment.SetEnvironmentVariable("ANYCAD_COLLISION_" + backend.ToUpperInvariant() + "_PLUGIN",
                    Path.Combine(directory, backend == "Bullet" ? "AnyCAD.Simulate.Physics.dll" : "AnyCAD.Simulate.FCL.dll"));

            if (args.Contains("--missing"))
            {
                foreach (string backend in new[] { "Bullet", "FCL" })
                {
                    Environment.SetEnvironmentVariable("ANYCAD_COLLISION_" + backend.ToUpperInvariant() + "_PLUGIN",
                        Path.Combine(directory, "absent-plugin.dll"));
                    try { CollisionBackendDemo.EnsureBackend(backend); throw new Exception("Missing plugin was accepted."); }
                    catch (InvalidOperationException e) { Require(e.Message.Contains("absent-plugin"), e.Message); }
                    int reports = 0;
                    using (var missing = new CollisionBackendDemo(backend, CollisionDemoMode.Pair,
                        (title, message) => { Require(message.Contains("absent-plugin"), message); reports++; }))
                    {
                        var view = DispatchProxy.Create<IRenderView, RecordingRenderView>();
                        missing.Run(view);
                        Require(reports == 1 && !missing.IsPrepared && !((RecordingRenderView)(object)view).AnimationEnabled,
                            "Missing plugin escaped sample error handling.");
                    }
                    Environment.SetEnvironmentVariable("ANYCAD_COLLISION_" + backend.ToUpperInvariant() + "_PLUGIN", "relative.dll");
                    try { CollisionBackendDemo.EnsureBackend(backend); throw new Exception("Relative plugin path was accepted."); }
                    catch (InvalidOperationException e) { Require(e.Message.Contains("relative.dll"), e.Message); }
                }
                PointCloudSmoke.CheckUnavailable();
                PointCloudDemoTests.Missing();
                Console.WriteLine("Missing/relative plugin paths rejected without fallback.");
                return 0;
            }

            if (!args.Contains("--no-vhacd")) PointCloudSmoke.Run(directory);
            if (args.Contains("--point-cloud")) return 0;

            string[] expected = { "Simulation_BulletCollisionPair", "Simulation_BulletCollisionAll",
                "Simulation_BulletCollisionDecomposition", "Simulation_FclCollisionPair",
                "Simulation_FclCollisionAll", "Simulation_FclCollisionDecomposition",
                "Simulation_NativePointCloudCollision", "Simulation_BulletPointCloudCollision", "Simulation_FclPointCloudCollision" };
            var discovered = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.IsSubclassOf(typeof(TestCase))).ToArray();
            foreach (string name in expected)
            {
                var type = discovered.Single(t => t.Name == name);
                Require(!type.IsAbstract && type.Name.Split('_').Length == 2, "Invalid discovery name: " + name);
                var entry = (TestCase)Activator.CreateInstance(type);
                Require(!string.IsNullOrWhiteSpace(entry.Title) && !string.IsNullOrWhiteSpace(entry.Description) && entry.Tags.Count > 0,
                    "Missing sample metadata: " + name);
            }
            Require(!typeof(CollisionBackendDemo).IsSubclassOf(typeof(TestCase)), "Helper was exposed as a test case.");
            Require(!typeof(PointCloudCollisionDemo).IsSubclassOf(typeof(TestCase)), "Point helper was exposed as a test case.");
            Console.WriteLine("Nine unique, constructible entries with metadata discovered; helpers excluded.");
            if (!args.Contains("--no-vhacd")) PointCloudDemoTests.Run();

            // 新入口明确选择策略，原有全局配置不能覆盖它们。
            Environment.SetEnvironmentVariable("ANYCAD_COLLISION_BACKEND", "unknown");
            Environment.SetEnvironmentVariable("ANYCAD_COLLISION_PROXY", "TriangleMesh");
            foreach (string backend in new[] { "Bullet", "FCL" })
            {
                if (args.Contains("--no-vhacd"))
                {
                    Require(!ConvexDecompositionSession.IsAvailable(), "This run requires a VHACD-disabled Kernel.");
                    using var demo = new CollisionBackendDemo(backend, CollisionDemoMode.Decomposition);
                    try { demo.Prepare(); throw new Exception("VHACD absence was ignored."); }
                    catch (InvalidOperationException e) { Require(e.Message.Contains("VHACD"), e.Message); }
                    Require(!demo.IsPrepared, "Failed scene remained queryable.");
                    Console.WriteLine(backend + " / VHACD unavailable: explicit failure and scene cleanup passed.");
                    continue;
                }
                foreach (var mode in new[] { CollisionDemoMode.Pair, CollisionDemoMode.All, CollisionDemoMode.Decomposition })
                {
                    using var demo = new CollisionBackendDemo(backend, mode);
                    demo.Prepare();
                    Require(demo.Collisions.All(c => !c), backend + " initial separation failed.");
                    var animationView = DispatchProxy.Create<IRenderView, RecordingRenderView>();
                    // 真正调用动画入口；宿主时间为秒，且不一定从零开始。
                    demo.Animation(animationView, 100);
                    Require(demo.Collisions.All(c => !c), "First callback did not establish the time origin.");
                    Require(demo.PairCountText == "Collision pairs: 0", "Initial pair count is incorrect.");
                    demo.Animation(animationView, 101.5f);
                    if (mode == CollisionDemoMode.Decomposition)
                    {
                        Require(demo.HullCount > 1, "Expected multiple convex hulls.");
                        Require(demo.Collisions[0] && !demo.Collisions[1], backend + " U gap semantics failed.");
                        Require(demo.PairCount == 1, "Gap collision count is incorrect.");
                        demo.Animation(animationView, 103);
                        Require(demo.Collisions.All(c => c), backend + " solid wall was missed.");
                    }
                    else
                    {
                        Require(demo.Collisions[0], backend + " overlap was missed.");
                        Require(demo.PairCount == 1 && demo.HighlightedCount == 2, "Body pairs were not mapped correctly.");
                    }
                    Require(demo.PairCountText == "Collision pairs: " + demo.PairCount, "Pair count text is stale.");
                    demo.Animation(animationView, 106);
                    Require(demo.Collisions.All(c => !c) && demo.PairCount == 0, "Six-second animation cycle did not reset.");
                    if (mode == CollisionDemoMode.All)
                    {
                        var framePanels = (IList)typeof(CollisionBackendDemo).GetField("panels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(demo);
                        var frameNodes = (IList)framePanels[0].GetType().GetField("Nodes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(framePanels[0]);
                        using var fixedMaterial = ((BrepSceneNode)frameNodes[0]).GetFaceMaterial();
                        using var probeMaterial = ((BrepSceneNode)frameNodes[frameNodes.Count - 1]).GetFaceMaterial();
                        Require(MaterialInstance.getCPtr(fixedMaterial).Handle != MaterialInstance.getCPtr(probeMaterial).Handle,
                            "Separate moving body is indistinguishable from fixed bodies.");
                    }
                    demo.Dispose();
                    Require(!demo.IsPrepared, "Scene was not released.");
                    demo.Prepare(); // 重复进入同一示例。
                    demo.Animation(animationView, 500);
                    Require(demo.Collisions.All(c => !c), "Animation origin was not reset on re-entry.");
                    demo.Animation(animationView, 501.5f);
                    Require(demo.Collisions[0], "Animation stopped working after re-entry.");
                    Console.WriteLine(backend + " / " + mode + " seconds callback, six-second cycle and re-entry passed.");
                }
                int errors = 0;
                using var failed = new CollisionBackendDemo(backend, CollisionDemoMode.Pair,
                    (title, message) => { Require(title.Contains(backend), title); errors++; });
                failed.Prepare();
                // 模拟场景失效，验证动画回调不会把查询失败当成无碰撞或反复弹窗。
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var panels = (IList)typeof(CollisionBackendDemo).GetField("panels", hidden).GetValue(failed);
                var panel = panels[0];
                ((CollisionNodeWorld)panel.GetType().GetField("World", hidden).GetValue(panel)).Clear();
                var view = DispatchProxy.Create<IRenderView, RecordingRenderView>();
                var recording = (RecordingRenderView)(object)view;
                failed.Animation(view, 0);
                Require(!failed.IsPrepared && !recording.AnimationEnabled && recording.ClearCount == 1,
                    "Query failure did not stop animation and clear the scene.");
                Require(errors == 1 && failed.LastError.Contains("InvalidInput"), "Query failure lost its status: " + failed.LastError);
                failed.Animation(view, 100);
                Require(errors == 1, "Failed animation kept reporting errors.");
                failed.Prepare();
                Require(failed.IsPrepared && failed.LastError == null, "Cannot re-enter after failure.");
                Console.WriteLine(backend + " / query failure containment and recovery passed.");
            }
            Console.WriteLine("Collision application samples passed.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}

public class RecordingRenderView : DispatchProxy
{
    internal bool AnimationEnabled = true;
    internal int ClearCount;
    protected override object Invoke(MethodInfo method, object[] args)
    {
        if (method.Name == "EnableAnimation") AnimationEnabled = (bool)args[0];
        if (method.Name == "ClearAll") ClearCount++;
        return method.ReturnType == typeof(void) ? null :
            method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
    }
}
