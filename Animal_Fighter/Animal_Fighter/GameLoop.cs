using Animal_Fighter;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

namespace Animal_Fighter
{
    public class Item
    {
        public int Id;
        public int X;
        public int Y;

        public int Type;

        public int Points => Type == 1 ? 5 : 1;
    }

    public class GameLoop
    {
        public const int MAP_W = 20;
        public const int MAP_H = 12;

        private const int TICK_MS = 33;

        private const int SPAWN_TICKS = 60;

        private const int MAX_ITEMS = 8;

        private const int PICK_RANGE = 0;

        private const int GEM_PERCENT = 20;


        public static int RoundSeconds = 60;

        public const int BREAK_SECONDS = 5;

        private const int MAX_PENDING = 5;

        private const int STEP_TICKS = 4;

        public static bool DefenseOff = false;

        private readonly UdpServer _udp;
        private readonly Random _rng = new Random();

        private readonly Dictionary<int, Item> _items = new Dictionary<int, Item>();
        private int _nextItemId;

        private readonly List<Bullet> _bullets = new List<Bullet>();
        private int _nextBulletId;
        private const int FIRE_TICKS = 15;

        // [아이템 효과]
        public const int MAX_HP = 100;
        public const int BASE_DAMAGE = 20;
        public const int COIN_HEAL = 10;       // 코인 : HP 10 회복
        public const int POWER_SECONDS = 5;    // 보석 : 5초 동안 공격력 2배

        // [배틀로얄] 랭킹 점수 = 순위 보상 + 킬 x 10 (판 끝날 때만 확정)
        public static readonly int[] RANK_REWARD = { 100, 60, 30, 10 };
        public const int KILL_REWARD = 10;
        private int _lastEndedRound = 0;   // 같은 판 결과 두 번 저장 방지

        private readonly Dictionary<int, Queue<InputCommand>> _pending
            = new Dictionary<int, Queue<InputCommand>>();

        private bool _inRound;
        private int _roundNo;
        private DateTime _roundStartedAt;

        private List<RoundEvent> _events = new List<RoundEvent>();
        private string _leader = "";
        private DateTime _phaseEndsAt;        // 판 끝 시각 또는 쉬는 시간 끝 시각

        public int RoundNo => _roundNo;
        public bool InRound => _inRound;

        private readonly SaveQueue _saveQueue;

        private long _tick;
        private long _inputCount;
        private long _rejectCount;
        private long _dropCount;

        public long Tick => _tick;
        public long InputCount => _inputCount;
        public long RejectCount => _rejectCount;
        public long DropCount => _dropCount;
        public int ItemCount => _items.Count;

        public GameLoop(UdpServer udp, SaveQueue saveQueue)
        {
            _udp = udp;
            _saveQueue = saveQueue;
        }

        public async Task RunAsync()
        {
            Console.WriteLine($"[게임] 틱 루프 시작 ({1000 / TICK_MS}fps · 맵 {MAP_W}x{MAP_H})");
            Console.WriteLine($"[게임] 입력 버퍼 {MAX_PENDING}개 · " +
                              $"걸음 쿨타임 {STEP_TICKS}틱({STEP_TICKS * TICK_MS}ms)");
            Console.WriteLine($"[게임] 한 판 {RoundSeconds}초 · 쉬는 시간 {BREAK_SECONDS}초");
            Console.WriteLine();

            Console.WriteLine("[대기] 플레이어 2명이 모이면 게임을 시작합니다.");

            while (true)
            {
                await Task.Delay(TICK_MS);
                _tick++;

                var sessions = AnimalFighterServer.Instance.GetSessions();

                UpdateRound(sessions);

                IntakeInputs();

                StepPlayers(sessions);

                if (_inRound)
                {
                    if (_tick % SPAWN_TICKS == 0) SpawnItem();
                    await CheckPickupsAsync(sessions);
                    StepBullets(sessions);
                }

                await BroadcastAsync(sessions);
            }
        }

        private void UpdateRound(List<ClientSession> sessions)
        {
            var players = sessions.FindAll(s => s.IsLoggedIn);

            if (_inRound)
            {
                // 이번 판 참가자 중 살아있는 사람 (중간에 들어온 대기자는 빼고)
                var alive = players.FindAll(s => s.IsAlive && s.InMatch);

                if (alive.Count <= 1)
                {
                    EndRound(sessions);
                    return;
                }

                if (DateTime.Now >= _phaseEndsAt)
                {
                    EndRound(sessions);
                }

                return;
            }

            if (DateTime.Now < _phaseEndsAt) return;

            if (players.Count >= 2)
            {
                StartRound(sessions);
            }
        }



        private void StartRound(List<ClientSession> sessions)
        {
            _roundNo++;
            _inRound = true;
            _roundStartedAt = DateTime.Now;
            _phaseEndsAt = _roundStartedAt.AddSeconds(RoundSeconds);

            _items.Clear();
            _bullets.Clear();
            _events = new List<RoundEvent>();
            _leader = "";

            foreach (var s in sessions)
            {
                s.Score = 0;
                s.Coins = 0;
                s.Gems = 0;


                s.Hp = 100;
                s.IsAlive = true;
                s.Kills = 0;
                s.NextFireTick = 0;
                s.PowerUntil = DateTime.MinValue;   // 새 판 → 강화 초기화
                s.DeathTick = 0;
                s.RankReward = 0;
                s.KillReward = 0;
                s.InMatch = s.IsLoggedIn;           // 지금 들어와 있는 사람만 이번 판 참가
            }

            Console.WriteLine($"[판] {_roundNo}판 시작 ({RoundSeconds}초)");

            AnimalFighterServer.Instance.Broadcast(new RoundStartPacket
            {
                RoundNo = _roundNo,
                Seconds = RoundSeconds,
            });

            _ = BroadcastScoreAsync(sessions);
        }

        private void EndRound(List<ClientSession> sessions)
        {
            if (_lastEndedRound == _roundNo) return;   // 이미 끝낸 판이면 무시 (중복 저장 방지)
            _lastEndedRound = _roundNo;

            _inRound = false;
            _phaseEndsAt = DateTime.Now.AddSeconds(BREAK_SECONDS);
            _items.Clear();
            _bullets.Clear();

            foreach (var s in sessions) s.PowerUntil = DateTime.MinValue;   // 판 끝나면 강화도 끝

            // 이번 판 참가자만 순위에 넣음 (중간 입장 대기자 제외)
            var players = sessions.FindAll(s => s.IsLoggedIn && s.InMatch);

            // [배틀로얄 순위] 서버에서만 계산
            // 1) 생존자 > 탈락자
            // 2) 생존자끼리 : HP 높은 순 → 킬 많은 순
            // 3) 탈락자끼리 : 늦게 탈락한 순 (DeathTick 큰 쪽) → 킬 많은 순
            // 4) 다 같으면 접속번호(PlayerId) 작은 순 → 항상 같은 결과
            players.Sort((a, b) =>
            {
                if (a.IsAlive != b.IsAlive) return b.IsAlive.CompareTo(a.IsAlive);
                if (a.IsAlive)
                {
                    if (a.Hp != b.Hp) return b.Hp.CompareTo(a.Hp);
                }
                else
                {
                    if (a.DeathTick != b.DeathTick) return b.DeathTick.CompareTo(a.DeathTick);
                }
                if (a.Kills != b.Kills) return b.Kills.CompareTo(a.Kills);

                return a.PlayerId.CompareTo(b.PlayerId);
            });

            // 랭킹 점수 확정 = 순위 보상 + 킬 x 10
            for (int i = 0; i < players.Count; i++)
            {
                ClientSession p = players[i];

                if (i < RANK_REWARD.Length)
                {
                    p.RankReward = RANK_REWARD[i];
                }
                else
                {
                    p.RankReward = 0;
                }

                p.KillReward = p.Kills * KILL_REWARD;
                p.Score = p.RankReward + p.KillReward;
            }

            // 결과판 : 순위,닉네임,최종점수,킬,생존(1/0),순위보상,킬보상,접속번호
            // (앞 3개는 예전 형식과 같음)
            var board = new StringBuilder();
            for (int i = 0; i < players.Count; i++)
            {
                ClientSession p = players[i];
                if (board.Length > 0) board.Append('|');
                board.Append($"{i + 1},{p.Nickname},{p.Score},{p.Kills},{(p.IsAlive ? 1 : 0)},{p.RankReward},{p.KillReward},{p.PlayerId}");
            }

            Console.WriteLine($"[판] {_roundNo}판 끝 — {players.Count}명 · " +
                              (players.Count > 0 ? $"1위 {players[0].Nickname} {players[0].Score}점" : "참가자 없음"));

            AnimalFighterServer.Instance.Broadcast(new RoundEndPacket
            {
                RoundNo = _roundNo,
                Board = board.ToString(),
                NextInSec = BREAK_SECONDS,
            });

            var record = new MatchRecord
            {
                RoundNo = _roundNo,
                StartedAt = _roundStartedAt,
                EndedAt = DateTime.Now,
                Events = _events,          // [10주차] 판 로그
            };

            var seen = new HashSet<int>();
            for (int i = 0; i < players.Count; i++)
            {
                ClientSession s = players[i];
                if (s.DbPlayerId == 0) continue;           // 손님은 저장하지 않음
                if (!seen.Add(s.DbPlayerId)) continue;     // 같은 계정이 두 번이면 한 번만

                record.Entries.Add(new MatchEntry
                {
                    PlayerId = s.DbPlayerId,
                    Nickname = s.Nickname,
                    Score = s.Score,
                    Ranking = i + 1,
                    Coins = s.Coins,
                    Gems = s.Gems,
                    Kills = s.Kills,
                    Alive = s.IsAlive,
                    RankReward = s.RankReward,
                    KillReward = s.KillReward,
                });
            }

            if (record.Entries.Count > 0)
            {
                if (SlowDbDemo)
                {
                    BlockingSaveForDemo(record);
                }
                else
                {
                    _saveQueue.Enqueue(record);            // ✓ 넣고 바로 다음 틱으로
                    Console.WriteLine($"[판] {_roundNo}판 결과를 저장 큐에 넣었습니다 ({record.Entries.Count}명)");
                }
            }
        }

        public static bool SlowDbDemo = false;

        private void BlockingSaveForDemo(MatchRecord record)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("[판] ✗ 틱 안에서 저장을 기다립니다 (--slowdb) — 게임이 멈춥니다");
            Console.ResetColor();

            var sw = System.Diagnostics.Stopwatch.StartNew();
            System.Threading.Thread.Sleep(2000);              // 느린 DB 흉내
            try { MatchRepository.SaveAsync(record).GetAwaiter().GetResult(); }
            catch (Exception ex) { Console.WriteLine($"[판] 저장 실패 : {ex.Message}"); }

            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[판] ✗ 저장이 끝났습니다 — {sw.ElapsedMilliseconds}ms 동안 틱이 멈춰 있었습니다");
            Console.ResetColor();
        }

        public async Task SendRoundInfoAsync(ClientSession s)
        {
            if (!_inRound) return;

            int remain = (int)Math.Ceiling((_phaseEndsAt - DateTime.Now).TotalSeconds);
            if (remain < 1) return;

            await s.SendAsync(new RoundStartPacket
            {
                RoundNo = _roundNo,
                Seconds = remain,
            });
        }

        public int RemainSeconds =>
            Math.Max(0, (int)Math.Ceiling((_phaseEndsAt - DateTime.Now).TotalSeconds));

        private void IntakeInputs()
        {
            while (_udp.Inputs.TryDequeue(out InputCommand cmd))
            {
                _inputCount++;

                ClientSession? s = AnimalFighterServer.Instance.FindSession(cmd.PlayerId);
                if (s == null)
                {
                    _rejectCount++;
                    continue;
                }

                if (s.UdpEndPoint == null)
                {
                    s.UdpEndPoint = cmd.From;
                    Console.WriteLine($"[UDP] {s.Nickname} 주소 등록 : {cmd.From}");
                }
                else if (!Equals(s.UdpEndPoint, cmd.From))
                {
                    _rejectCount++;
                    continue;
                }

                if (cmd.Seq <= s.LastSeq)
                {
                    _rejectCount++;
                    continue;
                }
                s.LastSeq = cmd.Seq;

                // 탈락했거나, 판 도중에 들어와서 다음 판을 기다리는 사람은 이동/공격 불가
                if (!s.IsAlive || (_inRound && !s.InMatch))
                {
                    s.AckSeq = cmd.Seq;
                    continue;
                }

                if (Math.Abs(cmd.Dx) > 1 || Math.Abs(cmd.Dy) > 1)
                {
                    _rejectCount++;
                    continue;
                }

                if (cmd.IsFire)
                {
                    if (_inRound && s.IsAlive && s.InMatch)
                        FireBullet(s, cmd);

                    continue;
                }

                if (!_pending.TryGetValue(cmd.PlayerId, out Queue<InputCommand>? q))
                {
                    q = new Queue<InputCommand>();
                    _pending[cmd.PlayerId] = q;
                }

                if (!DefenseOff && q.Count >= MAX_PENDING)
                {
                    q.Dequeue();          // 가장 오래된 것을 버리고
                    _dropCount++;
                }

                q.Enqueue(cmd);           // 방금 온 것은 넣는다
            }
        }

        private void FireBullet(ClientSession s, InputCommand cmd)
        {
            if (_tick < s.NextFireTick) return;

            if (cmd.Dx == 0 && cmd.Dy == 0) return;

            s.NextFireTick = _tick + FIRE_TICKS;

            int damage = BASE_DAMAGE;

            if (s.IsPowered)
            {
                damage = BASE_DAMAGE * 2;
            }

            _bullets.Add(new Bullet
            {
                Id = ++_nextBulletId,
                OwnerId = s.PlayerId,
                X = s.X,
                Y = s.Y,
                Dx = cmd.Dx,
                Dy = cmd.Dy,
                Damage = damage,
            });

            if (s.IsPowered)
            {
                Console.WriteLine($"[공격] {s.Nickname} 총알 발사 (강화 x2)");
            }
            else
            {
                Console.WriteLine($"[공격] {s.Nickname} 총알 발사");
            }
        }

        private void StepBullets(List<ClientSession> sessions)
        {
            if (_tick % 3 != 0) return;

            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                var b = _bullets[i];

                b.X += b.Dx;
                b.Y += b.Dy;

                if (b.X < 0 || b.X >= MAP_W ||
                    b.Y < 0 || b.Y >= MAP_H)
                {
                    _bullets.RemoveAt(i);
                    continue;
                }

                foreach (var s in sessions)
                {
                    if (s.PlayerId == b.OwnerId) continue;
                    if (!s.IsAlive || !s.InMatch || s.UdpEndPoint == null) continue;

                    if (s.X == b.X && s.Y == b.Y)
                    {
                        s.Hp = Math.Max(0, s.Hp - b.Damage);

                        if (s.Hp == 0 && s.IsAlive)   // 살아있다가 처음 0이 됐을 때만 (킬 중복 방지)
                        {
                            s.IsAlive = false;
                            s.DeathTick = _tick;
                            s.PowerUntil = DateTime.MinValue;   // 죽으면 강화 초기화

                            var owner = AnimalFighterServer.Instance.FindSession(b.OwnerId);
                            if (owner != null && owner.InMatch)
                                owner.Kills++;

                            Console.WriteLine($"[사망] {s.Nickname}" + (owner != null ? $" ← {owner.Nickname} ({owner.Kills}킬)" : ""));

                            _events.Add(new RoundEvent
                            {
                                T = Math.Round((DateTime.Now - _roundStartedAt).TotalSeconds, 1),
                                Type = "kill",
                                Who = owner != null ? owner.Nickname : "",
                                Target = s.Nickname,
                                X = s.X,
                                Y = s.Y,
                            });

                            _ = BroadcastScoreAsync(sessions);
                        }

                        Console.WriteLine($"[피격] {s.Nickname} -{b.Damage} HP: {s.Hp}");

                        _bullets.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private void StepPlayers(List<ClientSession> sessions)
        {
            foreach (var s in sessions)
            {
                if (!s.IsAlive || (_inRound && !s.InMatch))
                {
                    _pending.Remove(s.PlayerId);
                    continue;
                }

                if (!DefenseOff && _tick < s.NextStepTick) continue;

                if (!_pending.TryGetValue(s.PlayerId, out Queue<InputCommand>? q)) continue;
                if (q.Count == 0) continue;

                InputCommand cmd = q.Dequeue();

                s.NextStepTick = _tick + STEP_TICKS;

                s.X = Math.Clamp(s.X + cmd.Dx, 0, MAP_W - 1);
                s.Y = Math.Clamp(s.Y + cmd.Dy, 0, MAP_H - 1);

                s.AckSeq = cmd.Seq;
            }

            if (_pending.Count > sessions.Count)
            {
                var live = new HashSet<int>();
                foreach (var s in sessions) live.Add(s.PlayerId);

                var gone = new List<int>();
                foreach (int id in _pending.Keys)
                    if (!live.Contains(id)) gone.Add(id);

                foreach (int id in gone) _pending.Remove(id);
            }
        }

        private void SpawnItem()
        {
            if (_items.Count >= MAX_ITEMS) return;

            int id = ++_nextItemId;

            _items[id] = new Item
            {
                Id = id,
                X = _rng.Next(0, MAP_W),
                Y = _rng.Next(0, MAP_H),
                Type = _rng.Next(100) < GEM_PERCENT ? 1 : 0,
            };
        }

        private async Task CheckPickupsAsync(List<ClientSession> sessions)
        {
            if (_items.Count == 0) return;

            var taken = new List<(ClientSession who, Item what)>();

            foreach (var s in sessions)
            {
                if (s.UdpEndPoint == null || !s.IsAlive || !s.InMatch) continue;

                foreach (var item in _items.Values)
                {
                    if (Math.Abs(item.X - s.X) > PICK_RANGE) continue;
                    if (Math.Abs(item.Y - s.Y) > PICK_RANGE) continue;

                    taken.Add((s, item));
                    break;
                }
            }

            foreach (var (who, what) in taken)
            {
                if (!_items.Remove(what.Id)) continue;

                // [배틀로얄] 아이템 점수(+1/+5) 없음. 획득 횟수만 기록 (DB 통계용)
                if (what.Type == 1) who.Gems++;
                else who.Coins++;

                // [아이템 효과] 서버에서 직접 적용
                int heal = 0;
                int powerSec = 0;
                if (what.Type == 1)
                {
                    // 보석 : 공격력 2배. 또 먹으면 중첩 없이 시간만 다시 5초
                    who.PowerUntil = DateTime.Now.AddSeconds(POWER_SECONDS);
                    powerSec = POWER_SECONDS;
                    Console.WriteLine($"[아이템] {who.Nickname} 보석 → 공격력 x2 ({POWER_SECONDS}초)");
                }
                else
                {
                    // 코인 : HP 20 회복, 100 넘지 않게
                    heal = COIN_HEAL;

                    if (who.Hp + heal > MAX_HP)
                    {
                        heal = MAX_HP - who.Hp;
                    }

                    if (heal < 0)
                    {
                        heal = 0;
                    }

                    who.Hp += heal;
                    Console.WriteLine($"[아이템] {who.Nickname} 코인 → HP +{heal} ({who.Hp})");
                }

                double t = Math.Round((DateTime.Now - _roundStartedAt).TotalSeconds, 1);
                _events.Add(new RoundEvent
                {
                    T = t,
                    Type = "pickup",
                    Who = who.Nickname,
                    Item = what.Type == 1 ? "gem" : "coin",
                    X = what.X,
                    Y = what.Y,
                });


                AnimalFighterServer.Instance.Broadcast(new TakenPacket
                {
                    ItemId = what.Id,
                    PlayerId = who.PlayerId,
                    Nickname = who.Nickname,
                    ItemType = what.Type,
                    Points = 0,          // 아이템 점수 없음
                    Heal = heal,
                    PowerSec = powerSec,
                });
            }

        }

        private Task BroadcastScoreAsync(List<ClientSession> sessions)
        {
            var sb = new StringBuilder();

            foreach (var s in sessions)
            {
                if (sb.Length > 0) sb.Append('|');
                sb.Append($"{s.PlayerId},{s.Nickname},{s.Kills}");   // [배틀로얄] 점수 대신 킬 수
            }

            AnimalFighterServer.Instance.Broadcast(new ScorePacket { Board = sb.ToString() });
            return Task.CompletedTask;
        }

        private async Task BroadcastAsync(List<ClientSession> sessions)
        {
            if (sessions.Count == 0) return;

            var body = new StringBuilder();
            bool any = false;

            foreach (var s in sessions)
            {
                if (s.UdpEndPoint == null) continue;
                // 6번째 값 : 공격력 강화 남은 시간 (0.1초 단위, 없으면 0)
                int powerLeft = 0;
                if (s.IsPowered)
                    powerLeft = (int)Math.Ceiling((s.PowerUntil - DateTime.Now).TotalMilliseconds / 100.0);
                // 7번째 : 상태 (1 생존 · 0 탈락 · 2 다음 판 대기), 8번째 : 킬 수
                int status;

                if (_inRound && !s.InMatch)
                {
                    status = 2;
                }
                else if (s.IsAlive)
                {
                    status = 1;
                }
                else
                {
                    status = 0;
                }

                body.Append($"|{s.PlayerId},{s.Nickname},{s.X},{s.Y},{s.Hp},{powerLeft},{status},{s.Kills}");
                any = true;
            }

            if (!any) return;

            var items = new StringBuilder(UdpPacket.ITEMS);
            foreach (var it in _items.Values)
                items.Append($"|{it.Id},{it.X},{it.Y},{it.Type}");

            string bodyMsg = body.ToString();
            string itemsMsg = items.ToString();

            var bullets = new StringBuilder("BULLETS");

            foreach (var b in _bullets)
                bullets.Append($"|{b.Id},{b.X},{b.Y}");

            string bulletsMsg = bullets.ToString();

            foreach (var s in sessions)
            {
                if (s.UdpEndPoint == null) continue;

                string stateMsg = $"{UdpPacket.STATE}|{s.AckSeq}{bodyMsg}";

                await _udp.SendToAsync(s.UdpEndPoint, stateMsg);
                await _udp.SendToAsync(s.UdpEndPoint, itemsMsg);
                await _udp.SendToAsync(s.UdpEndPoint, bulletsMsg);
            }
        }
    }
}
