using UnityEngine;

namespace Refraction.Data
{
    /// <summary>Boss flylz 的参数：决策 / 观察 / 逼近循环，黑三招（位移范围攻击、连续切割、弹反）与白三招（扇形弹幕、闪现射击、召唤）</summary>
    [CreateAssetMenu(fileName = "FlylzConfig", menuName = "Refraction/Settings/Flylz")]
    public sealed class FlylzConfig : CharacterConfig
    {
        [Header("决策")]
        [Tooltip("决策间隔（秒）：进入决策态后先等这么久再选下一个行为；二阶段按 phase2DecideScale 缩短。")]
        [Min(0f)]
        public float decideInterval = 0.6f;

        [Tooltip("进入二阶段的血量比例（0~1）：当前血量 ≤ 最大血量 × 本值时按二阶段跑。")]
        [Range(0f, 1f)]
        public float phase2HealthRatio = 0.5f;

        [Tooltip("二阶段决策间隔倍率：实际间隔 = decideInterval × 本值（<1 就是缩短）。")]
        [Min(0.01f)]
        public float phase2DecideScale = 0.6f;

        [Tooltip("二阶段逼近速度倍率：实际速度 = approachSpeed × 本值。")]
        [Min(0.01f)]
        public float phase2ApproachScale = 1.4f;

        [Header("观察")]
        [Tooltip("观察时长下限（秒）")]
        [Min(0f)]
        public float observeTimeMin = 1f;

        [Tooltip("观察时长上限（秒）：每次观察在「下限 ~ 上限」里随机。")]
        [Min(0f)]
        public float observeTimeMax = 1.5f;

        [Tooltip("观察期漂移速度（单位/秒，极缓慢）：方向随机且不会朝玩家靠近；0 = 原地悬浮。")]
        [Min(0f)]
        public float observeDriftSpeed = 0.5f;

        [Header("逼近")]
        [Tooltip("逼近速度（单位/秒）：二阶段按 phase2ApproachScale 加快。")]
        [Min(0f)]
        public float approachSpeed = 2.5f;

        [Tooltip("逼近时的横向摆幅（单位/秒）：叠加在朝玩家的直线上做轻微偏移，0 = 纯直线。")]
        [Min(0f)]
        public float approachSway = 0.8f;

        [Header("黑 · 位移范围攻击")]
        [Tooltip("前摇时长（秒）：不移动，结束那一帧按玩家位置全向锁定方向。")]
        [Min(0f)]
        public float dashWindupTime = 0.5f;

        [Tooltip("冷却（秒）：从起手那一帧算，前摇 / 位移 / 后摇都算在间隔内。")]
        [Min(0f)]
        public float dashCooldown = 4f;

        [Tooltip("位移速度（单位/秒）")]
        [Min(0f)]
        public float dashSpeed = 16f;

        [Tooltip("位移时长（秒）：攻击段一到就结束，进入后摇。")]
        [Min(0f)]
        public float dashTime = 0.25f;

        [Tooltip("后摇时长（秒）：不移动、不锁定玩家，可被攻击。")]
        [Min(0f)]
        public float dashRecoverTime = 0.8f;

        [Header("黑 · 连续切割")]
        [Tooltip("单次前摇时长（秒）：停在原地，结束那一帧重新锁定方向并记下连线距离。")]
        [Min(0f)]
        public float slashWindupTime = 0.35f;

        [Tooltip("切割次数：全部做完才算整体结束，次数之间不额外加间隔。")]
        [Min(1)]
        public int slashCount = 3;

        [Tooltip("切割速度（单位/秒）：沿锁定方向位移，撞墙或走满两倍连线距离即结束。")]
        [Min(0f)]
        public float slashSpeed = 22f;

        [Tooltip("单次后摇时长（秒）：不移动、不追击、不锁定玩家。")]
        [Min(0f)]
        public float slashRecoverTime = 0.25f;

        [Tooltip("冷却（秒）：从整段起手那一帧算。")]
        [Min(0f)]
        public float slashCooldown = 6f;

        [Header("黑 · 弹反")]
        [Tooltip("弹反冷却（秒）：只有黑形态能弹，从触发那一刻算；不打断当前行为。")]
        [Min(0f)]
        public float reboundCooldown = 2f;

        [Tooltip("弹反成功后补射的弹幕数量：在弹反点周围随机落点各发一颗，方向锁玩家当前位置。")]
        [Min(0)]
        public int reboundBulletCount = 3;

        [Tooltip("弹幕生成半径（单位）：以弹反触发点为圆心的随机落点范围。")]
        [Min(0f)]
        public float reboundSpawnRadius = 1.5f;

        [Header("白 · 扇形持续弹幕")]
        [Tooltip("前摇时长（秒）：原地不动，结束进入攻击段。")]
        [Min(0f)]
        public float fanWindupTime = 0.6f;

        [Tooltip("持续时间（秒）：这段时间内按发射间隔持续开火。")]
        [Min(0f)]
        public float fanDuration = 1.5f;

        [Tooltip("扇形总角度（度）：以中线左右各一半。")]
        [Range(0f, 360f)]
        public float fanAngle = 60f;

        [Tooltip("发射间隔（秒）：每个间隔从扇形里随机挑一个方向打一发；0 = 每物理帧一发。")]
        [Min(0f)]
        public float fanInterval = 0.12f;

        [Tooltip("锁定间隔（秒）：每隔这么久把扇形中线对准玩家当前位置，已发出的弹幕不改方向。")]
        [Min(0.01f)]
        public float fanLockInterval = 0.5f;

        [Tooltip("后摇时长（秒）：不移动。")]
        [Min(0f)]
        public float fanRecoverTime = 0.6f;

        [Tooltip("冷却（秒）：从起手那一帧算。")]
        [Min(0f)]
        public float fanCooldown = 5f;

        [Header("白 · 闪现射击")]
        [Tooltip("重复次数：每次单行动 = 闪现 → 前摇 → 射击 → 后摇，次数之间不额外加间隔。")]
        [Min(1)]
        public int blinkRepeats = 3;

        [Tooltip("闪现半径（单位）：以自身当前位置为圆心的随机落点范围。")]
        [Min(0f)]
        public float blinkRadius = 3f;

        [Tooltip("单次前摇时长（秒）：闪现落地后停住，结束那一帧锁定玩家并发射一发。")]
        [Min(0f)]
        public float blinkWindupTime = 0.3f;

        [Tooltip("单次后摇时长（秒）：不移动。")]
        [Min(0f)]
        public float blinkRecoverTime = 0.25f;

        [Tooltip("冷却（秒）：从整段起手那一帧算。")]
        [Min(0f)]
        public float blinkCooldown = 7f;

        [Header("白 · 召唤")]
        [Tooltip("前摇时长（秒）：抖动 / 颜色闪烁预警，结束当帧召唤。")]
        [Min(0f)]
        public float summonWindupTime = 1f;

        [Tooltip("召唤半径（单位）：以自身为圆心的随机落点范围，落点撞墙就重摇。")]
        [Min(0f)]
        public float summonRadius = 4f;

        [Tooltip("单次召唤数量：场上小怪达到上限时按剩余名额少召。")]
        [Min(1)]
        public int summonCount = 2;

        [Tooltip("场上小怪上限：达到后召唤不进技能池。")]
        [Min(0)]
        public int summonLimit = 4;

        [Tooltip("后摇时长（秒）：不移动。")]
        [Min(0f)]
        public float summonRecoverTime = 0.6f;

        [Tooltip("召唤冷却（秒）：从前摇起手那一帧算。")]
        [Min(0f)]
        public float summonCooldown = 8f;

        [Header("弹药")]
        [Tooltip("扇形持续弹幕的子弹参数")]
        public Bullet fanBullet = new() { speed = 12f, damage = 1f, knockback = 6f };

        [Tooltip("闪现射击的子弹参数")]
        public Bullet blinkBullet = new() { speed = 12f, damage = 1f, knockback = 6f };

        [Tooltip("弹反补射的子弹参数")]
        public Bullet reboundBullet = new() { speed = 12f, damage = 1f, knockback = 6f };

        [Header("攻击伤害")]
        [Tooltip("身体接触 / 位移范围攻击造成的伤害点数。")]
        [Min(0f)]
        public float contactDamage = 1f;

        [Tooltip("两次伤害的最小间隔（秒）：要 ≥ 玩家 invulnerableTime（当前 0.4s）。")]
        [Min(0f)]
        public float contactInterval = 1f;

        [Tooltip("伤害的击退初速度（单位/秒）：0 表示不击退。")]
        [Min(0f)]
        public float contactKnockback = 8f;

        [Header("演出")]
        [Tooltip("出场演出时长（秒）：这段时间 Boss 不推进 AI、不接伤害、不动，玩家锁输入；0 = 不演出。")]
        [Min(0f)]
        public float introTime = 1.2f;

        [Tooltip("出场演出的震屏强度（倍率，1 = Cinemachine 标准冲量）：全向晃，0 表示不震。")]
        [Min(0f)]
        public float introShakeIntensity = 0.8f;

        [Tooltip("出场演出的震屏时长（秒）：与演出时长独立，0 表示不震。")]
        [Min(0f)]
        public float introShakeTime = 0.5f;

        [Tooltip("死亡演出时长（秒）：这段时间 Boss 不接伤害、不移动，演完才消失；0 = 立即消失。")]
        [Min(0f)]
        public float deathTime = 1.5f;

        [Tooltip("死亡演出的震屏强度（倍率，1 = Cinemachine 标准冲量）：全向晃，0 表示不震。")]
        [Min(0f)]
        public float deathShakeIntensity = 0.9f;

        [Tooltip("死亡演出的震屏时长（秒）：与死亡演出时长独立，0 表示不震。")]
        [Min(0f)]
        public float deathShakeTime = 0.6f;

        [Tooltip("二阶段演出时长（秒）：跌破血量阈值时再演一次，期间 Boss 与小怪都停、玩家锁输入；0 = 不演。")]
        [Min(0f)]
        public float phase2IntroTime = 1.2f;

        [Tooltip("二阶段演出的震屏强度（倍率，1 = Cinemachine 标准冲量）：全向晃，0 表示不震。")]
        [Min(0f)]
        public float phase2ShakeIntensity = 0.8f;

        [Tooltip("二阶段演出的震屏时长（秒）：与演出时长独立，0 表示不震。")]
        [Min(0f)]
        public float phase2ShakeTime = 0.5f;

        [Header("死亡爆炸")]
        [Tooltip("死亡演出开始后延迟多久起闪（秒）：0 = 演出第一帧就闪；死亡演出时长填 0 时从死亡那一帧算。")]
        [Min(0f)]
        public float flashDelay = 0.2f;

        [Tooltip("闪白淡入时长（秒）：全透明 → 闪白色，0 = 直接到位。")]
        [Min(0f)]
        public float flashFadeIn = 0.05f;

        [Tooltip("闪白淡入速度曲线：横轴 0~1 是淡入进度，纵轴 0~1 是不透明度占比；曲线为空按线性。")]
        public AnimationCurve flashFadeInCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Tooltip("闪白保持时长（秒）：这段时间整屏停在闪白色。")]
        [Min(0f)]
        public float flashHold = 0.06f;

        [Tooltip("闪白淡出时长（秒）：闪白色 → 全透明。")]
        [Min(0f)]
        public float flashFadeOut = 0.35f;

        [Tooltip("闪白淡出速度曲线：同上，曲线为空按线性。")]
        public AnimationCurve flashFadeOutCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Tooltip("闪白颜色，默认纯白；本身的不透明度会与淡入淡出相乘。")]
        public Color flashColor = Color.white;

        [Header("音频")]
        [Tooltip("一阶段 BGM：玩家走进战斗区开演那一帧切；None = 不动当前 BGM。")]
        public AudioId phase1Bgm = AudioId.BgmBoss1;

        [Tooltip("二阶段 BGM：跌破血量阈值时切；None = 不动当前 BGM。")]
        public AudioId phase2Bgm = AudioId.BgmBoss1Phase2;

        /// <summary>一处开火的三个数值：三个技能各配一份，互不影响</summary>
        [System.Serializable]
        public struct Bullet
        {
            [Tooltip("子弹速度（单位/秒）：0 = 这个技能不开火。")]
            [Min(0f)]
            public float speed;

            [Tooltip("子弹伤害点数")]
            [Min(0f)]
            public float damage;

            [Tooltip("子弹击退初速度（单位/秒）：0 表示不击退。")]
            [Min(0f)]
            public float knockback;
        }
    }
}
