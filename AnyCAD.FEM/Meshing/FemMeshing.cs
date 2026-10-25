using AnyCAD.Engineering;
using AnyCAD.Foundation;
using System;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 有限元网格剖分的公共封装。
    ///
    /// 剖分流程固定为：
    ///   1. FemMeshFactory.Create("Smesh") 取得剖分引擎）；
    ///   2. CreateContext() 建立剖分上下文，SetShapes 传入待剖分的几何；
    ///   3. Begin() 开始事务，随后逐条施加“假设”（单元尺寸、边/面/体单元形状）；
    ///   4. End() 结束事务并执行剖分，返回值 false 时 GetMessage() 给出失败原因；
    ///   5. Take() 取走剖分结果 FemMeshDS。
    /// </summary>
    static class FemMeshing
    {
        /// <summary>剖分引擎名称（对应插件清单中的 Url = AnyCAD.FiniteElement.Mesher）</summary>
        const string EngineName = "Smesh";
        /// <summary>Netgen 引擎：自由四面体体网格，可处理圆柱、带孔等非六面体几何</summary>
        const string NetgenEngineName = "Netgen";

        /// <summary>
        /// 对几何执行网格剖分。
        /// </summary>
        /// <param name="shape">待剖分的几何</param>
        /// <param name="size">全局单元目标边长</param>
        /// <param name="volume">true 剖分为六面体体网格，false 只剖分面网格</param>
        /// <param name="message">失败原因</param>
        public static FemMeshDS Build(TopoShape shape, double size, bool volume, out string message)
        {
            var shapes = new TopoShapeList();
            shapes.Add(shape);
            return Mesh(shapes, size, volume, out message);
        }

        /// <summary>
        /// 对面列表执行面网格剖分。
        /// Smesh 对“实体”只会生成一维（线）网格，必须把实体拆成面再传入才能得到面单元。
        /// </summary>
        /// <param name="faces">待剖分的面列表（可用 shape.GetChildren(EnumTopoShapeType.Topo_FACE) 获取）</param>
        /// <param name="size">全局单元目标边长</param>
        /// <param name="message">失败原因</param>
        public static FemMeshDS BuildFaces(TopoShapeList faces, double size, out string message)
        {
            return Mesh(faces, size, false, out message);
        }

        static FemMeshDS Mesh(TopoShapeList shapes, double size, bool volume, out string message)
        {
            message = string.Empty;

            var factory = FemMeshFactory.Create(EngineName);
            if (factory == null)
            {
                message = "未找到剖分引擎 " + EngineName;
                return null;
            }

            var context = factory.CreateContext();
            context.SetShapes(shapes);
            context.Begin();

            // 1. 全局单元尺寸假设
            var length = new FemHypothesisLocalLength();
            length.SetLength(size);
            length.SetPrecision(0.2);
            length.Apply(context);

            // 2. 边界（一维）单元规则划分
            new FemHypothesisRegular1D().Apply(context);

            // 3. 面单元形状：不施加 2D 假设时 Smesh 不会生成面单元，因此始终统一为标准四边形；
            //    标准四边形要求面至少有四条边，整圆端面（一条圆边）需要单独处理或改用其它引擎
            var quadHypo = new FemHypothesisQuadrangle2D();
            quadHypo.SetQuadType(EnumFemQuadType.QUAD_STANDARD);
            quadHypo.Apply(context);

            // 4. 体单元形状：六面体
            if (volume)
                new FemHypothesisHexa3D().Apply(context);

            if (!context.End())
            {
                message = context.GetMessage();
                return null;
            }

            var mesh = context.Take();
            if (mesh == null)
                message = "剖分未生成网格：" + context.GetMessage();

            return mesh;
        }

        /// <summary>
        /// 用 Netgen 引擎执行自由网格剖分（四面体体网格或纯表面网格）。
        /// Smesh 的 Hexa3D 只能剖分六个四边形面围成的块体，圆柱、带孔实体需要 Netgen。
        /// </summary>
        /// <param name="shape">待剖分的几何</param>
        /// <param name="size">目标单元尺寸（作为最大网格尺寸）</param>
        /// <param name="surfaceOnly">true 只剖分表面（壳单元），false 生成四面体体网格</param>
        /// <param name="message">失败原因</param>
        public static FemMeshDS BuildNetgen(TopoShape shape, double size, bool surfaceOnly, out string message)
        {
            message = string.Empty;

            var factory = FemMeshFactory.Create(NetgenEngineName);
            if (factory == null)
            {
                message = "未找到剖分引擎 " + NetgenEngineName;
                return null;
            }

            var context = factory.CreateContext();
            var shapes = new TopoShapeList();
            shapes.Add(shape);
            context.SetShapes(shapes);
            context.Begin();

            var hypo = new FemHypothesisNetgen();
            hypo.SetMinMeshSize(size * 0.4);
            hypo.SetMaxMeshSize(size);
            hypo.SetSurfaceOnly(surfaceOnly);
            hypo.SetOptimized(true);
            hypo.Apply(context);

            if (!context.End())
            {
                message = context.GetMessage();
                return null;
            }

            var mesh = context.Take();
            if (mesh == null)
                message = "剖分未生成网格：" + context.GetMessage();

            return mesh;
        }

        /// <summary>
        /// 显示网格：半透明曲面 + 单元线框。
        /// </summary>
        public static void Show(IRenderView render, FemMeshDS mesh, Vector3 surfaceColor, Vector3 edgeColor, Matrix4d transform)
        {
            // onSurface = true：体网格只取外表面（避免内部四面体线框过密）
            var emptyDispl = new Vec3List();
            var surface = mesh.ToGeometry(EnumPrimitiveType.TRIANGLES, true, null, emptyDispl, null, EnumAnalysisShadingType.None);
            if (surface != null)
            {
                var material = MeshPhongMaterial.Create("fem.surface");
                material.SetColor(surfaceColor);
                material.SetOpacity(0.45f);
                material.SetTransparent(true);
                material.SetFaceSide(EnumFaceSide.DoubleSide);

                var node = new PrimitiveSceneNode(surface, material);
                node.SetPickable(false);
                node.SetTransform(transform);
                render.ShowSceneNode(node);
            }

            var lines = mesh.ToGeometry(EnumPrimitiveType.LINES, true, null, emptyDispl, null, EnumAnalysisShadingType.None);
            if (lines != null)
            {
                var material = LineMaterial.Create("fem.edge");
                material.SetColor(edgeColor);
                material.SetLineWidth(1);

                var node = new PrimitiveSceneNode(lines, material);
                node.SetPickable(false);
                node.SetTransform(transform);
                render.ShowSceneNode(node);
            }
        }

        /// <summary>
        /// 网格统计信息（节点、边、面、体单元数量与网格质量）。
        /// </summary>
        public static string Stats(FemMeshDS mesh)
        {
            var text = $"节点 {mesh.GetNodeCount()}  边 {mesh.GetEdgeCount()}  面 {mesh.GetFaceCount()}  体 {mesh.GetVolumeCount()}";
            var report = FemMeshQuality.Compute(mesh);
            if (report != null)
                text += $"\n最小边长 {report.MinEdgeLength:F3}   最小角 {report.MinCornerAngle:F1}°   雅可比 {report.MinScaledJacobian:F2}";
            return text;
        }

        /// <summary>
        /// 在场景中显示提示文字（无法剖分时使用）。
        /// </summary>
        public static void ShowMessage(IRenderView render, string text)
        {
            var node = TextSceneNode.Create(text, new Vector3(0.9f, 0.2f, 0.2f), 4.0f, true, 1.0f, 220.0f, 1.2f);
            node.SetPickable(false);
            render.ShowSceneNode(node);
            Console.WriteLine(text);
        }
    }
}
