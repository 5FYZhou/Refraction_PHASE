using NUnit.Framework;
using Refraction.Data;
using Refraction.Logic;
using Refraction.Logic.Actor;
using Refraction.Logic.Input;
using Refraction.Logic.Level;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Tests
{
    /// <summary>蓄力跨关：只交接阶段与已蓄时长，新场景的玩家接着前摇或直接蓄满</summary>
    public sealed class 跨关蓄力Test
    {
        private const float Dt = 0.02f;
        private const float Prepare = 0.5f;

        private PlayerConfig _config;

        [SetUp]
        public void 建立配置()
        {
            _config = ScriptableObject.CreateInstance<PlayerConfig>();
            _config.chargePrepareTime = Prepare;
            _config.chargeCooldown = 0f;
        }

        [TearDown]
        public void 释放配置()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void 前摇中过门_新场景接着走剩余时间()
        {
            PlayerLogic before = 造玩家();
            before.FixedTick(帧(0f, true));
            Assert.AreEqual(ChargePhase.Charging, before.ChargeStage, "按下充能键进前摇");

            before.FixedTick(帧(0.2f, false));
            Assert.AreEqual(ChargePhase.Charging, before.ChargeStage, "前摇尚未走满");

            SceneContext scene = new();
            scene.SetCharge(before.ChargeStage, before.ChargeElapsed);

            Assert.IsTrue(scene.TryConsumeCharge(out ChargePhase phase, out float elapsed), "旧场景交出的蓄力要被接住");
            Assert.AreEqual(ChargePhase.Charging, phase);
            Assert.AreEqual(0.2f, elapsed, 0.001f, "交接的只是已走时长，不带绝对时间");

            PlayerLogic after = 造玩家();
            after.RestoreCharge(phase, elapsed);

            after.FixedTick(帧(1f, false));
            Assert.AreEqual(ChargePhase.Charging, after.ChargeStage, "0.2 秒进度接上后还没到 0.5 秒");

            after.FixedTick(帧(1.4f, false));
            Assert.AreEqual(ChargePhase.Charged, after.ChargeStage, "剩余时间走满即蓄满");
        }

        [Test]
        public void 蓄满过门_新场景直接蓄满()
        {
            PlayerLogic before = 造玩家();
            before.FixedTick(帧(0f, true));
            before.FixedTick(帧(Prepare, false));
            Assert.AreEqual(ChargePhase.Charged, before.ChargeStage, "前摇走满转蓄满");

            SceneContext scene = new();
            scene.SetCharge(before.ChargeStage, before.ChargeElapsed);

            Assert.IsTrue(scene.TryConsumeCharge(out ChargePhase phase, out _));

            PlayerLogic after = 造玩家();
            after.RestoreCharge(phase, 0f);

            Assert.AreEqual(ChargePhase.Charged, after.ChargeStage, "蓄满状态原样带进新场景");
        }

        [Test]
        public void 黑形态不接蓄力()
        {
            PlayerLogic after = 造玩家();
            after.SetWorld(WorldPolarity.Black);

            after.RestoreCharge(ChargePhase.Charging, 0.2f);

            Assert.AreEqual(ChargePhase.None, after.ChargeStage, "黑形态起不了充能，跨关也不该凭空接出前摇");
        }

        [Test]
        public void 取一次就清空()
        {
            SceneContext scene = new();
            scene.SetCharge(ChargePhase.Charging, 0.2f);

            Assert.IsTrue(scene.TryConsumeCharge(out _, out _), "第一次取得到");
            Assert.IsFalse(scene.TryConsumeCharge(out _, out _), "取过之后清空，重载不会重复恢复");
        }

        private PlayerLogic 造玩家()
            => new(new 静止的电机(), _config, new InputBuffer(0f, 60), new PlayerDeps(), new 记录受击());

        private static LogicContext 帧(float now, bool charge)
        {
            InputSnapshot input = new(Vector2.zero, false, false, false, false, false, charge);
            WorldInfo world = new(true, false, Vector2.zero, 1, Vector2.zero);

            return new(input, world, new GameTime(now, Dt));
        }

        private sealed class 记录受击 : IHurtView
        {
            public void OnHurt(int damage) { }
        }

        private sealed class 静止的电机 : IMoveMotor
        {
            public float BodyHeight => 2f;

            public float FeetOffsetY => 0f;

            public int FaceSign => 1;

            public void MoveTowardsX(Vector2 direction, float speed) { }

            public void BrakeTowardsX() { }

            public void AddImpulse(Vector2 deltaVelocity) { }

            public void AddExternalVelocity(Vector2 velocity) { }

            public void SetVelocityX(float speed) { }

            public void SetVelocityY(float speed) { }

            public void SnapVelocity(Vector2 velocity) { }

            public void SetSpeedScaleX(float scale) { }

            public void ScaleVelocityY(float multiplier) { }

            public void SetGravityEnable(bool enable) { }

            public void SetGravity(float gravity) { }

            public void SetBodyScale(float scale) { }

            public void BeginStep(float now, float deltaTime) { }

            public void Commit() { }

            public void FaceTowards(Vector2 dir) { }

            public void ApplyGravity(in LogicContext ctx) { }

            public void SpawnAt(Vector2 position, Vector2 velocity) { }

            public bool CanStandUp(float standHeight, float crouchHeight) => true;

            public void CommitGates(in MoveGates gates) { }

            public void ApplyGates() { }
        }
    }
}
