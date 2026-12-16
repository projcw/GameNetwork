using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace  Animal_Fighter
{
    public class SaveQueue
    {
        private const int MAX_TRY = 3;

        private const int RETRY_DELAY_MS = 2000;

        private readonly Channel<MatchRecord> _channel = Channel.CreateUnbounded<MatchRecord>();

        private int _pending;
        private long _saved;
        private long _failed;

        public int  Pending => Volatile.Read(ref _pending);
        public long Saved   => Interlocked.Read(ref _saved);
        public long Failed  => Interlocked.Read(ref _failed);

        public void Enqueue(MatchRecord match)
        {
            Interlocked.Increment(ref _pending);
            _channel.Writer.TryWrite(match);
        }

        public async Task RunAsync()
        {
            await foreach (MatchRecord m in _channel.Reader.ReadAllAsync())
            {
                bool ok = false;

                for (int attempt = 1; attempt <= MAX_TRY && !ok; attempt++)
                {
                    try
                    {
                        long matchId = await MatchRepository.SaveAsync(m);

                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine($"[저장] {m.RoundNo}판 → matches.id {matchId} ({m.Entries.Count}명)");
                        Console.ResetColor();

                        Interlocked.Increment(ref _saved);
                        ok = true;

                        await UpdateRankingAsync(m);

                        await SaveLogAsync(m, matchId);
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine($"[저장] {m.RoundNo}판 실패 ({attempt}/{MAX_TRY}) : {ex.Message}");
                        Console.ResetColor();

                        if (attempt < MAX_TRY)
                            await Task.Delay(RETRY_DELAY_MS);
                    }
                }

                if (!ok)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[저장 실패] {m.RoundNo}판을 끝내 저장하지 못했습니다.");
                    Console.ResetColor();
                    Interlocked.Increment(ref _failed);
                }

                Interlocked.Decrement(ref _pending);
            }
        }

        private static async Task SaveLogAsync(MatchRecord m, long matchId)
        {
            if (!MongoStore.IsAvailable) return;

            try
            {
                MatchLog log = MatchLog.From(m, matchId);
                await MatchLogRepository.InsertAsync(log);
                Console.WriteLine($"[로그] {m.RoundNo}판 → MongoDB (사건 {log.Events.Count}개 · _id {log.Id})");
            }
            catch (NotImplementedException ex)
            {
                Console.WriteLine($"[로그] {ex.Message} 가 비어 있습니다 — 판 로그를 남기지 않았습니다.");
            }
            catch (MongoDB.Driver.MongoWriteException ex) when (ex.WriteError.Category == MongoDB.Driver.ServerErrorCategory.DuplicateKey)
            {
                Console.WriteLine($"[로그] {m.RoundNo}판 로그는 이미 있습니다 (match_id {matchId} · 11000)");
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"[로그] MongoDB 저장 실패 (판 결과는 MySQL 에 저장됨) : {ex.GetType().Name}");
                Console.ResetColor();
            }
        }

        private static async Task UpdateRankingAsync(MatchRecord m)
        {
            if (!RedisCache.IsAvailable) return;

            try
            {
                var log = new System.Text.StringBuilder();

                foreach (MatchEntry e in m.Entries)
                {
                    if (e.PlayerId == 0) continue;

                    bool newBest = await RankingCache.UpdateBestAsync(e.Nickname, e.Score);
                    int? rank = await RankingCache.RankOfAsync(e.Nickname);
                    double? best = await RedisCache.Db0.SortedSetScoreAsync(RankingCache.KEY, e.Nickname);

                    if (log.Length > 0) log.Append(" · ");
                    log.Append($"{e.Nickname} {rank}위{(newBest ? "(새 기록)" : "")}");

                    ClientSession? s = AnimalFighterServer.Instance.FindSessionByDbId(e.PlayerId);
                    if (s != null)
                    {
                        _ = s.SendAsync(new ChatEchoPacket
                        {
                            Nickname = "랭킹",
                            Message  = $"전체 {rank}위 (최고 {best}점{(newBest ? " · 새 기록!" : "")})",
                        });
                    }
                }

                Console.WriteLine($"[랭킹] {m.RoundNo}판 반영 — {log}");
            }
            catch (NotImplementedException ex)
            {
                Console.WriteLine($"[랭킹] {ex.Message} 가 비어 있습니다 — 랭킹은 갱신하지 않았습니다.");
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"[랭킹] Redis 갱신 실패 (판은 저장됨) : {ex.Message}");
                Console.ResetColor();
            }
        }
    }
}
