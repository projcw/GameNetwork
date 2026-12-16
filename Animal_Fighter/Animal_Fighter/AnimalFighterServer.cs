using Animal_Fighter;
using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Animal_Fighter
{
    public class AnimalFighterServer
    {
        public static AnimalFighterServer Instance { get; private set; } = null!;

        private const int PORT = 7777;

        private const int MAX_PLAYERS = 4;

        private Socket? _listenSocket;
        private int _nextPlayerId = 0;

        private GameLoop? _gameLoop;
        private readonly System.Diagnostics.Stopwatch _uptime = new();

        private readonly SaveQueue _saveQueue = new SaveQueue();

        public GameLoop Loop => _gameLoop!;

        private readonly ConcurrentDictionary<int, ClientSession> _sessions = new();

        public AnimalFighterServer()
        {
            Instance = this;
        }

        public async Task StartAsync()
        {
            PrintBanner();
            _uptime.Start();

            await Db.CheckAsync();
            _ = _saveQueue.RunAsync();

            try
            {
                if (await RedisCache.ConnectAsync())
                    await RankingCache.EnsureFilledAsync("서버 시작");
            }
            catch (NotImplementedException ex)
            {
                Console.WriteLine($"[Redis] {ex.Message} 이 아직 비어 있습니다. Redis 없이 시작합니다.");
            }

            RedisCache.Reconnected += () => _ = RankingCache.EnsureFilledAsync("재연결");

            try
            {
                if (await MongoStore.ConnectAsync())
                    Console.WriteLine($"[Mongo] 판 로그 {await MatchLogRepository.CountAsync()}개");
            }
            catch (NotImplementedException ex)
            {
                Console.WriteLine($"[Mongo] {ex.Message} 이 아직 비어 있습니다. MongoDB 없이 시작합니다.");
            }

            _listenSocket = new Socket(
                AddressFamily.InterNetwork,  // IPv4
                SocketType.Stream,           // TCP는 Stream
                ProtocolType.Tcp);

            IPEndPoint endPoint = new IPEndPoint(IPAddress.Any, PORT);
            _listenSocket.Bind(endPoint);

            _listenSocket.Listen(100);

            Console.WriteLine($"[TCP] 포트 {PORT}번에서 접속을 기다립니다...");

            var udpServer = new UdpServer();
            _ = udpServer.StartAsync();

            _gameLoop = new GameLoop(udpServer, _saveQueue);
            _ = _gameLoop.RunAsync();

            _ = StatsLoopAsync();
            _ = ConsoleCommandLoopAsync();

            while (true)
            {
                Socket clientSocket = await _listenSocket.AcceptAsync();

                if (_sessions.Count >= MAX_PLAYERS)
                {
                    Console.WriteLine("[접속 거부] 최대 접속 인원 초과");
                    clientSocket.Close();
                    continue;
                }

                int playerId = Interlocked.Increment(ref _nextPlayerId);

                ClientSession session = new ClientSession(clientSocket, playerId);
                _sessions.TryAdd(playerId, session);

                Console.WriteLine($"[현재 접속자] {_sessions.Count}명");

                _ = session.RunAsync();
            }
        }

        private async Task StatsLoopAsync()
        {
            while (true)
            {
                await Task.Delay(2000);
                if (_gameLoop == null) continue;

                Console.WriteLine(
                    (GameLoop.DefenseOff ? "[방어OFF] " : "") +
                    $"[통계] t={_uptime.Elapsed.TotalSeconds,5:F0}s | " +
                    $"접속 {_sessions.Count,3} | " +
                    $"틱 {_gameLoop.Tick,6} | " +
                    $"입력 {_gameLoop.InputCount,7} | " +
                    $"거부 {_gameLoop.RejectCount,6} | " +
                    $"폐기 {_gameLoop.DropCount,6} | " +
                    $"아이템 {_gameLoop.ItemCount,2} | " +
                    $"{_gameLoop.RoundNo}판 {(_gameLoop.InRound ? "진행" : "휴식")} {_gameLoop.RemainSeconds,2}s | " +
                    $"저장 {_saveQueue.Saved} 실패 {_saveQueue.Failed} 대기 {_saveQueue.Pending}");
            }
        }

        private async Task ConsoleCommandLoopAsync()
        {
            await Task.Yield();

            while (true)
            {
                string? line = await Task.Run(() => Console.ReadLine());
                if (line == null) return;            // 입력이 없는 환경(서비스 등)

                string trimmed = line.Trim();
                if (trimmed.StartsWith("log "))
                {
                    await PrintRecentLogsAsync(trimmed.Substring(4).Trim());
                    continue;
                }
                if (trimmed.StartsWith("replay "))
                {
                    if (long.TryParse(trimmed.Substring(7).Trim(), out long id)) await PrintReplayAsync(id);
                    else Console.WriteLine("  사용법 : replay 판번호   (예 : replay 7)");
                    continue;
                }

                switch (line.Trim().ToLower())
                {
                    case "rank":
                        await PrintRankingAsync();
                        break;

                    case "rankdb":
                        await PrintRankingFromDbAsync();
                        break;

                    case "rebuild":
                        await RebuildRankingAsync();
                        break;

                    case "who":
                        foreach (var s in GetSessions())
                            Console.WriteLine($"  접속번호 {s.PlayerId,3} · DB id {s.DbPlayerId,4} · {s.Nickname} · {s.Score}점");
                        break;

                    case "":
                        break;

                    default:
                        Console.WriteLine("  명령 : rank (Redis 랭킹) · rankdb (MySQL 랭킹) · rebuild (Redis 다시 채우기) · who (접속자)");
                        Console.WriteLine("         log 닉네임 (최근 판 5개 · MongoDB) · replay 판번호 (판 다시 보기 · MongoDB)");
                        break;
                }
            }
        }

        private static async Task PrintRecentLogsAsync(string nickname)
        {
            if (!MongoStore.IsAvailable) { Console.WriteLine("  MongoDB 가 연결되어 있지 않습니다."); return; }
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var logs = await MatchLogRepository.RecentByNicknameAsync(nickname, 5);
                Console.WriteLine($"  ── {nickname} 의 최근 판 {logs.Count}개 (MongoDB · {sw.Elapsed.TotalMilliseconds:0.0}ms) ──");
                foreach (var log in logs)
                {
                    var me = log.Players.Find(p => p.Nickname == nickname);
                    if (me == null) continue;
                    Console.WriteLine($"  판번호 {log.MatchId,4} · {log.EndedAt.ToLocalTime():MM-dd HH:mm} · {me.Ranking}위/{log.Players.Count}명 · {me.Score,3}점 · 코인 {me.Coins} · 보석 {me.Gems} · 사건 {log.Events.Count}개");
                }
                if (logs.Count == 0) Console.WriteLine("  판 기록이 없습니다.");
            }
            catch (NotImplementedException ex) { Console.WriteLine($"  {ex.Message} 이 비어 있습니다."); }
            catch (Exception ex) { Console.WriteLine($"  읽지 못했습니다 : {ex.GetType().Name}"); }
        }

        private static async Task PrintReplayAsync(long matchId)
        {
            if (!MongoStore.IsAvailable) { Console.WriteLine("  MongoDB 가 연결되어 있지 않습니다."); return; }
            try
            {
                MatchLog? log = await MatchLogRepository.FindByMatchIdAsync(matchId);
                if (log == null) { Console.WriteLine($"  판번호 {matchId} 의 로그가 없습니다."); return; }

                Console.WriteLine($"  ── 판번호 {log.MatchId} ({log.RoundNo}판) · {log.StartedAt.ToLocalTime():HH:mm:ss} ~ {log.EndedAt.ToLocalTime():HH:mm:ss} ──");
                foreach (var e in log.Events)
                {
                    string what = e.Type switch
                    {
                        "pickup" => $"{e.Who} 이(가) {(e.Item == "gem" ? "보석" : "코인")} 획득 ({e.X},{e.Y})",
                        "lead" => $"★ {e.Who} 선두! ({e.Score}점)",
                        "kill" => $"⚔ {e.Who} → {e.Target} 처치",
                        _ => $"{e.Type} {e.Who}",
                    };
                    Console.WriteLine($"  {e.T,5:0.0}s  {what}");
                }
                Console.WriteLine("  결과 : " + string.Join(" · ", log.Players.ConvertAll(p => $"{p.Ranking}위 {p.Nickname} {p.Score}점 ({p.Kills}킬)")));
            }
            catch (NotImplementedException ex) { Console.WriteLine($"  {ex.Message} 가 비어 있습니다."); }
            catch (Exception ex) { Console.WriteLine($"  읽지 못했습니다 : {ex.GetType().Name}"); }
        }

        private static async Task PrintRankingAsync()
        {
            if (!RedisCache.IsAvailable)
            {
                Console.WriteLine("  Redis 가 연결되어 있지 않아 MySQL 에서 읽습니다.");
                await PrintRankingFromDbAsync();
                return;
            }

            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var top = await RankingCache.TopAsync(10);
                long total = await RankingCache.CountAsync();
                sw.Stop();

                Console.WriteLine($"  ── 랭킹 TOP 10 (Redis · {total}명 중 · {sw.Elapsed.TotalMilliseconds:0.0}ms) ──");
                foreach (var e in top)
                    Console.WriteLine($"  {e.Rank,2}위  {e.Nickname,-10} {e.Score,4}점");
            }
            catch (NotImplementedException ex)
            {
                Console.WriteLine($"  {ex.Message} 가 비어 있습니다. MySQL 에서 읽습니다.");
                await PrintRankingFromDbAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  Redis 에서 읽지 못했습니다 : {ex.Message}");
            }
        }

        private static async Task RebuildRankingAsync()
        {
            if (!RedisCache.IsAvailable || !Db.IsAvailable)
            {
                Console.WriteLine("  Redis 와 MySQL 이 둘 다 연결되어 있어야 합니다.");
                return;
            }
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                int n = await RankingCache.RebuildAsync();
                Console.WriteLine($"  [랭킹] MySQL 에서 {n}명을 다시 채웠습니다 ({sw.ElapsedMilliseconds}ms)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  다시 채우지 못했습니다 : {ex.Message}");
            }
        }

        private static async Task PrintRankingFromDbAsync()
        {
            if (!Db.IsAvailable)
            {
                Console.WriteLine("  DB 없이 실행 중이라 랭킹이 없습니다.");
                return;
            }

            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var top = await RankingRepository.TopAsync(10);
                sw.Stop();

                Console.WriteLine($"  ── 랭킹 TOP 10 (MySQL · {sw.Elapsed.TotalMilliseconds:0.0}ms) ──");
                for (int i = 0; i < top.Count; i++)
                    Console.WriteLine($"  {i + 1,2}위  {top[i].Nickname,-10} {top[i].BestScore,4}점  ({top[i].GamesPlayed}판)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  랭킹을 읽지 못했습니다 : {ex.Message}");
            }
        }

        public void RemoveSession(int playerId)
        {
            _sessions.TryRemove(playerId, out _);
            Console.WriteLine($"[현재 접속자] {_sessions.Count}명");
        }


        public ClientSession? FindSession(int playerId)
        {
            _sessions.TryGetValue(playerId, out ClientSession? session);
            return session;
        }

        private readonly ConcurrentDictionary<int, int> _accounts = new();

        public bool TryClaimAccount(int dbPlayerId, int playerId)
            => _accounts.TryAdd(dbPlayerId, playerId);

        public void ReleaseAccount(int dbPlayerId, int playerId)
            => _accounts.TryRemove(new System.Collections.Generic.KeyValuePair<int, int>(dbPlayerId, playerId));

        public ClientSession? FindSessionByDbId(int dbPlayerId)
            => _accounts.TryGetValue(dbPlayerId, out int playerId) ? FindSession(playerId) : null;

        public System.Collections.Generic.List<ClientSession> GetSessions()
        {
            return new System.Collections.Generic.List<ClientSession>(_sessions.Values);
        }

        public void Broadcast(object packet, int exceptPlayerId = -1)
        {
            foreach (var pair in _sessions)
            {
                if (pair.Key == exceptPlayerId) continue;
                _ = pair.Value.SendAsync(packet);
            }
        }

        private void PrintBanner()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("========================================");
            Console.WriteLine("       Animal Fighter Game Server");
            Console.WriteLine("========================================");
            Console.WriteLine("TCP 7777 / UDP 7778");
            Console.WriteLine("MySQL / Redis / MongoDB");
            Console.WriteLine("========================================");
            Console.ResetColor();

            if (GameLoop.DefenseOff)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine();
                Console.WriteLine("  ★★  방어 OFF 모드로 실행 중입니다 (--nodefense)  ★★");
                Console.WriteLine("      입력 버퍼 상한 · 걸음 쿨타임이 꺼져 있습니다.");
                Console.WriteLine("      예제 G 6번(속도핵)이 뚫립니다. 시연용입니다.");
                Console.ResetColor();
            }

            if (PlayerRepository.UnsafeSql)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine();
                Console.WriteLine("  ★★  SQL 을 문자열로 붙이는 모드입니다 (--unsafesql)  ★★");
                Console.WriteLine("      예제 G 7번(SQL 인젝션)이 뚫립니다. 시연용입니다.");
                Console.ResetColor();
            }

            if (GameLoop.SlowDbDemo)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine();
                Console.WriteLine("  ★★  판 저장을 틱 안에서 기다리는 모드입니다 (--slowdb)  ★★");
                Console.WriteLine("      판이 끝날 때마다 게임 전체가 멈춥니다. 시연용입니다.");
                Console.ResetColor();
            }

            Console.WriteLine();
        }

        public static async Task Main(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];

                if (a == "--nodefense" || a == "-n")
                    GameLoop.DefenseOff = true;
                else if (a == "--unsafesql")
                    PlayerRepository.UnsafeSql = true;
                else if (a == "--slowdb")
                    GameLoop.SlowDbDemo = true;
                else if (a == "--round" && i + 1 < args.Length && int.TryParse(args[i + 1], out int sec) && sec >= 5)
                {
                    GameLoop.RoundSeconds = sec;
                    i++;
                }
            }

            AnimalFighterServer server = new AnimalFighterServer();

            try
            {
                await server.StartAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[서버 에러] {ex.Message}");
                Console.WriteLine("아무 키나 누르면 종료합니다.");
                Console.ReadKey();
            }
        }
    }
}
