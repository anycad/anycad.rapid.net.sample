using AnyCAD.Foundation;
using AnyCAD.Simulate;

namespace AnyCAD.Demo.Graphics
{
    class Simulation_Additive : TestCase
    {
        AdditiveSimulationEditMode mSimulation;

        public override void Run(IRenderView render)
        {
            var baseShape = ShapeBuilder.MakeBox(
                new GAx2(new GPnt(0.0, 0.0, -2.0), GDir.D.Z),
                120.0, 120.0, 2.0);
            var headShape = ShapeBuilder.MakeCone(GP.XOY(), 1.2, 0.25, 8.0, 0.0);

            var baseMaterial = MeshPhongMaterial.Create("test.additive.base");
            baseMaterial.SetColor(new Vector3(0.28f, 0.30f, 0.34f));
            var headMaterial = MeshPhongMaterial.Create("test.additive.head");
            headMaterial.SetColor(new Vector3(0.88f, 0.88f, 0.90f));

            var baseNode = BrepSceneNode.Create(baseShape, baseMaterial, null);
            var headNode = BrepSceneNode.Create(headShape, headMaterial, null);
            baseNode.SetChildrenPickable(false);
            headNode.SetChildrenPickable(false);

            var heads = new AdditiveHeadDefinitionList();
            heads.Add(new AdditiveHeadDefinition
            {
                Id = 0,
                DisplayNode = headNode,
                DepositWidth = 0.4,
                DepositHeight = 0.1,
                DepositColor = new Vector3(1.0f, 0.45f, 0.1f)
            });

            var program = new AdditiveProgram { Heads = heads };
            var fileName = GetResourcePath("gcode/cura_3D_printer.gcode");
            if (!AdditiveSimulationEditMode.ReadGCodeFile(fileName, program))
            {
                DialogUtil.ShowMessageBox("警告", "无法读取GCode文件: " + fileName);
                return;
            }

            mSimulation = new AdditiveSimulationEditMode();
            mSimulation.SetBase(baseNode);
            mSimulation.SetProgram(program);
            mSimulation.Start(render.ViewContext);
            render.EnableAnimation(true);
        }

        public override void Exit(IRenderView render)
        {
            render.EnableAnimation(false);
            if (mSimulation != null)
            {
                mSimulation.Finish(render.ViewContext);
                mSimulation = null;
            }
        }

        public override void Animation(IRenderView render, float time)
        {
            if (mSimulation != null)
                mSimulation.OnTime(render.ViewContext, time);
        }
    }
}
