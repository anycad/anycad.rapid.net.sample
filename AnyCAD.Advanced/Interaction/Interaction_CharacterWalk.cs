using AnyCAD.Foundation;
using AnyCAD.Simulate;
using System;
using System.Collections.Generic;

namespace AnyCAD.Demo.Interaction
{
    /// <summary>
    /// 键盘控制人物行走：W/A/S/D 移动，Shift 跑步，空格回原点待机。
    ///
    /// 模型用 three.js 的 Soldier.glb（Mixamo 骨架，自带 Idle/Walk/Run 三个原地剪辑：
    /// 关键帧首尾同位姿，循环不会瞬移，位移完全由程序控制人物根节点）。
    ///
    /// 结构分两块：
    ///   - WalkCharacterEditor（Editor 子类）：接管键盘，只记按键状态；
    ///     移动要按帧推进，放在 Animation 回调里做。
    ///   - Interaction_CharacterWalk（TestCase）：装模型、建播放器、装编辑器，
    ///     每帧按当前状态推进位置并切换 Idle/Walk/Run 剪辑。
    ///
    /// 切换剪辑用 PlayClip：它会重建内部时钟并激活动作；同一条剪辑重复调用
    /// 是安全的（ClipAction 复用同一 action），所以每帧调用也没副作用。
    /// </summary>
    class Interaction_CharacterWalk : TestCase
    {
        public Interaction_CharacterWalk()
        {
            Title = "人物行走控制";
            Description = "WASD 控制 Soldier 行走，Shift 跑步，空格回原点待机";
            Tags.Add("交互");
            Tags.Add("动画");
            Tags.Add("骨骼动画");
            Level = 2;
        }

        //! 行走/跑步速度（场景单位/秒）。Soldier 根节点 scale 0.01，
        //! 骨架原始身高约 180cm，落地后实际身高约 1.8 个场景单位。
        const double WalkSpeed = 1.5;
        const double RunSpeed = 4.0;

        //! 人物朝向：模型面朝 +Y（glTF 惯例），行走方向由这个角度绕 Z 旋转得到。
        double mFacingAngle = 0.0;

        //! 当前位置（世界坐标，Z-up）。
        Vector3d mPosition = new Vector3d(0, 0, 0);

        //! 编辑器记下的按键状态：按住即持续移动，抬起即停。
        readonly HashSet<EnumKeyCode> mPressedKeys = new HashSet<EnumKeyCode>();

        //! Shift 是修饰键，随每个按键事件携带（HasShiftKey），不进按键表。
        bool mRunHeld;

        SkeletalAnimationPlayer mPlayer;
        AnimationClip mClipIdle;
        AnimationClip mClipWalk;
        AnimationClip mClipRun;

        //! 当前正在播的剪辑，避免每帧重复 PlayClip 重置时间轴。
        AnimationClip mCurrentClip;

        //! 上一帧的引擎时刻（秒）。
        float mLastTime = -1f;

        //! 编辑器只做一件事：把按键按下/抬起记进 TestCase 的按键表。
        //! 状态推进仍归 TestCase（要访问 mPlayer/mPosition 这些字段）。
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
        }

        public override void Run(IRenderView render)
        {
            mPlayer = null;
            mCurrentClip = null;
            mLastTime = -1f;
            mFacingAngle = 0.0;
            mPosition = new Vector3d(0, 0, 0);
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

            render.ShowSceneNode(mPlayer.GetSceneRoot());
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
        }

        //! 切剪辑：换内部时钟的时长并重新开播。同一剪辑重复调用无副作用。
        void PlayClip(AnimationClip clip)
        {
            if (clip == null || clip == mCurrentClip)
                return;
            mCurrentClip = clip;
            mPlayer.PlayClip(clip, EnumAnimationLoopMode.Loop);
        }

        //! 汇总按键 → 运动状态。返回 true 表示在移动。
        bool ResolveMoveState(out Vector3d moveDir, out double speed, out AnimationClip clip)
        {
            moveDir = new Vector3d(0, 0, 0);
            speed = 0;
            clip = mClipIdle;

            bool run = mRunHeld;
            bool forward = mPressedKeys.Contains(EnumKeyCode.KEY_w);
            bool back = mPressedKeys.Contains(EnumKeyCode.KEY_s);
            bool left = mPressedKeys.Contains(EnumKeyCode.KEY_a);
            bool right = mPressedKeys.Contains(EnumKeyCode.KEY_d);

            if (!forward && !back && !left && !right)
                return false;

            // 相对相机的移动方向（俯视平面内）：W 朝屏幕里、A 朝屏幕左。
            // 只取相机朝向在水平面的投影，不随俯仰角变化。
            double camYaw = Math.Atan2(mCameraDir.y, mCameraDir.x);
            double fx = Math.Cos(camYaw);
            double fy = Math.Sin(camYaw);

            double dx = 0, dy = 0;
            if (forward) { dx += fx; dy += fy; }
            if (back) { dx -= fx; dy -= fy; }
            if (left) { dx += fy; dy -= fx; }   // 左 = 行进方向逆时针转 90°
            if (right) { dx -= fy; dy += fx; }

            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6)
                return false;
            dx /= len; dy /= len;

            moveDir = new Vector3d(dx, dy, 0);
            speed = run ? RunSpeed : WalkSpeed;
            clip = run ? mClipRun : mClipWalk;

            // 人物面朝移动方向。模型面朝 +Y：朝向角 = atan2(行进方向) - 90°。
            mFacingAngle = Math.Atan2(dy, dx) - Math.PI * 0.5;
            return true;
        }

        //! 相机视线的水平投影（归一化），Animation 每帧刷新。
        Vector3d mCameraDir = new Vector3d(0, -1, 0);

        public override void Animation(IRenderView render, float time)
        {
            if (mPlayer == null)
                return;

            if (mLastTime < 0f)
                mLastTime = time;
            var elapsedMs = (time - mLastTime) * 1000.0;
            mLastTime = time;

            // 缓存相机朝向给移动逻辑用。
            var cam = render.Camera;
            var camPos = cam.GetPosition();
            var camTarget = cam.GetTarget();
            double dirX = camTarget.x - camPos.x;
            double dirY = camTarget.y - camPos.y;
            if (Math.Abs(dirX) + Math.Abs(dirY) > 1e-6)
            {
                double l = Math.Sqrt(dirX * dirX + dirY * dirY);
                mCameraDir = new Vector3d(dirX / l, dirY / l, 0);
            }

            // 空格：回原点并待机。
            if (mPressedKeys.Contains(EnumKeyCode.KEY_SPACE))
            {
                mPosition = new Vector3d(0, 0, 0);
                mFacingAngle = 0;
                PlayClip(mClipIdle);
            }

            // 按帧推进位移与剪辑。
            if (elapsedMs > 0.0 && elapsedMs <= 200.0)
            {
                if (ResolveMoveState(out var moveDir, out var speed, out var clip))
                {
                    mPosition = new Vector3d(
                        mPosition.x + moveDir.x * speed * elapsedMs * 0.001,
                        mPosition.y + moveDir.y * speed * elapsedMs * 0.001,
                        0);
                    PlayClip(clip);
                }
                else
                {
                    PlayClip(mClipIdle);
                }
            }

            // 位姿写回人物根节点：先转再平移（平移分量不被旋转污染）。
            var playerRoot = mPlayer.GetSceneRoot();
            var rot = Matrix4d.makeRotationAxis(new Vector3d(0, 0, 1), mFacingAngle);
            var trf = Matrix4d.makeTranslation(mPosition.x, mPosition.y, mPosition.z);
            trf.multiply(rot);   // trf = T * R
            playerRoot.SetTransform(trf);

            mPlayer.Advance(elapsedMs);
            render.RequestDraw(EnumUpdateFlags.Scene);
        }

        public override void Exit(IRenderView render)
        {
            render.SetEditor(null); // 恢复默认编辑器
            render.EnableAnimation(false);
            mPressedKeys.Clear();
            mPlayer = null;
            mCurrentClip = null;
            mLastTime = -1f;
        }
    }
}
