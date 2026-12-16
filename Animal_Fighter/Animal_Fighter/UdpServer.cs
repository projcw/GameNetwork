using Animal_Fighter;
using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Animal_Fighter
{
    public struct InputCommand
    {
        public int PlayerId;
        public int Seq;
        public int Dx;
        public int Dy;
        public bool IsFire;
        public EndPoint From;      // 실제로 패킷이 날아온 주소
    }

    public class UdpServer
    {
        public const int UDP_PORT = 7778;

        private Socket _socket = null!;

        public readonly ConcurrentQueue<InputCommand> Inputs = new ConcurrentQueue<InputCommand>();

        public Task StartAsync()
        {
            _socket = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Dgram,
                ProtocolType.Udp);

            _socket.Bind(new IPEndPoint(IPAddress.Any, UDP_PORT));

            try
            {
                _socket.IOControl((IOControlCode)(-1744830452),
                                  new byte[] { 0, 0, 0, 0 }, null);
            }
            catch { }

            Console.WriteLine($"[UDP] 포트 {UDP_PORT}번에서 조작을 기다립니다");

            _ = ReceiveLoopAsync();
            return Task.CompletedTask;
        }

        private async Task ReceiveLoopAsync()
        {
            byte[] buffer = new byte[1024];
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);

            while (true)
            {
                try
                {
                    var r = await _socket.ReceiveFromAsync(
                        new ArraySegment<byte>(buffer), SocketFlags.None, from);

                    string msg = Encoding.UTF8.GetString(buffer, 0, r.ReceivedBytes);

                    Enqueue(msg, r.RemoteEndPoint);
                }
                catch (SocketException se)
                    when (se.SocketErrorCode == SocketError.ConnectionReset)
                {
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[UDP 수신 에러] {ex.Message}");
                    await Task.Delay(100);
                }
            }
        }

        private void Enqueue(string msg, EndPoint from)
        {
            string[] parts = msg.Split('|');
            if (parts.Length < 5) return;
            if (parts[0] != UdpPacket.MOVE && parts[0] != "FIRE") return;

            if (!int.TryParse(parts[1], out int playerId)) return;
            if (!int.TryParse(parts[2], out int seq)) return;
            if (!int.TryParse(parts[3], out int dx)) return;
            if (!int.TryParse(parts[4], out int dy)) return;

            Inputs.Enqueue(new InputCommand
            {
                PlayerId = playerId,
                Seq = seq,
                Dx = dx,
                Dy = dy,
                From = from,
                IsFire = parts[0] == "FIRE",
            });
        }

        public async Task SendToAsync(EndPoint to, string msg)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(msg);
                await _socket.SendToAsync(new ArraySegment<byte>(data), SocketFlags.None, to);
            }
            catch
            {
            }
        }
    }
}
