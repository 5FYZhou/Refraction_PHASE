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
    /// <summary>调试无敌整下吞掉：血量不动、不播受击表现，但仍返回 true 记入间隔门禁</summary>
    public sealed class 无敌模式Test
    {
        private PlayerConfig _config;
        private PlayerLogic _logic;
        private 记录受击 _hurt;

        [SetUp]
        public void 建立玩家()
        {
            _config = ScriptableObject.CreateInstance<PlayerConfig>();
            _hurt = new();

            _logic = new PlayerLogic(new 静止的电机(), _config, new InputBuffer(0f, 60), new PlayerDeps(), _hurt);
        }

        [TearDown]
        public void 释放玩家()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void 开启无敌_受伤不掉血但算结算()
        {
            int before = _logic.CurHealth;

            _logic.ToggleInvincible();

            bool landed = _logic.TakeDamage(伤害(3f));

            Assert.IsTrue(_logic.Invincible, "Y 键翻转后标志要亮");
            Assert.IsTrue(landed, "无敌时仍返回 true，攻击方的间隔门禁靠它记这一下");
            Assert.AreEqual(before, _logic.CurHealth, "血量一点都不能掉");
        }

        [Test]
        public void 无敌时受击不播任何表现()
        {
            _logic.ToggleInvincible();

            Assert.IsTrue(_logic.TakeDamage(伤害(4f)), "照样算结算");

            Assert.AreEqual(0, _hurt.Hits, "无敌时不闪白、不放受击音");
            Assert.IsFalse(_logic.IsHurt, "也不进受击态");
        }

        [Test]
        public void 关闭无敌_照常掉血()
        {
            int before = _logic.CurHealth;

            _logic.ToggleInvincible();
            _logic.ToggleInvincible();

            bool landed = _logic.TakeDamage(伤害(1f));

            Assert.IsFalse(_logic.Invincible, "连按两次 Y 要回到关闭");
            Assert.IsTrue(landed);
            Assert.AreEqual(before - 1, _logic.CurHealth);
        }

        [Test]
        public void 无敌不开受击无敌窗_下一发照样算结算()
        {
            int before = _logic.CurHealth;

            _logic.ToggleInvincible();

            Assert.IsTrue(_logic.TakeDamage(伤害(2f)), "第一发算结算");
            Assert.IsTrue(_logic.TakeDamage(伤害(2f)), "没开无敌窗，第二发也要算结算");
            Assert.AreEqual(before, _logic.CurHealth);
        }

        [Test]
        public void 非无敌时受击无敌窗挡住第二发()
        {
            Assert.IsTrue(_logic.TakeDamage(伤害(1f)), "第一发扣血");
            Assert.IsFalse(_logic.TakeDamage(伤害(1f)), "无敌窗内整次吞掉");
        }

        private static Damage 伤害(float amount)
            => new(amount, DamageSource.Contact, Vector2.left, 6f);

        private sealed class 记录受击 : IHurtView
        {
            public int Hits;

            public void OnHurt(int damage) => Hits++;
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
