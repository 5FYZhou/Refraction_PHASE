using NUnit.Framework;
using Refraction.Data;
using Refraction.Logic;
using Refraction.Logic.Actor;
using Refraction.Logic.Combat;
using Refraction.Logic.Input;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Tests
{
    /// <summary>反转黑白给的那段无敌：时长读配表，窗内整次吞伤害，没反转成不给</summary>
    public sealed class 反转无敌Test
    {
        private const float Dt = 0.02f;

        private PlayerConfig _config;
        private PlayerLogic _logic;

        [SetUp]
        public void 建立玩家()
        {
            _config = ScriptableObject.CreateInstance<PlayerConfig>();
            _config.maxPolarity = 3;
            _config.worldReverseInvulnerableTime = 0.5f;

            _logic = new PlayerLogic(new 静止的电机(), _config, new InputBuffer(0f, 60), new PlayerDeps(), new 记录受击());
        }

        [TearDown]
        public void 释放玩家()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void 极性满后反转_进入无敌窗()
        {
            _logic.SetPolarity(_config.maxPolarity);

            _logic.FixedTick(帧(0f, true));

            Assert.IsTrue(_logic.IsInvulnerable, "反转成功当帧就进无敌");
            Assert.IsFalse(_logic.TakeDamage(伤害()), "无敌窗内整次吞掉，连结算都不算");
            Assert.AreEqual(_config.maxHealth, _logic.CurHealth, "血量不掉");
        }

        [Test]
        public void 无敌时长读配表()
        {
            _config.worldReverseInvulnerableTime = 0.3f;
            _logic.SetPolarity(_config.maxPolarity);
            _logic.FixedTick(帧(0f, true));

            _logic.FixedTick(帧(0.2f, false));
            Assert.IsTrue(_logic.IsInvulnerable, "0.2 秒仍在窗内");

            _logic.FixedTick(帧(0.35f, false));
            Assert.IsFalse(_logic.IsInvulnerable, "超过配表的 0.3 秒出窗");
        }

        [Test]
        public void 极性没满_不反转也不给无敌()
        {
            _logic.SetPolarity(_config.maxPolarity - 1);

            _logic.FixedTick(帧(0f, true));

            Assert.IsFalse(_logic.IsInvulnerable, "没反转成就不该凭空无敌");
            Assert.IsTrue(_logic.TakeDamage(伤害()), "该吃的伤害照常结算");
        }

        private static Damage 伤害() => new(2f, DamageSource.Contact, Vector2.left, 6f);

        private static LogicContext 帧(float now, bool reverse)
        {
            InputSnapshot input = new(Vector2.zero, false, false, false, false, false, false, false, reverse);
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
