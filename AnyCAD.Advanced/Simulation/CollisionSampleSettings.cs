using System;
using AnyCAD.Simulate;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>显式配置碰撞后端、几何策略及可选原生插件路径。</summary>
    internal static class CollisionSampleSettings
    {
        // 运行前可设置 ANYCAD_COLLISION_BACKEND、ANYCAD_COLLISION_PROXY 和 ANYCAD_COLLISION_PLUGIN。
        internal static CollisionNodeOptions Options()
        {
            var value = Environment.GetEnvironmentVariable("ANYCAD_COLLISION_PROXY") ?? "TriangleMesh";
            if (!Enum.TryParse(value, true, out EnumCollisionGeometryPolicy policy) ||
                policy == EnumCollisionGeometryPolicy.Unspecified)
                throw new ArgumentException("ANYCAD_COLLISION_PROXY: TriangleMesh, ConvexHull or ConvexDecomposition.");
            return new CollisionNodeOptions
            {
                MotionType = EnumCollisionMotionType.Movable,
                GeometryPolicy = policy
            };
        }

        internal static void Build(CollisionNodeWorld world)
        {
            var backend = Environment.GetEnvironmentVariable("ANYCAD_COLLISION_BACKEND") ?? "NativeMesh";
            var plugin = Environment.GetEnvironmentVariable("ANYCAD_COLLISION_PLUGIN");
            if (!string.IsNullOrEmpty(plugin) && !CollisionBackends.LoadPlugin(plugin))
                throw new InvalidOperationException("无法加载碰撞插件，请提供原生库的完整路径：" + plugin);
            using var result = world.Build(backend);
            Require(result);
        }

        internal static void Require(CollisionOperationResult result)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException($"碰撞操作失败 ({result.Status}): {result.Diagnostic}");
        }
    }
}
