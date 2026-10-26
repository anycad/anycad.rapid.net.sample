using System.Reflection;
using System.Diagnostics;
using System.Collections;
using AnyCAD.Foundation;

namespace AnyCAD.Demo
{
    // 编译开关启用的验收驱动，走同一树选择事件并捕获真实渲染视图。
    internal static class CollisionWinFormsSmoke
    {
        internal static int Run(string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            var report = new List<string>();
            using var form = new MainForm();
            using var timer = new System.Windows.Forms.Timer { Interval = 250 };
            string[] cases = { "Simulation_BulletCollisionPair", "Simulation_BulletCollisionAll",
                "Simulation_BulletCollisionDecomposition", "Simulation_FclCollisionPair",
                "Simulation_FclCollisionAll", "Simulation_FclCollisionDecomposition",
                "Simulation_Collision", "Simulation_Collision2",
                "Simulation_NativePointCloudCollision", "Simulation_BulletPointCloudCollision", "Simulation_FclPointCloudCollision" };
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var tree = (TreeView)typeof(MainForm).GetField("treeView1", hidden).GetValue(form);
            var view = (AnyCAD.Forms.RenderControl)typeof(MainForm).GetField("mRenderView", hidden).GetValue(form);
            int index = 0, step = 0, exitCode = 0;
            object demo = null;
            Stopwatch liveClock = null;
            int liveIndex = 0;
            bool sawCollision = false, sawClearAgain = false;
            string[] liveCases = { "Simulation_BulletCollisionAll", "Simulation_FclCollisionAll",
                "Simulation_NativePointCloudCollision", "Simulation_BulletPointCloudCollision", "Simulation_FclPointCloudCollision" };

            static IEnumerable<TreeNode> Descendants(TreeNodeCollection nodes)
            {
                foreach (TreeNode node in nodes)
                {
                    yield return node;
                    foreach (var child in Descendants(node.Nodes)) yield return child;
                }
            }

            void Finish(Exception failure = null)
            {
                timer.Stop();
                if (failure != null) { exitCode = 1; report.Add(failure.ToString()); }
                File.WriteAllLines(System.IO.Path.Combine(outputDirectory, "winforms-smoke.txt"), report);
                form.Close();
            }

            object SelectCase(string name, bool animate)
            {
                var item = Descendants(tree.Nodes).Single(n => (n.Tag as Type)?.Name == name);
                tree.SelectedNode = item;
                view.EnableAnimation(animate);
                var current = typeof(TestCase).GetField("mCurrentDemo", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                var selected = current.GetType().GetField("demo", hidden)?.GetValue(current);
                if (selected != null && !(bool)selected.GetType().GetProperty("IsPrepared", hidden).GetValue(selected))
                    throw new InvalidOperationException(name + " was not prepared.");
                return selected;
            }

            void Capture(string name)
            {
                using var capture = view.CreateScreenShot();
                capture.SaveFile(System.IO.Path.Combine(outputDirectory, name + ".png"));
            }

            int CheckDisplay(object selected)
            {
                var type = selected.GetType();
                int pairs = (int)type.GetProperty("PairCount", hidden).GetValue(selected);
                int displayed = (int)type.GetField("displayedPairCount", hidden).GetValue(selected);
                if (pairs != displayed) throw new InvalidOperationException("Displayed pair count is stale.");
                using var bounds = view.Scene.GetWorldBBox();
                using var size = bounds.getSize();
                if (size.x > 250 || size.y > 180 || size.z > 65)
                    throw new InvalidOperationException("Screen text polluted the 3D framing bounds.");
                if (type.Name == "PointCloudCollisionDemo")
                {
                    bool hit = (bool)type.GetProperty("InCollision", hidden).GetValue(selected);
                    var probe = (BrepSceneNode)type.GetField("probe", hidden).GetValue(selected);
                    var expected = (MaterialInstance)type.GetField(hit ? "warning" : "moving", hidden).GetValue(selected);
                    using var material = probe.GetFaceMaterial();
                    using var actualColor = material.GetColor();
                    using var expectedColor = expected.GetColor();
                    if ((pairs > 0) != hit || Math.Abs(actualColor.x - expectedColor.x) +
                        Math.Abs(actualColor.y - expectedColor.y) + Math.Abs(actualColor.z - expectedColor.z) > 0.001)
                        throw new InvalidOperationException("Million-point query, probe color and pair count disagree.");
                    var text = (TextSceneNode)type.GetField("pairStatus", hidden).GetValue(selected);
                    if (text == null) throw new InvalidOperationException("Missing point-cloud status overlay.");
                    if (size.x < 195 || size.y < 60 || size.z < 60)
                        throw new InvalidOperationException("Million-point scene or full motion path missing from framing.");
                    return pairs;
                }
                var panels = (IList)type.GetField("panels", hidden).GetValue(selected);
                var warning = (MaterialInstance)type.GetField("warning", hidden).GetValue(selected);
                var normal = (MaterialInstance)type.GetField("normal", hidden).GetValue(selected);
                var moving = (MaterialInstance)type.GetField("moving", hidden).GetValue(selected);
                bool all = type.GetField("mode", hidden).GetValue(selected).ToString() == "All";
                int red = 0;
                foreach (var panel in panels)
                {
                    var nodes = (IList)panel.GetType().GetField("Nodes", hidden).GetValue(panel);
                    var probe = (BrepSceneNode)panel.GetType().GetField("Probe", hidden).GetValue(panel);
                    foreach (BrepSceneNode node in nodes)
                    {
                        using var material = node.GetFaceMaterial();
                        using var actual = material.GetColor();
                        using var redColor = warning.GetColor();
                        if (Math.Abs(actual.x - redColor.x) + Math.Abs(actual.y - redColor.y) + Math.Abs(actual.z - redColor.z) < 0.001) red++;
                        else
                        {
                            bool isProbe = node.GetUuid() == probe.GetUuid();
                            var expected = all && isProbe ? moving : normal;
                            using var expectedColor = expected.GetColor();
                            if (Math.Abs(actual.x - expectedColor.x) + Math.Abs(actual.y - expectedColor.y) + Math.Abs(actual.z - expectedColor.z) >= 0.001)
                                throw new InvalidOperationException($"Separate {node.GetName()} has color {actual.x},{actual.y},{actual.z}; expected {expectedColor.x},{expectedColor.y},{expectedColor.z}.");
                        }
                    }
                }
                if (red != (int)type.GetProperty("HighlightedCount", hidden).GetValue(selected) || (pairs > 0) != (red > 0))
                    throw new InvalidOperationException("Query, red materials and pair count disagree.");
                return pairs;
            }

            timer.Tick += (sender, args) =>
            {
                try
                {
                    // 定点检查之外，观察真实宿主计时器连续播放；这里不调用 Evaluate 或 RunAnimation。
                    if (index == cases.Length * 2)
                    {
                        string liveName = liveCases[liveIndex];
                        if (liveClock == null)
                        {
                            demo = SelectCase(liveName, true);
                            if (CheckDisplay(demo) != 0) throw new InvalidOperationException("Live cycle did not start separated.");
                            liveClock = Stopwatch.StartNew();
                            sawCollision = sawClearAgain = false;
                            Capture(liveName + "-live-start");
                            return;
                        }
                        int pairCount = CheckDisplay(demo);
                        if (pairCount > 0 && !sawCollision)
                        {
                            sawCollision = true;
                            report.Add(liveName + $" first collision at {liveClock.Elapsed.TotalSeconds:F2} seconds.");
                            Capture(liveName + "-live-red");
                        }
                        if (sawCollision && pairCount == 0 && !sawClearAgain)
                        {
                            sawClearAgain = true;
                            Capture(liveName + "-live-clear");
                        }
                        if (liveClock.Elapsed.TotalSeconds >= 6.5)
                        {
                            if (!sawCollision || !sawClearAgain)
                                throw new InvalidOperationException(liveName + " never entered and left collision during live playback.");
                            var start = (float)demo.GetType().GetField("animationStartSeconds", hidden).GetValue(demo);
                            if (view.Viewer.GetTimeTicks() - start < 6)
                                throw new InvalidOperationException("Host callbacks did not span a full cycle.");
                            report.Add(liveName + " passed real timer playback for a full cycle; query, colors and count agree.");
                            liveClock = null;
                            liveIndex++;
                            if (liveIndex == liveCases.Length) Finish();
                        }
                        return;
                    }
                    string name = cases[index % cases.Length];
                    if (step == 0)
                    {
                        demo = SelectCase(name, false);
                        step++;
                        return;
                    }
                    if (step <= 3)
                    {
                        bool pointCloud = name.Contains("PointCloud");
                        float elapsed = (step - 1) * (pointCloud ? 750 : 1500);
                        if (demo != null)
                        {
                            // 和真实宿主相同的入口与秒单位，首次回调时间刻意不为零。
                            TestCase.RunAnimation(view, 100 + elapsed / 1000);
                            CheckDisplay(demo);
                            var collision = pointCloud
                                ? new[] { (bool)demo.GetType().GetProperty("InCollision", hidden).GetValue(demo) }
                                : (bool[])demo.GetType().GetProperty("Collisions", hidden).GetValue(demo);
                            bool decomposition = name.EndsWith("Decomposition");
                            bool[] expected = elapsed == 0 ? new bool[decomposition ? 2 : 1] :
                                decomposition ? new[] { true, elapsed == 3000 } : new[] { elapsed == (pointCloud ? 750 : 1500) };
                            if (!collision.SequenceEqual(expected)) throw new InvalidOperationException(name + " UI state mismatch.");
                        }
                        else TestCase.RunAnimation(view, elapsed);
                        view.RequestDraw(EnumUpdateFlags.Scene);
                        view.OnRenderingFrame(null, EventArgs.Empty);
                        Capture($"{index:D2}-{name}-{step}");
                        step++;
                        return;
                    }
                    report.Add(name + " passed (tree selection, rendered frames, query state).");
                    index++;
                    step = 0;
                    // 两轮切换，验证 Exit 后再次构建。
                    // 两轮完成后继续执行两个 All 示例及三个百万点示例的真实动画验收。
                }
                catch (Exception e) { Finish(e); }
            };
            form.Shown += (sender, args) => timer.Start();
            Application.Run(form);
            return exitCode;
        }
    }
}
