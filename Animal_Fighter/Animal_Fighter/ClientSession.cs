using Newtonsoft.Json;
using System;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Animal_Fighter
{
    public class ClientSession
    {
        public int PlayerId { get; private set; }
        public string Nickname { get; private set; } = "Unknown";

        public int X { get; set; }
        public int Y { get; set; }

        public System.Net.EndPoint? UdpEndPoint { get; set; }

        public int LastSeq { get; set; }

        public int AckSeq { get; set; }

        public long NextStepTick { get; set; }

        public int Score { get; set; }

        public int Hp { get; set; } = 100;
        public bool IsAlive { get; set; } = true;
        public int Kills { get; set; } = 0;

        // [배틀로얄] 이번 판 참가자인지 (판 도중에 들어온 사람은 다음 판까지 대기)
        public bool InMatch { get; set; } = false;
        // [배틀로얄] 탈락한 틱 (늦게 탈락할수록 큼, 순위 계산용)
        public long DeathTick { get; set; } = 0;
        // [배틀로얄] 판 끝날 때 확정되는 보상 (Score = RankReward + KillReward)
        public int RankReward { get; set; }
        public int KillReward { get; set; }

        public long NextFireTick { get; set; }

        // [아이템 효과] 보석 먹으면 이 시각까지 공격력 2배 (서버 시간 기준)
        public DateTime PowerUntil { get; set; } = DateTime.MinValue;
        public bool IsPowered => IsAlive && DateTime.Now < PowerUntil;



        public int DbPlayerId { get; set; }
        public bool IsLoggedIn { get; private set; } = false;

        public int BestScore { get; set; }

        public int Coins { get; set; }
        public int Gems { get; set; }

        public const int MAX_NICKNAME = 20;

        private readonly Socket _socket;
        private bool _isConnected = true;

        public ClientSession(Socket socket, int playerId)
        {
            _socket = socket;
            PlayerId = playerId;
        }

        public async Task RunAsync()
        {
            Console.WriteLine($"[접속] ID:{PlayerId}  {_socket.RemoteEndPoint}");

            try
            {
                while (_isConnected)
                {
                    string? json = await PacketHelper.ReceiveAsync(_socket);

                    if (json == null) break;

                    Console.WriteLine($"[수신] ID:{PlayerId}  {json}");

                    await HandlePacketAsync(json);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[에러] ID:{PlayerId}  {ex.Message}");
            }
            finally
            {
                Disconnect();
            }
        }

        private async Task HandlePacketAsync(string json)
        {
            dynamic? packet = JsonConvert.DeserializeObject(json);
            if (packet == null) return;

            int type = (int)packet.Type;

            switch (type)
            {
                case PacketType.LOGIN:
                    await HandleLoginAsync(json);
                    break;

                default:
                    Console.WriteLine($"[경고] 모르는 패킷 타입: {type}");
                    break;
            }
        }

        private async Task HandleLoginAsync(string json)
        {
            LoginPacket? login = JsonConvert.DeserializeObject<LoginPacket>(json);
            if (login == null) return;

            string nick = (login.Nickname ?? "").Trim();
            if (nick.Length == 0) nick = $"Player{PlayerId}";
            if (nick.Length > MAX_NICKNAME) nick = nick.Substring(0, MAX_NICKNAME);

            Nickname = nick;
            string greeting;

            if (Db.IsAvailable)
            {
                try
                {
                    PlayerRecord player = await PlayerRepository.LoginAsync(nick);

                    if (!AnimalFighterServer.Instance.TryClaimAccount(player.Id, PlayerId))
                    {
                        Console.WriteLine($"[로그인] 거부 — {player.Nickname} 은(는) 이미 접속 중");
                        await SendAsync(new NoticePacket
                        {
                            Type = PacketType.PLAYER_OUT,
                            Message = $"{player.Nickname} 계정은 이미 접속 중입니다."
                        });
                        Disconnect();
                        return;
                    }

                    DbPlayerId = player.Id;
                    Nickname = player.Nickname;     // ★ DB 에 있는 이름이 진짜입니다
                    BestScore = player.BestScore;

                    greeting = player.GamesPlayed == 0
                        ? $"{Nickname}님, 처음 오셨네요! 환영합니다."
                        : $"{Nickname}님, 다시 오셨네요! 최고 점수 {player.BestScore}점 · {player.GamesPlayed}판";

                    greeting += await RankTextAsync(Nickname);

                    greeting += await LastMatchTextAsync(Nickname);
                }
                catch (NotImplementedException ex)
                {
                    Console.WriteLine($"[DB] {ex.Message} 가 비어 있습니다 — 손님으로 입장");
                    DbPlayerId = 0;
                    greeting = $"{Nickname}님, 환영합니다. (서버 로그인 코드 작성 중 — 저장되지 않습니다)";
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[DB] 로그인 실패 — 손님으로 입장 : {ex.Message}");
                    DbPlayerId = 0;
                    greeting = $"{Nickname}님, 환영합니다. (DB 연결 실패 — 이번 판은 저장되지 않습니다)";
                }
            }
            else
            {
                greeting = $"{Nickname}님, 환영합니다. (DB 없이 실행 중 — 저장되지 않습니다)";
            }

            Console.WriteLine($"[로그인] {Nickname} (접속번호 {PlayerId} · DB id {DbPlayerId})");

            await SendAsync(new WelcomePacket
            {
                PlayerId = PlayerId,
                Message = greeting,
                Nickname = Nickname,
                BestScore = BestScore,
            });

            IsLoggedIn = true;
            await AnimalFighterServer.Instance.Loop.SendRoundInfoAsync(this);

            AnimalFighterServer.Instance.Broadcast(new NoticePacket
            {
                Type = PacketType.PLAYER_IN,
                Message = $"{Nickname}님이 입장했습니다."
            }, exceptPlayerId: PlayerId);
        }

        private static async Task<string> RankTextAsync(string nickname)
        {
            if (!RedisCache.IsAvailable) return "";

            try
            {
                int? rank = await RankingCache.RankOfAsync(nickname);

                if (rank == null)
                {
                    return "";
                }

                return $" · 전체 {rank}위";
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static async Task<string> LastMatchTextAsync(string nickname)
        {
            if (!MongoStore.IsAvailable) return "";

            try
            {
                var recent = await MatchLogRepository.RecentByNicknameAsync(nickname, 1);
                if (recent.Count == 0) return "";

                LogPlayer? me = recent[0].Players.Find(p => p.Nickname == nickname);
                if (me == null)
                {
                    return "";
                }

                return $" · 지난 판 {me.Ranking}위 ({me.Score}점 · 보석 {me.Gems}개)";
            }
            catch (Exception)
            {
                return "";
            }
        }

        public async Task SendAsync(object packet)
        {
            if (!_isConnected) return;

            try
            {
                await PacketHelper.SendAsync(_socket, packet);
            }
            catch
            {
                Disconnect();
            }
        }

        public void Disconnect()
        {
            if (!_isConnected) return;
            _isConnected = false;

            Console.WriteLine($"[퇴장] {Nickname} (ID:{PlayerId})");

            try
            {
                _socket.Shutdown(SocketShutdown.Both);
                _socket.Close();
            }
            catch { }

            AnimalFighterServer.Instance.RemoveSession(PlayerId);
            if (DbPlayerId != 0)
                AnimalFighterServer.Instance.ReleaseAccount(DbPlayerId, PlayerId);

            AnimalFighterServer.Instance.Broadcast(new NoticePacket
            {
                Type = PacketType.PLAYER_OUT,
                Message = $"{Nickname}님이 나갔습니다."
            });
        }
    }
}
