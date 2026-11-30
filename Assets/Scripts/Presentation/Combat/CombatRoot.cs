using System.Collections.Generic;
using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic;
using Refraction.Logic.Actor;
using Refraction.Logic.Combat;
using Refraction.Logic.Events;
using Refraction.Presentation.Actor;
using UnityEngine;

namespace Refraction.Presentation.Combat
{
    public class CombatRoot : MonoBehaviour, ISceneRoot, IPhysicsTicked, IRenderTicked
    {
        public int Order => SceneOrder.World;

        [SerializeField]
        private PlayerController playerController;

        [SerializeField]
        private GameObject afterimagePrefab;

        [Tooltip("玩家死亡演出的人头预制体：留空则退回 Resources/Prefabs/PlayerHead。")]
        [SerializeField]
        private GameObject playerHeadPrefab;

        private static readonly List<IBossRoom> PendingRooms = new();

        private readonly List<IBossRoom> _rooms = new();

        private IManagedBoss _fightBoss;
        private IBossRoom _fightRoom;
        private BossBook _bossBook;
        private float _meetBossUntil = -1f;
        private float _bossFinishAt = -1f;
        private bool _roomsAdopted;
        private bool _warnedNoBoss;

        private readonly List<BulletOwner> _owners = new();
        private readonly Dictionary<GameObject, BulletPool> _pools = new();

        private AfterimageLogic _afterimages;
        private AfterimageField _field;
        private BulletLogic _bullets;
        private BulletField _bulletField;
        private EnemyMgr _enemies;
        private GameRoot _root;
        private bool _refreshPending;
        private bool _subscribed;
        private float _deathAt = -1f;
        private bool _headSpawned;
        private bool _warnedNoHead;
        private GameObject _head;

        private void Start()
        {
            _root = GameRoot.Instance;
            _root.RegisterSceneRoot(this);
        }

        private void OnDestroy()
        {
            if (playerController != null) playerController.Deps.Clear();

            DisposePools();

            if (_bulletField != null) Destroy(_bulletField.gameObject);

            if (_subscribed)
            {
                EventBus<CheckpointActivated>.Unsubscribe(OnCheckpointActivated);
                EventBus<PlayerRespawned>.Unsubscribe(OnPlayerRespawned);
            }

            _enemies?.Dispose();
            _enemies = null;

            _rooms.Clear();

            _fightBoss = null;
            _fightRoom = null;

            if (_root != null)
            {
                _root.UnbindCombatRoot(this);
                _root.UnregisterSceneRoot(this);
            }
        }

        public EnemyMgr Enemies => _enemies;

        public BulletField Bullets => _bulletField;

#if UNITY_EDITOR
        public IManagedBoss FightBoss => _fightBoss;
#endif

        public void BindBossBook(BossBook bosses) => _bossBook = bosses;

        public void LockMeetBoss(float introTime)
        {
            if (introTime <= 0f)
            {
                _meetBossUntil = -1f;
                playerController.SetMeetBoss(false);
                return;
            }

            _meetBossUntil = Time.fixedTime + introTime;

            playerController.SetMeetBoss(true);
        }

        public void Attach()
        {
            _root ??= GameRoot.Instance;

            Require.Assigned(playerController, nameof(CombatRoot), nameof(playerController));

            _enemies ??= new EnemyMgr();
            _root.BindCombatRoot(this);

            if (!_roomsAdopted)
            {
                _roomsAdopted = true;

                AdoptRooms();
            }

            if (!_subscribed)
            {
                EventBus<CheckpointActivated>.Subscribe(OnCheckpointActivated);
                EventBus<PlayerRespawned>.Subscribe(OnPlayerRespawned);
                _subscribed = true;
            }

            if (_afterimages != null) return;

            PlayerConfig config = playerController.Config;

            _afterimages = new AfterimageLogic(config);
            playerController.Deps.Afterimages = _afterimages;

            AttachBullets();

            if (playerController.View == null) return;

            GameObject host = new(nameof(AfterimageField));
            host.transform.SetParent(transform, false);

            GameObject prefab = afterimagePrefab != null
                ? afterimagePrefab
                : Resources.Load<GameObject>(ResPath.AfterimagePrefab);

            _field = host.AddComponent<AfterimageField>();
            _field.Init(_afterimages, config, playerController.View, playerController.transform, prefab);
        }

        public void FixedTick(float deltaTime, in InputSnapshot input)
        {
            if (_refreshPending)
            {
                _refreshPending = false;
                _root?.ClearEnemyDeaths();
                _enemies?.ResetAll();
                AbortBossFight();
            }

            if (_afterimages != null)
            {
                _afterimages.Tick(Time.fixedTime);

                if (_field != null) _field.Sync();
            }

            _bulletField?.Tick(deltaTime);

            _enemies?.FixedTick(deltaTime);

            TickBosses(deltaTime);

            SpawnBullets();

            TickPlayerDeath();
        }

        public void RenderTick(float deltaTime)
        {
            _enemies?.RenderTick(deltaTime);

            if (_fightBoss is IRenderTicked ticked) ticked.RenderTick(deltaTime);
        }

        public BulletLauncher CreateLauncher(GameObject prefab, Transform owner, BulletFaction faction,
            IHitLanded hitSink = null)
        {
            if (prefab == null || _bullets == null) return null;

            int id = _owners.Count;

            _owners.Add(new BulletOwner(prefab, owner, hitSink));

            return new BulletLauncher(_bullets, new BulletShooter(id, 0, faction));
        }

        public static BulletLauncher Acquire(GameObject prefab, Transform owner, BulletFaction faction,
            IHitLanded hitSink = null)
        {
            CombatRoot combat = GameRoot.Instance != null ? GameRoot.Instance.Combat : null;

            return combat != null ? combat.CreateLauncher(prefab, owner, faction, hitSink) : null;
        }

        public static BossRoomSignalHandler RegisterBossRoom(IBossRoom room)
        {
            if (room == null) return null;

            CombatRoot combat = GameRoot.Instance != null ? GameRoot.Instance.Combat : null;

            if (combat != null) combat.AdoptRoom(room);
            else if (!PendingRooms.Contains(room)) PendingRooms.Add(room);

            return DispatchRoomSignal;
        }

        public static void UnregisterBossRoom(IBossRoom room)
        {
            if (room == null) return;

            PendingRooms.Remove(room);

            CombatRoot combat = GameRoot.Instance != null ? GameRoot.Instance.Combat : null;

            combat?.ForgetRoom(room);
        }

        private static bool DispatchRoomSignal(IBossRoom room, BossRoomSignal signal)
        {
            CombatRoot combat = GameRoot.Instance != null ? GameRoot.Instance.Combat : null;

            return combat != null && combat.OnRoomSignal(room, signal);
        }

        private bool OnRoomSignal(IBossRoom room, BossRoomSignal signal)
        {
            return signal == BossRoomSignal.FightReached ? BeginBossIntro(room) : BeginBossFight(room);
        }

        private bool BeginBossIntro(IBossRoom room)
        {
            if (room == null || _fightBoss == null || !ReferenceEquals(_fightRoom, room)) return false;

            _fightBoss.PlayIntro();

            _root?.Audio?.EnqueueBgm(AudioId.BgmBoss1, false);

            LockMeetBoss(_fightBoss.IntroTime);

            return true;
        }

        private void AdoptRooms()
        {
            for (int i = 0; i < PendingRooms.Count; i++)
            {
                IBossRoom room = PendingRooms[i];

                if (room != null) AdoptRoom(room);
            }

            PendingRooms.Clear();
        }

        private void AdoptRoom(IBossRoom room)
        {
            if (room == null || _rooms.Contains(room)) return;

            _rooms.Add(room);

            IManagedBoss boss = room.Boss;

            if (boss == null || _bossBook == null || !_bossBook.IsDefeated(boss.Type)) return;

            boss.Active(false);
            room.Deactivate();
        }

        private void ForgetRoom(IBossRoom room) => _rooms.Remove(room);

        private void TickBosses(float deltaTime)
        {
            for (int i = 0; i < _rooms.Count; i++) _rooms[i].FixedTick(deltaTime);

            ReleaseMeetBoss();

            if (_fightBoss == null) return;

            _fightBoss.ManagedTick(deltaTime);

            if (!_fightBoss.IsDead) return;

            if (_bossFinishAt < 0f) _bossFinishAt = Time.fixedTime + Mathf.Max(0f, _fightBoss.DeathTime);

            if (Time.fixedTime < _bossFinishAt) return;

            FinishBossFight();
        }

        private void ReleaseMeetBoss()
        {
            if (_meetBossUntil < 0f || Time.fixedTime < _meetBossUntil) return;

            _meetBossUntil = -1f;

            playerController.SetMeetBoss(false);
        }

        private bool BeginBossFight(IBossRoom room)
        {
            if (room == null) return false;
            if (_fightBoss != null) return true;

            IManagedBoss boss = room.Boss;

            if (boss == null)
            {
                if (!_warnedNoBoss)
                {
                    _warnedNoBoss = true;
                    Debug.LogWarning("[CombatRoot] Boss 房没拖 Boss（或不实现 IManagedBoss）：这间房不会开战。");
                }

                return false;
            }

            if (_bossBook != null && _bossBook.IsDefeated(boss.Type))
            {
                boss.Active(false);
                room.Deactivate();

                return true;
            }

            _fightBoss = boss;
            _fightRoom = room;
            _bossFinishAt = -1f;

            _root?.Audio?.StopBgm();

            room.CloseDoors();

            boss.Active(true);

            return true;
        }

        private void FinishBossFight()
        {
            IManagedBoss boss = _fightBoss;
            IBossRoom room = _fightRoom;

            _fightBoss = null;
            _fightRoom = null;
            _bossFinishAt = -1f;
            _meetBossUntil = -1f;

            playerController.SetMeetBoss(false);

            boss.Active(false);
            room?.Clear();

            _bossBook?.MarkDefeated(boss.Type);

            _root?.PlaySceneBgm();
        }

        private void AbortBossFight()
        {
            if (_fightBoss == null) return;

            IManagedBoss boss = _fightBoss;
            IBossRoom room = _fightRoom;

            _fightBoss = null;
            _fightRoom = null;
            _bossFinishAt = -1f;
            _meetBossUntil = -1f;

            playerController.SetMeetBoss(false);

            boss.Active(false);
            room?.OpenDoors();

            _root?.PlaySceneBgm();
        }

        private void OnCheckpointActivated(CheckpointActivated evt) => _refreshPending = true;

        private void OnPlayerRespawned(PlayerRespawned evt) => _refreshPending = true;

        private void TickPlayerDeath()
        {
            if (playerController == null || _root == null) return;

            if (_deathAt < 0f)
            {
                if (!playerController.IsDead) return;

                _deathAt = Time.fixedTime;
                return;
            }

            PlayerConfig config = playerController.Config;
            float elapsed = Time.fixedTime - _deathAt;

            if (!_headSpawned && elapsed >= config.deathFadeTime)
            {
                _headSpawned = true;
                SpawnHead();
            }

            if (elapsed < config.deathFadeTime + config.deathHeadTime) return;

            EndDeath();
        }

        private void SpawnHead()
        {
            GameObject prefab = playerHeadPrefab != null
                ? playerHeadPrefab
                : Resources.Load<GameObject>(ResPath.PlayerHeadPrefab);

            if (prefab == null)
            {
                if (_warnedNoHead) return;

                _warnedNoHead = true;
                Debug.LogWarning("[CombatRoot] 找不到人头预制体 PlayerHead，死亡演出只淡出、人头位置空着。");
                return;
            }

            _head = Instantiate(prefab, playerController.transform.position, Quaternion.identity, transform);

            _root.Effects?.SetInvert(_head.transform, playerController.IsBlack);
        }

        private void EndDeath()
        {
            _deathAt = -1f;
            _headSpawned = false;

            if (_head != null)
            {
                Destroy(_head);
                _head = null;
            }

            playerController.ReviveFromDeath();

            EventBus<RequestWorldReverse>.Publish(new(true));

            if (_root.TryGetLocalCheckpoint(out Vector2 checkpoint))
            {
                _root.UIMgr.Transition?.Blink();
                playerController.RespawnAt(checkpoint);
                EventBus<PlayerRespawned>.Publish(default);
                return;
            }

            if (_root.TryStartRespawnInCheckpointLevel()) return;

            _root.UIMgr.Transition?.Blink();

            if (!playerController.RespawnToLastGrounded())
            {
                Debug.LogWarning("[CombatRoot] 玩家死亡，但既没有同关存档点也没有落脚点记录，无处可回。");
            }

            EventBus<PlayerRespawned>.Publish(default);
        }

        private void AttachBullets()
        {
            if (_bullets != null) return;

            GameObject host = new(nameof(BulletField));

            _bulletField = host.AddComponent<BulletField>();
            _bullets = new BulletLogic();
            _bulletField.Init(_bullets);

            GameObject prefab = playerController.BulletPrefab != null
                ? playerController.BulletPrefab
                : Resources.Load<GameObject>(ResPath.BulletPrefab);

            playerController.Deps.Launcher = CreateLauncher(prefab, playerController.transform, BulletFaction.Player,
                playerController.HitSink);
        }

        private void SpawnBullets()
        {
            if (_bullets == null || _bulletField == null) return;

            while (_bullets.TryTakeRequest(out BulletRequest request))
            {
                BulletOwner owner = OwnerOf(request.Shooter.OwnerId);
                BulletPool pool = owner.Prefab != null ? PoolOf(owner.Prefab) : null;
                Bullet bullet = pool != null ? pool.Take(_bulletField, _bullets, in request, owner.Root, owner.HitSink) : null;

                if (bullet == null)
                {
                    _bullets.Kill(request.Id);
                    continue;
                }

                _bullets.AttachView(request.Id, bullet);
            }
        }

        private BulletOwner OwnerOf(int id) => id >= 0 && id < _owners.Count ? _owners[id] : default;

        private BulletPool PoolOf(GameObject prefab)
        {
            if (_pools.TryGetValue(prefab, out BulletPool pool)) return pool;

            pool = new BulletPool(prefab, _bulletField.transform);
            _pools.Add(prefab, pool);

            return pool;
        }

        private void DisposePools()
        {
            foreach (BulletPool pool in _pools.Values) pool.Dispose();

            _pools.Clear();
            _owners.Clear();
        }

        private readonly struct BulletOwner
        {
            public readonly GameObject Prefab;

            public readonly Transform Root;

            public readonly IHitLanded HitSink;

            public BulletOwner(GameObject prefab, Transform root, IHitLanded hitSink)
            {
                Prefab = prefab;
                Root = root;
                HitSink = hitSink;
            }
        }
    }
}
