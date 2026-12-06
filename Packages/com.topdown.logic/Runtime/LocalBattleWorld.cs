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
        public int CannonCooldown;
        public int DodgeCooldown;
        public int InvulnerableTicks;
        public int DashTicks;
        public int DashX;
        public int DashZ;

        public bool Alive { get { return Hp > 0; } }
    }

    public struct MonsterState
    {
        public int Id;
        public int X;
        public int Z;
        public int Hp;
        public int MaxHp;
        public int AttackCooldown;

        public bool Alive { get { return Hp > 0; } }
    }

    public struct ShotEvent
    {
        public int FromX;
        public int FromZ;
        public int ToX;
        public int ToZ;
    }

    /// <summary>
    /// 本地战斗模拟：整数毫米坐标、固定 30Hz、确定性随机。
    /// 后续联网帧同步复用同一套 Step 语义（输入来自服务器帧包）。
    /// </summary>
    public sealed class LocalBattleWorld
    {
        public const int TickMs = 33;
        public const int MaxAgents = 4;

        private const int MoveStep = 150;          // mm / tick
        private const int DashStep = 420;
        private const int AgentMaxHp = 100;
        private const int CompanionFollowDistance = 220;
        private const int CannonRangeSq = 12000 * 12000;
        private const int CannonDamage = 7;
        private const int CannonCooldownTicks = 15;
        private const int MonsterSpeed = 55;
        private const int MonsterMaxHp = 30;
        private const int MonsterAttackRangeSq = 1400 * 1400;
        private const int MonsterDamage = 8;
        private const int MonsterAttackCooldown = 30;
        private const int MaxMonsters = 12;
        private const int SpawnIntervalTicks = 120;
        private const int WaveSize = 3;

        private static readonly int[,] Formation =
        {
            { 0, 0 },
            { -1600, -1200 },
            { 1600, -1200 },
            { 0, -2400 },
        };

        public readonly List<AgentState> Agents = new List<AgentState>();
        public readonly List<MonsterState> Monsters = new List<MonsterState>();
        public readonly List<ShotEvent> Shots = new List<ShotEvent>();

        public int Tick { get; private set; }
        public int Wave { get; private set; }
        public int Kills { get; private set; }
        public bool GameOver { get; private set; }

        private int nextId;
        private int spawnCooldown;
        private uint rngState;

        public AgentState Leader
        {
            get { return Agents.Count > 0 ? Agents[0] : default(AgentState); }
        }

        public bool CanAddAgent
        {
            get { return Agents.Count < MaxAgents; }
        }

        public LocalBattleWorld(int seed)
        {
            Reset(seed);
        }

        public void Reset(int seed)
        {
            Agents.Clear();
            Monsters.Clear();
            Shots.Clear();
            Tick = 0;
            Wave = 1;
            Kills = 0;
            GameOver = false;
            nextId = 1;
            spawnCooldown = 30;
            rngState = (uint)(seed == 0 ? 12345 : seed);

            AddAgentAt(0, 0);
            Wave = 1;
            SpawnWave();
            spawnCooldown = SpawnIntervalTicks;
        }

        public bool AddAgent()
        {
            if (!CanAddAgent) return false;

            int slot = Agents.Count;
            AgentState leader = Agents[0];
            AddAgentAt(leader.X + Formation[slot, 0], leader.Z + Formation[slot, 1]);
            return true;
        }

        public void Step(int moveX, int moveY, bool dodge)
        {
            if (GameOver) return;

            Tick++;
            Shots.Clear();

            moveX = Clamp(moveX, -1000, 1000);
            moveY = Clamp(moveY, -1000, 1000);
            Normalize(ref moveX, ref moveY);

            if (dodge && Agents.Count > 0 && Leader.DodgeCooldown <= 0 && (moveX != 0 || moveY != 0))
            {
                AgentState leader = Agents[0];
                leader.DashTicks = 12;
                leader.DashX = moveX;
                leader.DashZ = moveY;
                leader.DodgeCooldown = 21;
                leader.InvulnerableTicks = 10;
                Agents[0] = leader;
            }

            for (int i = 0; i < Agents.Count; i++)
            {
                AgentState agent = Agents[i];
                if (!agent.Alive) continue;

                if (agent.DashTicks > 0)
                {
                    agent.X += agent.DashX * DashStep / 1000;
                    agent.Z += agent.DashZ * DashStep / 1000;
                    agent.DashTicks--;
                }
                else if (i == 0)
                {
                    agent.X += moveX * MoveStep / 1000;
                    agent.Z += moveY * MoveStep / 1000;
                }
                else
                {
                    AgentState leader = Agents[0];
                    int targetX = leader.X + Formation[MathMin(i, Formation.GetLength(0) - 1), 0];
                    int targetZ = leader.Z + Formation[MathMin(i, Formation.GetLength(0) - 1), 1];
                    MoveToward(ref agent, targetX, targetZ, MoveStep, CompanionFollowDistance);
                }

                if (agent.CannonCooldown > 0) agent.CannonCooldown--;
                if (agent.DodgeCooldown > 0) agent.DodgeCooldown--;
                if (agent.InvulnerableTicks > 0) agent.InvulnerableTicks--;

                Agents[i] = agent;
            }

            spawnCooldown--;
            if (spawnCooldown <= 0 && Monsters.Count < MaxMonsters)
            {
                Wave++;
                SpawnWave();
                spawnCooldown = SpawnIntervalTicks;
            }

            UpdateMonsters();
            UpdateCannons();
            RemoveDead();

            if (Agents.Count == 0 || !Agents[0].Alive) GameOver = true;
        }

        private void UpdateMonsters()
        {
            for (int i = 0; i < Monsters.Count; i++)
            {
                MonsterState monster = Monsters[i];
                if (!monster.Alive) continue;

                int targetIndex = NearestAgentIndex(monster.X, monster.Z);
                if (targetIndex < 0) continue;

                AgentState target = Agents[targetIndex];
                long distanceSq = DistanceSq(monster.X, monster.Z, target.X, target.Z);

                if (distanceSq > MonsterAttackRangeSq)
                {
                    MoveToward(ref monster, target.X, target.Z, MonsterSpeed, 0);
                }
                else if (monster.AttackCooldown <= 0)
                {
                    if (target.InvulnerableTicks <= 0)
                    {
                        target.Hp -= MonsterDamage;
                        Agents[targetIndex] = target;
                    }

                    monster.AttackCooldown = MonsterAttackCooldown;
                }

                if (monster.AttackCooldown > 0) monster.AttackCooldown--;
                Monsters[i] = monster;
            }
        }

        private void UpdateCannons()
        {
            for (int i = 0; i < Agents.Count; i++)
            {
                AgentState agent = Agents[i];
                if (!agent.Alive || agent.CannonCooldown > 0) continue;

                int targetIndex = NearestMonsterIndex(agent.X, agent.Z, CannonRangeSq);
                if (targetIndex < 0) continue;

                MonsterState monster = Monsters[targetIndex];
                monster.Hp -= CannonDamage;
                Monsters[targetIndex] = monster;

                Shots.Add(new ShotEvent
                {
                    FromX = agent.X,
                    FromZ = agent.Z,
                    ToX = monster.X,
                    ToZ = monster.Z,
                });

                agent.CannonCooldown = CannonCooldownTicks;
                Agents[i] = agent;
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

            for (int i = Agents.Count - 1; i >= 1; i--)
            {
                if (!Agents[i].Alive) Agents.RemoveAt(i);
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
                });
            }

        }

        private void AddAgentAt(int x, int z)
        {
            Agents.Add(new AgentState
            {
                Id = nextId++,
                X = x,
                Z = z,
                Hp = AgentMaxHp,
                MaxHp = AgentMaxHp,
                DodgeCooldown = 0,
            });
        }

        private int NearestAgentIndex(int x, int z)
        {
            int best = -1;
            long bestDistance = long.MaxValue;

            for (int i = 0; i < Agents.Count; i++)
            {
                if (!Agents[i].Alive) continue;
                long distance = DistanceSq(x, z, Agents[i].X, Agents[i].Z);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        private int NearestMonsterIndex(int x, int z, long maxDistanceSq)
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

        private static void MoveToward(ref AgentState agent, int targetX, int targetZ, int step, int stopDistance)
        {
            int dx = targetX - agent.X;
            int dz = targetZ - agent.Z;
            int length = ISqrt((long)dx * dx + (long)dz * dz);
            if (length <= stopDistance || length == 0) return;

            agent.X += dx * step / length;
            agent.Z += dz * step / length;
        }

        private static void MoveToward(ref MonsterState monster, int targetX, int targetZ, int step, int stopDistance)
        {
            int dx = targetX - monster.X;
            int dz = targetZ - monster.Z;
            int length = ISqrt((long)dx * dx + (long)dz * dz);
            if (length <= stopDistance || length == 0) return;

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

        private static int MathMin(int a, int b)
        {
            return a < b ? a : b;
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

            // xorshift32：跨平台确定性
            uint x = rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x;
            return (int)(x % (uint)max);
        }
    }
}
