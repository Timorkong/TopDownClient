using System.Collections.Generic;

namespace TopDown.Logic
{
    public struct AgentState
    {
        public int Id;
        public int X;
        public int Z;
        public int Hp;
        public int MaxHp;
        public int MainCooldown;
        public int DodgeCooldown;
        public int InvulnerableTicks;
        public int DashTicks;
        public int DashX;
        public int DashZ;

        public bool Alive { get { return Hp > 0; } }
    }

    public struct CannonState
    {
        public int Id;
        public string OwnerId;
        public int OffsetX;
        public int OffsetZ;
        public int Cooldown;
    }

    public struct MonsterState
    {
        public int Id;
        public int X;
        public int Z;
        public int Hp;
        public int MaxHp;
        public int AttackCooldown;
        public int ShootCooldown;

        public bool Alive { get { return Hp > 0; } }
    }

    /// <summary>怪物子弹逻辑对象，由 PurePool 复用。</summary>
    public sealed class BulletLogic : TopDown.Core.IPoolable
    {
        public int Id;
        public int X;
        public int Z;
        public int VX;
        public int VZ;
        public int LifeTicks;

        public void OnSpawn() { }

        public void OnDespawn()
        {
            LifeTicks = 0;
            VX = 0;
            VZ = 0;
        }
    }

    public struct ShotEvent
    {
        public int FromX;
        public int FromZ;
        public int ToX;
        public int ToZ;
    }

    /// <summary>
    /// 一局战斗：只有一个主角；其他玩家是依附主角的浮游炮（固定偏移）。
    /// 整数毫米坐标、30Hz、确定性随机；本地与联网锁步共用同一套 Step。
    /// </summary>
    public sealed class LocalBattleWorld
    {
        public const int TickMs = 33;
        public const int MaxCannons = 4;

        private const int MoveStep = 150;
        private const int DashStep = 420;
        private const int AgentMaxHp = 100;
        private const int MainRangeSq = 12000 * 12000;
        private const int MainDamage = 7;
        private const int MainCooldownTicks = 15;
        private const int CannonRangeSq = 14000 * 14000;
        private const int CannonDamage = 6;
        private const int CannonCooldownTicks = 18;
        private const int MonsterSpeed = 55;
        private const int MonsterMaxHp = 30;
        private const int MonsterAttackRangeSq = 1400 * 1400;
        private const int MonsterDamage = 8;
        private const int MonsterAttackCooldown = 30;
        private const int MaxMonsters = 12;
        private const int SpawnIntervalTicks = 120;
        private const int WaveSize = 3;
        private const int MonsterShootMinSq = 2200 * 2200;
        private const int MonsterShootMaxSq = 9000 * 9000;
        private const int MonsterShootCooldown = 60;
        private const int BulletSpeed = 900;
        private const int BulletDamage = 6;
        private const int BulletLifeTicks = 120;
        private const int BulletHitRadiusSq = 700 * 700;

        private static readonly int[,] CannonOffsets =
        {
            { -1300, 0 },
            { 1300, 0 },
            { 0, -1300 },
            { 0, 1300 },
        };

        public readonly List<AgentState> Agents = new List<AgentState>();
        public readonly List<CannonState> Cannons = new List<CannonState>();
        public readonly List<MonsterState> Monsters = new List<MonsterState>();
        public readonly List<BulletLogic> Bullets = new List<BulletLogic>();
        public readonly List<ShotEvent> Shots = new List<ShotEvent>();

        private readonly TopDown.Core.PurePool<BulletLogic> bulletPool;

        public int Tick { get; private set; }
        public int Wave { get; private set; }
        public int Kills { get; private set; }
        public int BulletsFired { get; private set; }
        public bool GameOver { get; private set; }
        public string ProtagonistOwner { get; private set; }

        private int nextId;
        private int spawnCooldown;
        private uint rngState;
        private int seed;

        public AgentState Leader
        {
            get { return Agents.Count > 0 ? Agents[0] : default(AgentState); }
        }

        public int CannonCount
        {
            get { return Cannons.Count; }
        }

        public LocalBattleWorld(int seed)
        {
            bulletPool = new TopDown.Core.PurePool<BulletLogic>(() => new BulletLogic(), 32);
            Reset(seed);
        }

        public void Reset(int newSeed)
        {
            seed = newSeed;
            for (int i = 0; i < Bullets.Count; i++) bulletPool.Despawn(Bullets[i]);
            Bullets.Clear();

            Agents.Clear();
            Cannons.Clear();
            Monsters.Clear();
            Shots.Clear();
            Tick = 0;
            Wave = 1;
            Kills = 0;
            BulletsFired = 0;
            GameOver = false;
            nextId = 1;
            spawnCooldown = 30;
            rngState = (uint)(newSeed == 0 ? 12345 : newSeed);
            ProtagonistOwner = "local";

            AddProtagonist(0, 0);
            SpawnWave();
            spawnCooldown = SpawnIntervalTicks;
        }

        /// <summary>联网开局：players[0] 是主角，其余玩家各附着一个浮游炮。</summary>
        public void ConfigurePlayers(List<TopDown.Data.BattleParticipant> players)
        {
            Reset(seed);

            if (players == null || players.Count == 0) return;

            ProtagonistOwner = players[0].PlayerId;
            for (int i = 1; i < players.Count && Cannons.Count < MaxCannons; i++)
            {
                AddCannon(players[i].PlayerId);
            }
        }

        public bool AddCannon(string ownerId)
        {
            if (Cannons.Count >= MaxCannons) return false;

            int slot = Cannons.Count;
            Cannons.Add(new CannonState
            {
                Id = nextId++,
                OwnerId = string.IsNullOrEmpty(ownerId) ? ProtagonistOwner : ownerId,
                OffsetX = CannonOffsets[slot, 0],
                OffsetZ = CannonOffsets[slot, 1],
            });
            return true;
        }

        /// <summary>本地模式调试：给主角挂一个浮游炮。</summary>
        public bool AddAgent()
        {
            return AddCannon(ProtagonistOwner);
        }

        public void Step(int moveX, int moveY, bool dodge, string inputOwner = null)
        {
            if (GameOver) return;

            Tick++;
            Shots.Clear();

            bool controlsProtagonist = string.IsNullOrEmpty(inputOwner) || inputOwner == ProtagonistOwner;
            if (!controlsProtagonist)
            {
                moveX = 0;
                moveY = 0;
                dodge = false;
            }

            moveX = Clamp(moveX, -1000, 1000);
            moveY = Clamp(moveY, -1000, 1000);
            Normalize(ref moveX, ref moveY);

            AgentState hero = Agents[0];
            if (dodge && hero.DodgeCooldown <= 0 && (moveX != 0 || moveY != 0))
            {
                hero.DashTicks = 12;
                hero.DashX = moveX;
                hero.DashZ = moveY;
                hero.DodgeCooldown = 21;
                hero.InvulnerableTicks = 10;
            }

            if (hero.DashTicks > 0)
            {
                hero.X += hero.DashX * DashStep / 1000;
                hero.Z += hero.DashZ * DashStep / 1000;
                hero.DashTicks--;
            }
            else
            {
                hero.X += moveX * MoveStep / 1000;
                hero.Z += moveZ(moveY);
            }

            if (hero.MainCooldown > 0) hero.MainCooldown--;
            if (hero.DodgeCooldown > 0) hero.DodgeCooldown--;
            if (hero.InvulnerableTicks > 0) hero.InvulnerableTicks--;
            Agents[0] = hero;

            spawnCooldown--;
            if (spawnCooldown <= 0 && Monsters.Count < MaxMonsters)
            {
                Wave++;
                SpawnWave();
                spawnCooldown = SpawnIntervalTicks;
            }

            UpdateMonsters();
            UpdateBullets();
            UpdateMainGun();
            UpdateCannons();
            RemoveDead();

            if (!Agents[0].Alive) GameOver = true;
        }

        private static int moveZ(int moveY)
        {
            return moveY * MoveStep / 1000;
        }

        private void UpdateMonsters()
        {
            for (int i = 0; i < Monsters.Count; i++)
            {
                MonsterState monster = Monsters[i];
                if (!monster.Alive) continue;

                AgentState hero = Agents[0];
                long distanceSq = DistanceSq(monster.X, monster.Z, hero.X, hero.Z);

                if (distanceSq > MonsterAttackRangeSq)
                {
                    MoveToward(ref monster, hero.X, hero.Z, MonsterSpeed);
                }
                else if (monster.AttackCooldown <= 0)
                {
                    if (hero.InvulnerableTicks <= 0)
                    {
                        hero.Hp -= MonsterDamage;
                        Agents[0] = hero;
                    }
                    monster.AttackCooldown = MonsterAttackCooldown;
                }

                if (monster.AttackCooldown > 0) monster.AttackCooldown--;

                if (distanceSq >= MonsterShootMinSq && distanceSq <= MonsterShootMaxSq)
                {
                    if (monster.ShootCooldown > 0) monster.ShootCooldown--;
                    if (monster.ShootCooldown <= 0)
                    {
                        SpawnBullet(monster, hero);
                        monster.ShootCooldown = MonsterShootCooldown;
                    }
                }
                else if (monster.ShootCooldown > 0)
                {
                    monster.ShootCooldown--;
                }

                Monsters[i] = monster;
            }
        }

        private void UpdateMainGun()
        {
            AgentState hero = Agents[0];
            if (!hero.Alive || hero.MainCooldown > 0) return;

            int target = NearestMonster(hero.X, hero.Z, MainRangeSq);
            if (target < 0) return;

            MonsterState monster = Monsters[target];
            monster.Hp -= MainDamage;
            Monsters[target] = monster;
            Shots.Add(new ShotEvent { FromX = hero.X, FromZ = hero.Z, ToX = monster.X, ToZ = monster.Z });
            hero.MainCooldown = MainCooldownTicks;
            Agents[0] = hero;
        }

        private void UpdateCannons()
        {
            AgentState hero = Agents[0];
            for (int i = 0; i < Cannons.Count; i++)
            {
                CannonState cannon = Cannons[i];
                if (cannon.Cooldown > 0)
                {
                    cannon.Cooldown--;
                    Cannons[i] = cannon;
                    continue;
                }

                int x = hero.X + cannon.OffsetX;
                int z = hero.Z + cannon.OffsetZ;
                int target = NearestMonster(x, z, CannonRangeSq);
                if (target < 0) continue;

                MonsterState monster = Monsters[target];
                monster.Hp -= CannonDamage;
                Monsters[target] = monster;
                Shots.Add(new ShotEvent { FromX = x, FromZ = z, ToX = monster.X, ToZ = monster.Z });
                cannon.Cooldown = CannonCooldownTicks;
                Cannons[i] = cannon;
            }
        }

        private void SpawnBullet(MonsterState monster, AgentState hero)
        {
            int dx = hero.X - monster.X;
            int dz = hero.Z - monster.Z;
            int length = ISqrt((long)dx * dx + (long)dz * dz);
            if (length == 0) return;

            BulletLogic bullet = bulletPool.Spawn();
            BulletsFired++;
            bullet.Id = nextId++;
            bullet.X = monster.X;
            bullet.Z = monster.Z;
            bullet.VX = dx * BulletSpeed / length;
            bullet.VZ = dz * BulletSpeed / length;
            bullet.LifeTicks = BulletLifeTicks;
            Bullets.Add(bullet);
        }

        private void UpdateBullets()
        {
            AgentState hero = Agents[0];
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                BulletLogic bullet = Bullets[i];
                bullet.X += bullet.VX;
                bullet.Z += bullet.VZ;
                bullet.LifeTicks--;

                bool hit = hero.InvulnerableTicks <= 0 &&
                           DistanceSq(bullet.X, bullet.Z, hero.X, hero.Z) <= BulletHitRadiusSq;

                if (hit)
                {
                    hero.Hp -= BulletDamage;
                    Agents[0] = hero;
                }

                if (hit || bullet.LifeTicks <= 0)
                {
                    bulletPool.Despawn(bullet);
                    Bullets.RemoveAt(i);
                }
            }
        }

        private void RemoveDead()
        {
            for (int i = Monsters.Count - 1; i >= 0; i--)
            {
                if (!Monsters[i].Alive)
                {
                    Monsters.RemoveAt(i);
                    Kills++;
                }
            }
        }

        private void SpawnWave()
        {
            for (int i = 0; i < WaveSize && Monsters.Count < MaxMonsters; i++)
            {
                int side = NextRandom(4);
                int distance = 9000 + NextRandom(5000);
                int offset = NextRandom(7000) - 3500;
                int x;
                int z;
                switch (side)
                {
                    case 0: x = distance; z = offset; break;
                    case 1: x = -distance; z = offset; break;
                    case 2: x = offset; z = distance; break;
                    default: x = offset; z = -distance; break;
                }

                Monsters.Add(new MonsterState
                {
                    Id = nextId++,
                    X = x,
                    Z = z,
                    Hp = MonsterMaxHp,
                    MaxHp = MonsterMaxHp,
                    ShootCooldown = 20 + NextRandom(30),
                });
            }
        }

        private void AddProtagonist(int x, int z)
        {
            Agents.Add(new AgentState
            {
                Id = nextId++,
                X = x,
                Z = z,
                Hp = AgentMaxHp,
                MaxHp = AgentMaxHp,
            });
        }

        private int NearestMonster(int x, int z, long maxDistanceSq)
        {
            int best = -1;
            long bestDistance = maxDistanceSq;

            for (int i = 0; i < Monsters.Count; i++)
            {
                if (!Monsters[i].Alive) continue;
                long distance = DistanceSq(x, z, Monsters[i].X, Monsters[i].Z);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        private static void MoveToward(ref MonsterState monster, int targetX, int targetZ, int step)
        {
            int dx = targetX - monster.X;
            int dz = targetZ - monster.Z;
            int length = ISqrt((long)dx * dx + (long)dz * dz);
            if (length == 0) return;

            monster.X += dx * step / length;
            monster.Z += dz * step / length;
        }

        private static long DistanceSq(int ax, int az, int bx, int bz)
        {
            long dx = ax - bx;
            long dz = az - bz;
            return dx * dx + dz * dz;
        }

        private static void Normalize(ref int x, ref int y)
        {
            int length = ISqrt((long)x * x + (long)y * y);
            if (length <= 1000 || length == 0) return;

            x = x * 1000 / length;
            y = y * 1000 / length;
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        public static int ISqrt(long value)
        {
            if (value <= 0) return 0;

            long x = value;
            long y = (x + 1) / 2;
            while (y < x)
            {
                x = y;
                y = (x + value / x) / 2;
            }
            return (int)x;
        }

        private int NextRandom(int max)
        {
            if (max <= 0) return 0;

            uint x = rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x;
            return (int)(x % (uint)max);
        }
    }
}
