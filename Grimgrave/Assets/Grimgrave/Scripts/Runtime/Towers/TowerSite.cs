using System;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Towers
{
    public enum SiteState
    {
        /// <summary>A destroyed building waiting for the commander's orders.</summary>
        Ruin,
        /// <summary>The commander has paid for a tower; the trooper must stand nearby to raise it.</summary>
        Ordered,
        Built
    }

    /// <summary>
    /// One of the ten building plots. It moves with its tower when the commander relocates it and falls back
    /// to a ruin wherever it stands when destroyed.
    /// </summary>
    public sealed class TowerSite : MonoBehaviour, IEnemyTarget
    {
        public int Index { get; private set; }
        public SiteState State { get; private set; } = SiteState.Ruin;
        public TowerDefinition Definition { get; private set; }
        /// <summary>The tower the commander has ordered but the trooper has not finished.</summary>
        public TowerDefinition PendingDefinition { get; private set; }
        public UpgradePath Upgrade { get; private set; }
        public UpgradePath PendingUpgrade { get; private set; }
        /// <summary>Construction or upgrade progress, 0 to 1.</summary>
        public float Progress { get; private set; }
        public HealthPool Health { get; } = new HealthPool(1f);
        public bool IsHeld { get; private set; }
        public float StartupRemaining { get; private set; }
        public TowerBehaviour Behaviour { get; private set; }
        public int RuinVariant { get; private set; }

        public bool IsBuilt => State == SiteState.Built;
        public bool IsActive => IsBuilt && !IsHeld && StartupRemaining <= 0f;
        public bool AwaitsTrooper => State == SiteState.Ordered || (IsBuilt && PendingUpgrade != UpgradePath.None);
        public bool CanUpgrade => IsBuilt && Upgrade == UpgradePath.None && PendingUpgrade == UpgradePath.None;
        public bool NeedsRepair => IsBuilt && !IsHeld && !Health.IsFull;
        public TowerType? Type => Definition != null ? Definition.type : (TowerType?)null;
        public float FootprintRadius => IsBuilt ? Definition.footprintRadius : Game.Balance.ruinFootprintRadius;

        // IEnemyTarget
        public EnemyTargetKind Kind => EnemyTargetKind.Tower;
        public Vector3 Position => transform.position;
        public float Radius => FootprintRadius;
        public bool IsTargetable => IsBuilt && !IsHeld;
        public bool IsAlive => IsBuilt;

        /// <summary>Raised for any change the map, walls or visuals must reflect.</summary>
        public event Action<TowerSite> Changed;
        public event Action<TowerSite> Destroyed;
        public event Action<TowerSite> Completed;

        private NavMeshObstacle obstacle;
        private BalanceSettings Balance => Game.Balance;

        public void Initialize(int index, int ruinVariant)
        {
            Index = index;
            RuinVariant = ruinVariant;
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.height = 4f;
            obstacle.center = Vector3.up * 2f;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            RefreshObstacle();
        }

        public Vector3 GetAttackPoint(Vector3 attacker)
        {
            Vector3 away = World.FieldLayout.Flatten(attacker - Position);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
            return Position + away.normalized * FootprintRadius;
        }

        // ---- Commander orders -------------------------------------------------------------------

        /// <summary>Orders wait for the match: nobody plays until both players are set up and Start is pressed.</summary>
        private static bool MatchStarted => Game.Manager != null && Game.Manager.HasStarted;

        public bool TryOrder(TowerDefinition tower)
        {
            if (!MatchStarted || State != SiteState.Ruin || !Game.Economy.TrySpend(tower.cost)) return false;
            SendCommand(Net.NetCommands.Order(Index, tower.type));
            PendingDefinition = tower;
            State = SiteState.Ordered;
            Progress = 0f;
            SoundPlayer.PlayField(SoundId.Coins, Position, 0.6f);
            RaiseChanged();
            return true;
        }

        public void CancelOrder()
        {
            if (State != SiteState.Ordered) return;
            SendCommand(Net.NetCommands.CancelOrder(Index));
            Game.Economy.Add(PendingDefinition.cost);
            PendingDefinition = null;
            State = SiteState.Ruin;
            Progress = 0f;
            RaiseChanged();
        }

        public bool TryOrderUpgrade(UpgradePath path)
        {
            if (!MatchStarted || !CanUpgrade || path == UpgradePath.None || !Game.Economy.TrySpend(Balance.upgradeCost)) return false;
            SendCommand(Net.NetCommands.Upgrade(Index, path));
            PendingUpgrade = path;
            Progress = 0f;
            SoundPlayer.PlayField(SoundId.Coins, Position, 0.6f);
            RaiseChanged();
            return true;
        }

        public void CancelUpgrade()
        {
            if (PendingUpgrade == UpgradePath.None) return;
            SendCommand(Net.NetCommands.CancelUpgrade(Index));
            Game.Economy.Add(Balance.upgradeCost);
            PendingUpgrade = UpgradePath.None;
            Progress = 0f;
            RaiseChanged();
        }

        // ---- Trooper work -----------------------------------------------------------------------

        /// <summary>Advances construction or an upgrade while the trooper stands nearby.</summary>
        public void AddWork(float seconds)
        {
            if (State == SiteState.Ordered && !IsHeld)
            {
                Progress += seconds / PendingDefinition.buildTime;
                if (Progress >= 1f) CompleteConstruction();
            }
            else if (IsBuilt && !IsHeld && PendingUpgrade != UpgradePath.None)
            {
                Progress += seconds / Balance.upgradeBuildTime;
                if (Progress >= 1f) CompleteUpgrade();
            }
        }

        public void Repair(float amount)
        {
            if (NeedsRepair) Health.Heal(amount);
        }

        private void CompleteConstruction()
        {
            Definition = PendingDefinition;
            PendingDefinition = null;
            State = SiteState.Built;
            Upgrade = UpgradePath.None;
            Progress = 0f;
            Health.Reset(Definition.maxHealth);
            Behaviour = TowerBehaviour.Create(this);
            SoundPlayer.PlayField(SoundId.BuildComplete, Position, 1f);
            Effects.Burst(EffectKind.Dust, Position, 2f);
            RefreshObstacle();
            Completed?.Invoke(this);
            RaiseChanged();
        }

        private void CompleteUpgrade()
        {
            Upgrade = PendingUpgrade;
            PendingUpgrade = UpgradePath.None;
            Progress = 0f;
            Behaviour.OnUpgraded();
            SoundPlayer.PlayField(SoundId.BuildComplete, Position, 1f);
            Effects.Burst(EffectKind.HolySparkle, Position + Vector3.up * 2f, 1.5f);
            Completed?.Invoke(this);
            RaiseChanged();
        }

        // ---- Damage -----------------------------------------------------------------------------

        public void TakeDamage(in DamageInfo damage)
        {
            if (!IsTargetable) return;
            float amount = damage.Amount * Behaviour.IncomingDamageMultiplier;
            if (Health.Damage(amount)) Collapse();
        }

        private void Collapse()
        {
            SoundPlayer.PlayField(SoundId.TowerCollapse, Position, 1f);
            Effects.Burst(EffectKind.Dust, Position, 3f);
            Effects.Burst(EffectKind.DeathSmoke, Position + Vector3.up, 2f);
            Behaviour = null;
            Definition = null;
            PendingDefinition = null;
            Upgrade = UpgradePath.None;
            PendingUpgrade = UpgradePath.None;
            Progress = 0f;
            StartupRemaining = 0f;
            State = SiteState.Ruin;
            RefreshObstacle();
            Destroyed?.Invoke(this);
            RaiseChanged();
        }

        // ---- Moving -----------------------------------------------------------------------------

        public bool CanMove => IsBuilt && !IsHeld;

        /// <summary>
        /// The commander lifted the piece: the tower switches off entirely. Physical pieces also use this for any
        /// site (ruins included) whose real piece stands somewhere it can't go.
        /// </summary>
        public void BeginMove()
        {
            if (IsHeld) return;
            SendCommand(Net.NetCommands.BeginMove(Index));
            IsHeld = true;
            obstacle.enabled = false;
            RaiseChanged();
        }

        /// <summary>The piece was set down: the tower appears there and starts up after a delay.</summary>
        public void EndMove(Vector3 position)
        {
            if (!IsHeld) return;
            SendCommand(Net.NetCommands.EndMove(Index, position));
            transform.position = World.FieldLayout.Flatten(position);
            IsHeld = false;
            StartupRemaining = Balance.moveStartupTime;
            obstacle.enabled = true;
            Effects.Burst(EffectKind.Dust, transform.position, 1.5f);
            SoundPlayer.PlayField(SoundId.PieceDrop, transform.position, 0.8f);
            RaiseChanged();
        }

        private void Update()
        {
            if (!Game.IsRunning || Net.NetSession.IsReplica) return;
            if (StartupRemaining > 0f && !IsHeld)
            {
                StartupRemaining -= Time.deltaTime;
                if (StartupRemaining <= 0f)
                {
                    StartupRemaining = 0f;
                    SoundPlayer.PlayField(SoundId.TowerStartup, Position, 0.7f);
                    RaiseChanged();
                }
            }
            if (IsActive) Behaviour.Tick(Time.deltaTime);
        }

        /// <summary>Physical pieces: moves the ruin to where its real piece was stood during setup.</summary>
        public void PlaceRuin(Vector3 position)
        {
            position = World.FieldLayout.Flatten(position);
            Vector3 facing = -position;
            transform.SetPositionAndRotation(position, facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity);
            RefreshObstacle();
            RaiseChanged();
        }

        // ---- Online -----------------------------------------------------------------------------

        // Online, the Commander's machine applies its own orders straight away so the map responds instantly,
        // and also sends them to the host, which is the one that really carries them out. For a moment after
        // an order, snapshots that the host sent before it received the order are ignored for this site.
        private const float PredictionWindow = 0.8f;
        private float predictedUntil;

        private void SendCommand(byte[] command)
        {
            if (!Net.NetSession.IsReplica) return;
            Net.NetSession.Send(command);
            predictedUntil = Time.time + PredictionWindow;
            Game.Economy.HoldPrediction(PredictionWindow);
        }

        public struct NetState
        {
            public SiteState State;
            public TowerType Type;
            public UpgradePath Upgrade;
            public UpgradePath PendingUpgrade;
            public float Progress;
            public float Health;
            public float MaxHealth;
            public Vector3 Position;
            public bool Held;
            public float StartupRemaining;
        }

        public NetState CaptureNetState() => new NetState
        {
            State = State,
            Type = Definition != null ? Definition.type : PendingDefinition != null ? PendingDefinition.type : default,
            Upgrade = Upgrade,
            PendingUpgrade = PendingUpgrade,
            Progress = Progress,
            Health = Health.Current,
            MaxHealth = Health.Max,
            Position = transform.position,
            Held = IsHeld,
            StartupRemaining = StartupRemaining
        };

        /// <summary>Online Commander only: copies the host's version of this site.</summary>
        public void ApplyNetworkState(NetState net)
        {
            if (Time.time < predictedUntil) return;
            bool changed = false;

            if (net.State == SiteState.Built)
            {
                var tower = Game.Database.Get(net.Type);
                if (State != SiteState.Built || Definition != tower)
                {
                    Definition = tower;
                    PendingDefinition = null;
                    State = SiteState.Built;
                    Upgrade = UpgradePath.None;
                    Behaviour = TowerBehaviour.Create(this);
                    SoundPlayer.PlayField(SoundId.BuildComplete, Position, 1f);
                    Completed?.Invoke(this);
                    changed = true;
                }
                if (Upgrade != net.Upgrade)
                {
                    Upgrade = net.Upgrade;
                    if (Upgrade != UpgradePath.None)
                    {
                        Behaviour.OnUpgraded();
                        SoundPlayer.PlayField(SoundId.BuildComplete, Position, 1f);
                        Completed?.Invoke(this);
                    }
                    changed = true;
                }
                if (PendingUpgrade != net.PendingUpgrade)
                {
                    PendingUpgrade = net.PendingUpgrade;
                    changed = true;
                }
                Health.SetFromNetwork(net.MaxHealth, net.Health);
            }
            else
            {
                if (State == SiteState.Built)
                {
                    SoundPlayer.PlayField(SoundId.TowerCollapse, Position, 1f);
                    Behaviour = null;
                    Definition = null;
                    State = SiteState.Ruin;
                    Destroyed?.Invoke(this);
                    changed = true;
                }
                var pending = net.State == SiteState.Ordered ? Game.Database.Get(net.Type) : null;
                if (State != net.State || PendingDefinition != pending)
                {
                    State = net.State;
                    PendingDefinition = pending;
                    changed = true;
                }
                Upgrade = UpgradePath.None;
                PendingUpgrade = UpgradePath.None;
            }

            Progress = net.Progress;
            if (IsHeld != net.Held)
            {
                IsHeld = net.Held;
                obstacle.enabled = !IsHeld;
                changed = true;
            }
            if (!IsHeld && (transform.position - net.Position).sqrMagnitude > 0.0001f)
            {
                transform.position = net.Position;
                changed = true;
            }
            if ((StartupRemaining > 0f) != (net.StartupRemaining > 0f)) changed = true;
            StartupRemaining = net.StartupRemaining;

            if (!changed) return;
            RefreshObstacle();
            RaiseChanged();
        }

        private void RefreshObstacle()
        {
            if (obstacle == null) return;
            obstacle.radius = FootprintRadius * 0.9f;
        }

        private void RaiseChanged() => Changed?.Invoke(this);
    }
}
