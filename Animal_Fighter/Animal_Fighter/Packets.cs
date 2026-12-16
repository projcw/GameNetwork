
namespace Animal_Fighter
{
    public static class PacketType
    {
        public const int LOGIN = 1;
        public const int CHAT = 2;

        public const int WELCOME = 11;
        public const int CHAT_ECHO = 12;
        public const int PLAYER_IN = 20;
        public const int PLAYER_OUT = 21;

        public const int TAKEN = 30;   // 누가 어떤 아이템을 먹었다
        public const int SCORE = 31;   // 전체 점수판

        public const int ROUND_START = 40;   // 판 시작 — 남은 시간
        public const int ROUND_END = 41;   // 판 끝   — 최종 순위
    }

    public static class UdpPacket
    {
        public const string MOVE = "MOVE";
        public const string STATE = "STATE";
        public const string ITEMS = "ITEMS";
    }

    public class LoginPacket
    {
        public int Type { get; set; } = PacketType.LOGIN;
        public string Nickname { get; set; } = "";
    }

    public class ChatPacket
    {
        public int Type { get; set; } = PacketType.CHAT;
        public string Message { get; set; } = "";
    }

    public class WelcomePacket
    {
        public int Type { get; set; } = PacketType.WELCOME;
        public int PlayerId { get; set; }
        public string Message { get; set; } = "";

        public string Nickname { get; set; } = "";
        public int BestScore { get; set; }
    }

    public class ChatEchoPacket
    {
        public int Type { get; set; } = PacketType.CHAT_ECHO;
        public string Nickname { get; set; } = "";
        public string Message { get; set; } = "";
    }

    public class NoticePacket
    {
        public int Type { get; set; }
        public string Message { get; set; } = "";
    }


    public class TakenPacket
    {
        public int Type { get; set; } = PacketType.TAKEN;
        public int ItemId { get; set; }
        public int PlayerId { get; set; }
        public string Nickname { get; set; } = "";

        public int ItemType { get; set; }   // 0 코인, 1 보석
        public int Points { get; set; }   // 1 또는 5

        public int Heal { get; set; }      // 코인 : 실제로 회복된 HP (최대 20)
        public int PowerSec { get; set; }  // 보석 : 공격력 2배 지속 시간(초)
    }

    public class ScorePacket
    {
        public int Type { get; set; } = PacketType.SCORE;
        public string Board { get; set; } = "";
    }


    public class RoundStartPacket
    {
        public int Type { get; set; } = PacketType.ROUND_START;
        public int RoundNo { get; set; }
        public int Seconds { get; set; }
    }

    public class RoundEndPacket
    {
        public int Type { get; set; } = PacketType.ROUND_END;
        public int RoundNo { get; set; }
        public string Board { get; set; } = "";
        public int NextInSec { get; set; }
    }
}
