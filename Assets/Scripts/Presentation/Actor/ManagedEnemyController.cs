using Refraction.Data;
using Refraction.Logic.Actor;
using Refraction.Presentation.Combat;
using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>敌人管理壳：出生快照、登记、驱动守卫、回收与刷新外壳；玩法一律留给派生</summary>
    public abstract class ManagedEnemyController : MonoBehaviour, IManagedEnemy
    {
        private const string CloneSuffix = "(Clone)";

        [Tooltip("刷新模式：进场景 = 每次进关都满血复活，切场景不记仇；\n复活 = 打倒后跨场景保留，只在玩家存档 / 死亡复活时重置。")]
        [SerializeField]
        private EnemyRefreshMode refreshMode;

        private bool _attached;
        private bool _dead;
        private bool _frozen;
        private EnemySpawnState _spawn;
        private string _key;
        private MoveMotor _motor;

        public EnemySpawnState SpawnState => _spawn;

        public bool IsDead => _dead;

        public bool Attached => _attached;

        protected GameRoot Root { get; private set; }

        /// <summary>出生前预置形态：Instantiate 之后、Start 之前调，Start 抓快照时才读得到</summary>
        public virtual void PrepareSpawn(bool black) { }

        /// <summary>存活判定归派生：壳不知道这只敌人的血量藏在哪</summary>
        protected abstract bool BodyAlive { get; }

        private void Start()
        {
            Root = GameRoot.Instance;
            _motor = GetComponent<MoveMotor>();

            Assemble();

            _attached = true;
            _spawn = CaptureSpawn();

            if (refreshMode == EnemyRefreshMode.OnRespawn)
            {
                _key = BuildKey();

                if (Root != null && Root.IsEnemyDead(_key))
                {
                    // 本关此前已经打倒过它：装配完直接按死亡处理，连一帧都不参与驱动
                    _dead = true;
                    Recycle();
                }
            }

            EnemyMgr.Join(this);
        }

        private void OnDestroy()
        {
            OnDispose();

            EnemyMgr.Leave(this);
        }

        public void ManagedTick(float deltaTime)
        {
            if (!_attached || _dead || _frozen) return;

            OnTick(deltaTime);

            if (!BodyAlive)
            {
                _dead = true;

                Root?.Audio?.EnqueueSfx(AudioId.EnemyDeath);

                MarkDead();
            }
        }

        /// <summary>冻结期间整帧不驱动，并把残余速度抹掉：逻辑停跑后没人再 Commit</summary>
        public void SetFrozen(bool frozen)
        {
            if (_frozen == frozen) return;

            _frozen = frozen;

            _motor?.SetMotorEnabled(!frozen);
        }

        public void Recycle()
        {
            OnRecycle();

            gameObject.SetActive(false);
        }

        public void ResetToSpawn()
        {
            if (!_attached) return;

            SetFrozen(false);

            // 先关：搬位置时不补 Exit；末尾重开：对当前重叠补发 Enter
            gameObject.SetActive(false);
            _dead = false;

            ResetBody();

            gameObject.SetActive(true);
        }

        /// <summary>出生快照：位置 / 朝向 / 形态 / 满血由派生给，壳只存不解释</summary>
        protected abstract EnemySpawnState CaptureSpawn();

        /// <summary>装配：建逻辑、接受击盒与攻击盒、建子弹池</summary>
        protected abstract void Assemble();

        /// <summary>每物理帧的玩法推进；未装配或已死时壳不会调到这里</summary>
        protected abstract void OnTick(float deltaTime);

        /// <summary>回收前的手尾：停自己开的持续表现；发射出去的子弹自己飞完</summary>
        protected virtual void OnRecycle()
        {
        }

        /// <summary>复位本体：重建逻辑、清弹、归位、上色；激活与清死亡标记由壳负责</summary>
        protected abstract void ResetBody();

        /// <summary>销毁前的手尾：逻辑与子弹容器</summary>
        protected virtual void OnDispose()
        {
        }

        /// <summary>只有 OnRespawn 模式的敌人有键：键为 null 时死亡不外传</summary>
        private void MarkDead()
        {
            if (_key == null || Root == null) return;

            Root.MarkEnemyDead(_key);
        }

        /// <summary>场景名 + 层级路径：关卡内唯一，与注册顺序、摆放顺序都无关</summary>
        private string BuildKey()
        {
            // 运行时生成的（Boss 小兵、分裂体）路径都带 (Clone)，它们不跨场景，不进账本
            if (name.Contains(CloneSuffix)) return null;

            Transform node = transform;
            string path = node.name;

            while (node.parent != null)
            {
                node = node.parent;
                path = node.name + "/" + path;
            }

            return gameObject.scene.name + "|" + path;
        }
    }
}
