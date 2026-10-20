using AnyCAD.Foundation;
using AnyCAD.Simulate;
using System;
using System.Collections.Generic;

namespace AnyCAD.Demo.Interaction
{
    /// <summary>
    /// 键盘控制人物行走（three.js 式第三人称）：
    /// A/D 转身，W/S 沿人物朝向前进/后退，Shift 跑步，空格回原点待机；相机跟随人物。
    ///
    /// 模型用 three.js 的 Soldier.glb（Mixamo 骨架，自带 Idle/Walk/Run 三个原地剪辑：
    /// 关键帧首尾同位姿，循环不会瞬移，位移完全由程序控制人物根节点）。
    ///
    /// 结构分两块：
    ///   - WalkCharacterEditor（Editor 子类）：接管键盘，只记按键状态；
    ///     移动要按帧推进，放在 Animation 回调里做。
    ///   - Interaction_CharacterWalk（TestCase）：装模型、建播放器、装编辑器，
    ///     每帧按当前状态转身/推进位置/切换 Idle/Walk/Run 剪辑，并把相机拉回人物身上。
    ///
    /// 切换剪辑用 PlayClip：它会重建内部时钟并激活动作；同一条剪辑重复调用
    /// 是安全的（ClipAction 复用同一 action），所以每帧调用也没副作用。
    /// </summary>
    class Interaction_CharacterWalk : TestCase
    {
        public Interaction_CharacterWalk()
        {
            Title = "人物行走控制";
            Description = "A/D 转身，W/S 前进/后退，Shift 跑步，空格回原点；相机跟随人物";
            Tags.Add("交互");
            Tags.Add("动画");
            Tags.Add("骨骼动画");
            Level = 2;
        }

        //! 行走/跑步速度（场景单位/秒）。Soldier 根节点 scale 0.01，
        //! 骨架原始身高约 180cm，落地后实际身高约 1.8 个场景单位。
        const double WalkSpeed = 1.5;
        const double RunSpeed = 4.0;

        //! 转身角速度（弧度/秒）：A 逆时针、D 顺时针。
        const double TurnSpeed = 2.5;

        //! 人物朝向：模型面朝 +Y（glTF 惯例），行走方向由这个角度绕 Z 旋转得到。
        double mFacingAngle = 0.0;

        //! 当前位置（世界坐标，Z-up）。
        Vector3d mPosition = new Vector3d(0, 0, 0);

        //! 编辑器记下的按键状态：按住即持续移动，抬起即停。
        readonly HashSet<EnumKeyCode> mPressedKeys = new HashSet<EnumKeyCode>();

        //! Shift 是修饰键，随每个按键事件携带（HasShiftKey），不进按键表。
        bool mRunHeld;

        SkeletalAnimationPlayer mPlayer;

        //! 位姿容器：外层节点只挂平移，内层人物节点只挂旋转。
        //! 旋转轴心天然落在人物脚下，不依赖矩阵乘法顺序约定。
        GroupSceneNode mCharacterRoot;

        AnimationClip mClipIdle;
        AnimationClip mClipWalk;
        AnimationClip mClipRun;

        //! 当前正在播的剪辑，避免每帧重复 PlayClip 重置时间轴。
        AnimationClip mCurrentClip;

        //! 上一帧的引擎时刻（秒）。
        float mLastTime = -1f;

        //! 上一帧耗时（毫秒），转身角速度按它积分。
        double mLastElapsedMs = 0;

        //! 行进符号：+1 前进、-1 后退（后退时保持面朝方向，只倒着走）。
        double mMoveSign = 1.0;

        //! 相机球坐标参数（three.js OrbitControls 风格，绕人物旋转）：
        //! 方位角从 -Y 轴起算（0 = 相机在人物正后方 -Y 侧），俯仰角 0 = 平视。
        const double OrbitDistInit = 5.5;
        const double OrbitPitchInit = 0.4;
        const double FovyRadians = 50.0 * Math.PI / 180.0;
        double mOrbitYaw = 0.0;
        double mOrbitPitch = OrbitPitchInit;
        double mOrbitDist = OrbitDistInit;

        //! 鼠标拖拽状态（由 WalkCharacterEditor 维护）。
        bool mDragging;
        int mLastMouseX;
        int mLastMouseY;

        //! 编辑器只做两件事：记键盘状态、按 OrbitControls 语义处理鼠标
        //! （左键拖拽绕人物旋转，滚轮推拉远近）。右键/中键交给引擎默认行为。
        class WalkCharacterEditor : Editor
        {
            readonly Interaction_CharacterWalk mOwner;
            public WalkCharacterEditor(Interaction_CharacterWalk owner) { mOwner = owner; }

            public override EnumEditorCode OnKeyDown(ViewContext ctx, InputEvent evt)
            {
                mOwner.mRunHeld = evt.HasShiftKey();
                mOwner.mPressedKeys.Add(evt.GetKey());
                return EnumEditorCode.Processed;
            }

            public override EnumEditorCode OnKeyUp(ViewContext ctx, InputEvent evt)
            {
                mOwner.mRunHeld = evt.HasShiftKey();
                mOwner.mPressedKeys.Remove(evt.GetKey());
                return EnumEditorCode.Processed;
            }

            public override EnumEditorCode OnMouseDown(ViewContext ctx, InputEvent evt)
            {
                if (evt.GetButtons() == EnumMouseButton.Left)
                {
                    mOwner.mDragging = true;
                    mOwner.mLastMouseX = evt.GetX();
                    mOwner.mLastMouseY = evt.GetY();
                }
                return EnumEditorCode.Processed;
            }

            public override EnumEditorCode OnMouseMove(ViewContext ctx, InputEvent evt)
            {
                if (!mOwner.mDragging)
                    return EnumEditorCode.Ignored;
                int dx = evt.GetX() - mOwner.mLastMouseX;
                int dy = evt.GetY() - mOwner.mLastMouseY;
                mOwner.mLastMouseX = evt.GetX();
                mOwner.mLastMouseY = evt.GetY();
                mOwner.mOrbitYaw += dx * 0.008;                 // 左右拖：绕人物公转
                mOwner.mOrbitPitch += dy * 0.005;               // 上下拖：俯仰
                mOwner.mOrbitPitch = Math.Max(-0.2,
                    Math.Min(1.35, mOwner.mOrbitPitch));        // 不许钻到地下
                return EnumEditorCode.Processed;
            }

            public override EnumEditorCode OnMouseUp(ViewContext ctx, InputEvent evt)
            {
                mOwner.mDragging = false;
                return EnumEditorCode.Processed;
            }

            public override EnumEditorCode OnMouseWheel(ViewContext ctx, InputEvent evt, int delta)
            {
                // 滚轮推拉：乘性缩放，靠近/远离人物。
                mOwner.mOrbitDist *= (delta > 0) ? 0.9 : 1.0 / 0.9;
                mOwner.mOrbitDist = Math.Max(2.0,
                    Math.Min(30.0, mOwner.mOrbitDist));
                return EnumEditorCode.Processed;
            }
        }

        public override void Run(IRenderView render)
        {
            mPlayer = null;
            mCurrentClip = null;
            mLastTime = -1f;
            mFacingAngle = 0.0;
            mPosition = new Vector3d(0, 0, 0);
            mOrbitYaw = 0.0;
            mOrbitPitch = OrbitPitchInit;
            mOrbitDist = OrbitDistInit;
            mDragging = false;
            mLastElapsedMs = 0;
            mMoveSign = 1.0;
            mPressedKeys.Clear();

            var fileName = GetResourcePath(System.IO.Path.Combine("models", "Soldier.glb"));
            var root = SceneIO.Load(fileName);
            if (root == null)
            {
                Console.WriteLine("[CharacterWalk] 加载失败：" + fileName);
                Console.WriteLine("[CharacterWalk] 请确认 data/models/Soldier.glb 存在，"
                                  + "且 AnyCAD.Exchange.GLTF.dll 已随运行时部署。");
                return;
            }

            // 按名字取三条剪辑。Soldier.glb 固定带 Idle/Walk/Run（TPose 是绑定姿势，
            // 只用于建模，不拿来播）。
            var animRoot = AnimationSceneNode.Cast(root);
            if (animRoot == null || animRoot.GetAnimationCount() == 0)
            {
                Console.WriteLine("[CharacterWalk] 模型不含动画剪辑");
                render.ShowSceneNode(root);
                return;
            }
            mClipIdle = animRoot.FindAnimation("Idle");
            mClipWalk = animRoot.FindAnimation("Walk");
            mClipRun = animRoot.FindAnimation("Run");
            if (mClipIdle == null || mClipWalk == null || mClipRun == null)
            {
                Console.WriteLine("[CharacterWalk] 模型缺少 Idle/Walk/Run 剪辑");
                render.ShowSceneNode(root);
                return;
            }

            // 原地动画 + 程序控位：播放器只管姿势，位移由本类的 Animation 回调推进。
            mPlayer = SkeletalAnimationPlayer.Create(root);
            if (mPlayer == null)
            {
                Console.WriteLine("[CharacterWalk] 创建播放器失败");
                return;
            }
            PlayClip(mClipIdle); // 开场待机

            // 外层平移节点包住人物：Animation 里外层 SetTransform(平移)、
            // 人物节点 SetTransform(旋转)，转身轴心永远在人物脚下。
            mCharacterRoot = new GroupSceneNode();
            mCharacterRoot.AddNode(mPlayer.GetSceneRoot());
            render.ShowSceneNode(mCharacterRoot);
            render.ShowCoordinateGrid(true);

            // 地面参考：一块淡色地板，让人有"走在地上"的感觉。
            var groundMaterial = MeshPhongMaterial.Create("character.ground");
            groundMaterial.SetColor(new Vector3(0.55f, 0.55f, 0.58f));
            var ground = new PrimitiveSceneNode(GeometryBuilder.CreatePlane(60, 60), groundMaterial);
            render.ShowSceneNode(ground);

            // 键盘接管：编辑器只记键，逻辑都在本类里。
            render.SetEditor(new WalkCharacterEditor(this));

            render.EnableAnimation(true);
            render.RequestDraw(EnumUpdateFlags.ZoomToFit);

            // 透视相机（放在 ZoomToFit 之后，避免取景覆盖投影设置）：
            // 正交投影下没有近大远小，第三人称观感不对。
            var cam = render.Camera;
            cam.SetProjectionType(EnumProjectionType.Perspective);
            cam.SetFovy(FovyRadians);
            cam.SetNear(0.1);
            cam.UpdateProjectionMatrix();
        }

        //! 切剪辑：换内部时钟的时长并重新开播。同一剪辑重复调用无副作用。
        void PlayClip(AnimationClip clip)
        {
            if (clip == null || clip == mCurrentClip)
                return;
            mCurrentClip = clip;
            mPlayer.PlayClip(clip, EnumAnimationLoopMode.Loop);
        }

        //! 汇总按键 → 运动状态（three.js 式第三人称）：
        //! A/D 原地转身，W/S 沿人物朝向前进/后退，Shift 跑步。
        //! 转向与位移互斥：按着 A/D 时只转身不走，松开再按 W 才沿新朝向直线前进。
        bool ResolveMoveState(out double speed, out AnimationClip clip)
        {
            speed = 0;
            clip = mClipIdle;

            bool run = mRunHeld;
            bool forward = mPressedKeys.Contains(EnumKeyCode.KEY_w);
            bool back = mPressedKeys.Contains(EnumKeyCode.KEY_s);
            bool turnLeft = mPressedKeys.Contains(EnumKeyCode.KEY_a);
            bool turnRight = mPressedKeys.Contains(EnumKeyCode.KEY_d);

            // 原地转身：按 dt 积分角度，本帧不产生任何位移。
            if (turnLeft || turnRight)
            {
                double turn = TurnSpeed * (float)mLastElapsedMs * 0.001;
                if (turnLeft)
                    mFacingAngle += turn;
                if (turnRight)
                    mFacingAngle -= turn;
                return false;
            }

            if (!forward && !back)
                return false;

            speed = run ? RunSpeed : WalkSpeed;
            clip = run ? mClipRun : mClipWalk;
            mMoveSign = back ? -1.0 : 1.0;
            return true;
        }

        public override void Animation(IRenderView render, float time)
        {
            if (mPlayer == null)
                return;

            if (mLastTime < 0f)
                mLastTime = time;
            var elapsedMs = (time - mLastTime) * 1000.0;
            mLastTime = time;
            mLastElapsedMs = (elapsedMs > 0.0 && elapsedMs <= 200.0) ? elapsedMs : 0.0;

            // 空格：回原点并待机。
            if (mPressedKeys.Contains(EnumKeyCode.KEY_SPACE))
            {
                mPosition = new Vector3d(0, 0, 0);
                mFacingAngle = 0;
                PlayClip(mClipIdle);
            }

            // 按帧推进转身、位移与剪辑。
            if (elapsedMs > 0.0 && elapsedMs <= 200.0)
            {
                if (ResolveMoveState(out var speed, out var clip))
                {
                    // 面朝方向：θ=0 时朝 +Y，dir = (-sinθ, cosθ)。
                    double fx = -Math.Sin(mFacingAngle);
                    double fy = Math.Cos(mFacingAngle);
                    double step = mMoveSign * speed * elapsedMs * 0.001;
                    mPosition = new Vector3d(
                        mPosition.x + fx * step,
                        mPosition.y + fy * step,
                        0);
                    PlayClip(clip);
                }
                else
                {
                    PlayClip(mClipIdle);
                }
            }

            // 位姿写回：外层节点平移、人物节点原地旋转（轴心=脚下）。
            var playerRoot = mPlayer.GetSceneRoot();
            playerRoot.SetTransform(Matrix4d.makeRotationAxis(new Vector3d(0, 0, 1), mFacingAngle));
            mCharacterRoot.SetTransform(Matrix4d.makeTranslation(mPosition.x, mPosition.y, mPosition.z));

            UpdateFollowCamera(render);

            mPlayer.Advance(elapsedMs);
            render.RequestDraw(EnumUpdateFlags.Scene);
        }

        //! 相机跟随（OrbitControls 风格）：目标点锁定人物胸口，机位按球坐标
        //! （方位角/俯仰/距离）绕人物布置，鼠标可自由环绕。
        void UpdateFollowCamera(IRenderView render)
        {
            double cosPitch = Math.Cos(mOrbitPitch);
            double sinPitch = Math.Sin(mOrbitPitch);
            // 方位角 0 = 相机在 -Y 侧：水平方向 (sinYaw, -cosYaw)。
            double hx = Math.Sin(mOrbitYaw) * cosPitch;
            double hy = -Math.Cos(mOrbitYaw) * cosPitch;
            var target = new Vector3d(mPosition.x, mPosition.y, 1.0);
            var cam = render.Camera;
            cam.SetTarget(target);
            cam.SetPosition(new Vector3d(
                target.x + hx * mOrbitDist,
                target.y + hy * mOrbitDist,
                target.z + sinPitch * mOrbitDist));
        }

        public override void Exit(IRenderView render)
        {
            render.SetEditor(null); // 恢复默认编辑器
            render.EnableAnimation(false);
            mPressedKeys.Clear();
            mCharacterRoot = null;
            mPlayer = null;
            mCurrentClip = null;
            mLastTime = -1f;
        }
    }
}
