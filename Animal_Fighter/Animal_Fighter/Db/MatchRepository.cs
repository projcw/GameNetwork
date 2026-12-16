using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySqlConnector;

namespace  Animal_Fighter
{
    public class MatchEntry
    {
        public int    PlayerId { get; set; }   // ★ DB 의 players.id (접속 번호 PlayerId 가 아님)
        public string Nickname { get; set; } = "";
        public int    Score    { get; set; }
        public int    Ranking  { get; set; }
        public int    Coins    { get; set; }
        public int    Gems     { get; set; }

        // [배틀로얄] MySQL 테이블에는 컬럼이 없어서 저장 안 하고 MongoDB 로그에만 남김
        public int    Kills      { get; set; }
        public bool   Alive      { get; set; }
        public int    RankReward { get; set; }
        public int    KillReward { get; set; }
    }

    public class MatchRecord
    {
        public int              RoundNo   { get; set; }
        public DateTime         StartedAt { get; set; }
        public DateTime         EndedAt   { get; set; }
        public List<MatchEntry> Entries   { get; set; } = new List<MatchEntry>();

        public List<RoundEvent> Events    { get; set; } = new List<RoundEvent>();
    }

    public class RoundEvent
    {
        public double  T      { get; set; }          // 판 시작부터 몇 초
        public string  Type   { get; set; } = "";    // "pickup" · "kill" (예전 "lead")
        public string  Who    { get; set; } = "";
        public string? Item   { get; set; }          // pickup : "coin" · "gem"
        public int?    Points { get; set; }          // pickup
        public int?    X      { get; set; }          // pickup
        public int?    Y      { get; set; }          // pickup
        public int?    Score  { get; set; }          // lead : 그때 점수
        public string? Target { get; set; }          // kill : 쓰러진 사람
    }

    public static class MatchRepository
    {
        public static async Task<long> SaveAsync(MatchRecord match)
        {
            await using MySqlConnection conn = await Db.OpenAsync();
            await using MySqlTransaction tx = await conn.BeginTransactionAsync();

            try
            {
                await using var insertMatch = new MySqlCommand(
                    "INSERT INTO matches (started_at, ended_at) VALUES (@start, @end)", conn, tx);
                insertMatch.Parameters.AddWithValue("@start", match.StartedAt);
                insertMatch.Parameters.AddWithValue("@end",   match.EndedAt);
                await insertMatch.ExecuteNonQueryAsync();

                long matchId = insertMatch.LastInsertedId;

                foreach (MatchEntry e in match.Entries)
                {
                    await using var insertResult = new MySqlCommand(
                        "INSERT INTO match_results (match_id, player_id, score, ranking, coins, gems) " +
                        "VALUES (@m, @p, @s, @r, @c, @g)", conn, tx);
                    insertResult.Parameters.AddWithValue("@m", matchId);
                    insertResult.Parameters.AddWithValue("@p", e.PlayerId);
                    insertResult.Parameters.AddWithValue("@s", e.Score);
                    insertResult.Parameters.AddWithValue("@r", e.Ranking);
                    insertResult.Parameters.AddWithValue("@c", e.Coins);
                    insertResult.Parameters.AddWithValue("@g", e.Gems);
                    await insertResult.ExecuteNonQueryAsync();

                    await using var updatePlayer = new MySqlCommand(
                        "UPDATE players SET " +
                        "  total_score  = total_score + @s, " +
                        "  best_score   = GREATEST(best_score, @s), " +
                        "  games_played = games_played + 1 " +
                        "WHERE id = @p", conn, tx);
                    updatePlayer.Parameters.AddWithValue("@s", e.Score);
                    updatePlayer.Parameters.AddWithValue("@p", e.PlayerId);
                    await updatePlayer.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return matchId;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;      // 저장 큐에 실패를 알립니다
            }
        }
    }
}
