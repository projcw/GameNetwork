using UnityEngine;

namespace BattleArena
{
    public static class GameConfig
    {
        public const int MAP_WIDTH  = 20;
        public const int MAP_HEIGHT = 12;

        public const float ROUND_TIME     = 60f;
        public const int   MAX_PLAYERS    = 4;
        public const int   ITEM_MAX_COUNT = 8;
        public const float ITEM_SPAWN_SEC = 1.5f;

        public const float MOVE_COOLDOWN = 0.132f;

        public const int SCORE_COIN = 1;
        public const int SCORE_GEM  = 5;

        public static readonly Color[] PlayerColors = {
            new Color(0.85f, 0.65f, 0.40f),
            new Color(0.90f, 0.90f, 0.85f),
            new Color(0.95f, 0.55f, 0.20f),
            new Color(0.55f, 0.55f, 0.60f)
        };

        public static readonly Color ColorBackground = new Color(0.08f, 0.15f, 0.10f);
        public static readonly Color ColorGrid = new Color(0.20f, 0.30f, 0.18f);
        public static readonly Color ColorCoin       = new Color(0.98f, 0.91f, 0.58f);
        public static readonly Color ColorGem        = new Color(0.55f, 0.85f, 0.98f);

        // ── 디자인 개선 (기말) ──────────────────────────
        // 서버에 캐릭터/맵 정보가 없어서 서버가 준 번호로 정한다
        // PlayerId, RoundNo 는 모든 클라가 똑같이 받으니까 다 같은 화면이 나옴
        public static readonly string[] AnimalKeys  = { "rabbit", "fox", "bear", "cat" };
        public static readonly string[] AnimalNames = { "토끼", "여우", "곰", "고양이" };
        public static readonly string[] AnimalRoles = { "민첩형 검사", "원거리 사격수", "중장갑 탱커", "암살자" };
        public static readonly Color[]  AnimalColors = {
            new Color(0.35f, 0.60f, 1.00f),
            new Color(1.00f, 0.55f, 0.20f),
            new Color(0.70f, 0.48f, 0.30f),
            new Color(0.65f, 0.40f, 0.95f)
        };

        public static readonly string[] MapKeys  = { "map01_ruins", "map02_forest", "map03_lab" };
        public static readonly string[] MapNames = { "MAP 01 · 붕괴하는 유적", "MAP 02 · 폭풍의 숲", "MAP 03 · 기계 병기 연구소" };
        public static readonly Color[]  MapBgColors = {
            new Color(0.07f, 0.06f, 0.15f),
            new Color(0.16f, 0.36f, 0.20f),
            new Color(0.13f, 0.14f, 0.17f)
        };

        public static int AnimalOf(int playerId)
        {
            if (playerId <= 0) return 0;
            return (playerId - 1) % AnimalKeys.Length;
        }

        public static int MapOf(int roundNo)
        {
            if (roundNo <= 0) return 0;
            return (roundNo - 1) % MapKeys.Length;
        }

        public static bool IsInside(int x, int y)
        {
            return x >= 0 && x < MAP_WIDTH && y >= 0 && y < MAP_HEIGHT;
        }
    }
}
