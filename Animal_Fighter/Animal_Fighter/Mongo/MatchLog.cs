using System;
using System.Collections.Generic;
using System.Linq;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace  Animal_Fighter
{
    [BsonIgnoreExtraElements]
    public class MatchLog
    {
        [BsonId]                     public ObjectId        Id        { get; set; }
        [BsonElement("match_id")]    public long            MatchId   { get; set; }
        [BsonElement("round_no")]    public int             RoundNo   { get; set; }
        [BsonElement("started_at")]  public DateTime        StartedAt { get; set; }
        [BsonElement("ended_at")]    public DateTime        EndedAt   { get; set; }
        [BsonElement("players")]     public List<LogPlayer> Players   { get; set; } = new List<LogPlayer>();
        [BsonElement("events")]      public List<LogEvent>  Events    { get; set; } = new List<LogEvent>();

        public static MatchLog From(MatchRecord m, long matchId) => new MatchLog
        {
            MatchId   = matchId,
            RoundNo   = m.RoundNo,
            StartedAt = m.StartedAt.ToUniversalTime(),
            EndedAt   = m.EndedAt.ToUniversalTime(),
            Players   = m.Entries.Select(e => new LogPlayer
            {
                DbId = e.PlayerId, Nickname = e.Nickname, Score = e.Score,
                Ranking = e.Ranking, Coins = e.Coins, Gems = e.Gems,
                Kills = e.Kills, Alive = e.Alive, RankReward = e.RankReward, KillReward = e.KillReward,
            }).ToList(),
            Events    = m.Events.Select(e => new LogEvent
            {
                T = e.T, Type = e.Type, Who = e.Who,
                Item = e.Item, Points = e.Points, X = e.X, Y = e.Y, Score = e.Score,
                Target = e.Target,
            }).ToList(),
        };
    }

    [BsonIgnoreExtraElements]
    public class LogPlayer
    {
        [BsonElement("db_id")]    public int    DbId     { get; set; }
        [BsonElement("nickname")] public string Nickname { get; set; } = "";
        [BsonElement("score")]    public int    Score    { get; set; }
        [BsonElement("ranking")]  public int    Ranking  { get; set; }
        [BsonElement("coins")]    public int    Coins    { get; set; }
        [BsonElement("gems")]     public int    Gems     { get; set; }
        // [배틀로얄] 추가 (예전 로그에는 없음 → 읽을 때 0/false)
        [BsonElement("kills")]       public int  Kills      { get; set; }
        [BsonElement("alive")]       public bool Alive      { get; set; }
        [BsonElement("rank_reward")] public int  RankReward { get; set; }
        [BsonElement("kill_reward")] public int  KillReward { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class LogEvent
    {
        [BsonElement("t")]      public double  T      { get; set; }
        [BsonElement("type")]   public string  Type   { get; set; } = "";
        [BsonElement("who")]    public string  Who    { get; set; } = "";
        [BsonElement("item"),   BsonIgnoreIfNull] public string? Item   { get; set; }
        [BsonElement("points"), BsonIgnoreIfNull] public int?    Points { get; set; }
        [BsonElement("x"),      BsonIgnoreIfNull] public int?    X      { get; set; }
        [BsonElement("y"),      BsonIgnoreIfNull] public int?    Y      { get; set; }
        [BsonElement("score"),  BsonIgnoreIfNull] public int?    Score  { get; set; }
        [BsonElement("target"), BsonIgnoreIfNull] public string? Target { get; set; }
    }
}
