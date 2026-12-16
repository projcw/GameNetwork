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

        public static bool IsInside(int x, int y)
        {
            return x >= 0 && x < MAP_WIDTH && y >= 0 && y < MAP_HEIGHT;
        }
    }
}
