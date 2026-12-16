using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace BattleArena
{
    public class RemotePlayer
    {
        public int    PlayerId;
        public string Nickname;
        public int    X;
        public int    Y;
        public int Hp;
        public int PowerTenths;   // [아이템] 공격력 2배 남은 시간 (0.1초 단위)
        public int Status = 1;    // [배틀로얄] 1 생존 · 0 탈락 · 2 다음 판 대기
        public int Kills;         // [배틀로얄] 이번 판 킬 수
    }

    public class RemoteItem
    {
        public int ItemId;
        public int X;
        public int Y;
        public int Type;
    }

    public class UdpNetworkClient
    {
        private const string SERVER_IP   = "127.0.0.1";
        private const int    SERVER_PORT = 7778;

        private Socket _socket;
        private IPEndPoint _serverEndPoint;
        private bool _isRunning;

        private int _playerId;
        private int _seq;

        private readonly ConcurrentQueue<string> _stateQueue = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> _itemQueue  = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> _bulletQueue = new ConcurrentQueue<string>();

        public bool IsRunning => _isRunning;

        public void Start(int playerId)
        {
            _playerId = playerId;

            try
            {
                _socket = new Socket(AddressFamily.InterNetwork,
                                     SocketType.Dgram,
                                     ProtocolType.Udp);

                _socket.Bind(new IPEndPoint(IPAddress.Any, 0));

                IgnoreServerDownError();

                _serverEndPoint = new IPEndPoint(IPAddress.Parse(SERVER_IP), SERVER_PORT);
                _isRunning = true;

                _ = ReceiveLoopAsync();

                Debug.Log($"[UDP] 시작 (PlayerId {playerId})");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UDP] 시작 실패 : {ex.Message}");
                _isRunning = false;
            }
        }

        private void IgnoreServerDownError()
        {
            if (_socket == null) return;

            try
            {
                const int SIO_UDP_CONNRESET = -1744830452;
                _socket.IOControl((IOControlCode)SIO_UDP_CONNRESET,
                                  new byte[] { 0, 0, 0, 0 }, null);
            }
            catch
            {
            }
        }

        public int SendDirection(int dx, int dy)
        {
            if (!_isRunning || _socket == null) return 0;

            _seq++;

            SendRawAsync($"MOVE|{_playerId}|{_seq}|{dx}|{dy}");

            return _seq;
        }

        public void SendFire(int dx, int dy)
        {
            if (!_isRunning || _socket == null) return;

            _seq++;
            SendRawAsync($"FIRE|{_playerId}|{_seq}|{dx}|{dy}");
        }

        private async void SendRawAsync(string msg)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(msg);

                await _socket.SendToAsync(new ArraySegment<byte>(data),
                                          SocketFlags.None, _serverEndPoint);
            }
            catch
            {
            }
        }

        private async Task ReceiveLoopAsync()
        {
            byte[] buffer = new byte[4096];
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);

            while (_isRunning)
            {
                try
                {
                    var result = await _socket.ReceiveFromAsync(
                        new ArraySegment<byte>(buffer), SocketFlags.None, from);

                    string msg = Encoding.UTF8.GetString(buffer, 0, result.ReceivedBytes);

                    if (msg.StartsWith("STATE"))      _stateQueue.Enqueue(msg);
                    else if (msg.StartsWith("ITEMS")) _itemQueue.Enqueue(msg);
                    else if (msg.StartsWith("BULLETS")) _bulletQueue.Enqueue(msg);
                }
                catch (SocketException se)
                    when (se.SocketErrorCode == SocketError.ConnectionReset)
                {
                    continue;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[UDP] 수신 중단 : {ex.Message}");
                    break;
                }
            }
        }


        public bool TryGetLatestState(out List<RemotePlayer> players, out int ackSeq)
        {
            players = null;
            ackSeq  = 0;

            string latest = null;
            while (_stateQueue.TryDequeue(out string msg)) latest = msg;

            if (latest == null) return false;

            string[] head = latest.Split('|');
            if (head.Length >= 2) int.TryParse(head[1], out ackSeq);

            players = new List<RemotePlayer>();

            foreach (string[] f in Rows(latest, 2))
            {
                if (f.Length < 4) continue;
                if (!int.TryParse(f[0], out int id)) continue;
                if (!int.TryParse(f[2], out int x))  continue;
                if (!int.TryParse(f[3], out int y))  continue;

                int hp = 100;
                if (f.Length >= 5 && int.TryParse(f[4], out int value)) hp = value;

                int power = 0;
                if (f.Length >= 6) int.TryParse(f[5], out power);

                int status = hp > 0 ? 1 : 0;   // 예전 서버면 HP로 판단
                if (f.Length >= 7) int.TryParse(f[6], out status);
                int kills = 0;
                if (f.Length >= 8) int.TryParse(f[7], out kills);

                players.Add(new RemotePlayer
                {
                    PlayerId = id,
                    Nickname = f[1],
                    X = x,
                    Y = y,
                    Hp = hp,
                    PowerTenths = power,
                    Status = status,
                    Kills = kills,
                });
            }

            return true;
        }

        public bool TryGetLatestBullets(out List<RemoteItem> bullets)
        {
            bullets = new List<RemoteItem>();

            string latest = null;
            while (_bulletQueue.TryDequeue(out string msg))
                latest = msg;

            if (latest == null) return false;

            foreach (string[] f in Rows(latest))
            {
                if (f.Length < 3) continue;
                if (!int.TryParse(f[0], out int id)) continue;
                if (!int.TryParse(f[1], out int x)) continue;
                if (!int.TryParse(f[2], out int y)) continue;

                bullets.Add(new RemoteItem
                {
                    ItemId = id,
                    X = x,
                    Y = y
                });
            }

            return true;
        }

        public bool TryGetLatestItems(out List<RemoteItem> items)
        {
            items = null;

            string latest = null;
            while (_itemQueue.TryDequeue(out string msg)) latest = msg;

            if (latest == null) return false;

            items = new List<RemoteItem>();

            foreach (string[] f in Rows(latest))
            {
                if (f.Length < 3) continue;
                if (!int.TryParse(f[0], out int id)) continue;
                if (!int.TryParse(f[1], out int x))  continue;
                if (!int.TryParse(f[2], out int y))  continue;

                int type = 0;
                if (f.Length >= 4) int.TryParse(f[3], out type);

                items.Add(new RemoteItem { ItemId = id, X = x, Y = y, Type = type });
            }

            return true;
        }

        private static IEnumerable<string[]> Rows(string packet, int skip = 1)
        {
            string[] parts = packet.Split('|');
            for (int i = skip; i < parts.Length; i++)
                yield return parts[i].Split(',');
        }

        public void Stop()
        {
            _isRunning = false;

            try { _socket?.Close(); } catch { }
            _socket = null;

            Debug.Log("[UDP] 종료");
        }
    }
}
