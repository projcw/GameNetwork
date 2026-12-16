using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BattleArena
{
    public class GameManager : MonoBehaviour
    {
        private PlayerState _localPlayer;
        private string _scoreBoard = "";

        private float _remainTime;
        private bool  _isPlaying;

        private float _moveTimer;


        private GameObject _playerObject;
        private PlayerView _myView;
        private Dictionary<int, GameObject> _itemObjects = new Dictionary<int, GameObject>();
        private Dictionary<int, int> _itemTypes = new Dictionary<int, int>();
        private Dictionary<int, GameObject> _bulletObjects = new Dictionary<int, GameObject>();
        private Dictionary<int, Vector3> _bulletTargets = new Dictionary<int, Vector3>();
        private Transform _boardRoot;

        private Text _scoreText;
        private Text _timeText;
        private Text _statusText;
        private Text _predictText;
        private Text _resultText;
        private Text _resultHint;
        private GameObject _resultPanel;

        private int   _roundNo;
        private float _nextRoundIn;

        private NetworkClient _network;
        private string _nickname = "Player";
        private Text _chatLogText;
        private System.Collections.Generic.List<string> _chatLines
            = new System.Collections.Generic.List<string>();

        private UdpNetworkClient _udp;
        private int _myPlayerId = 0;


        private struct PendingInput
        {
            public int Seq;
            public int Dx;
            public int Dy;
        }

        private readonly List<PendingInput> _pendingInputs = new List<PendingInput>();

        private bool _predictOn = true;

        private int _corrections;

        private int _lastAck;

        private Dictionary<int, PlayerView> _remoteObjects = new Dictionary<int, PlayerView>();


        private GameObject _loginPanel;
        private InputField _nicknameInput;
        private Button _loginButton;
        private Text _loginMessage;
        private bool _connecting;
        private float _loginDeadline;

        // ── 기말 디자인 추가 필드 ──
        private SpriteRenderer _mapRenderer;
        private int _mapIndex = -1;
        private Text _mapText;
        private Text _roundText;
        private Image _hpFill;
        private Text _hpText;
        private Image _hpPortrait;
        private Text _hpName;
        private Text _boardText;
        private Text _toastText;
        private float _toastTimer;
        private int _myHp = 100;
        private GameObject _powerPanel;   // [아이템] 보석 강화 표시
        private Text _powerText;

        private GameObject _waitPanel;
        private Text _waitCount;
        private Image[] _waitIcons = new Image[4];
        private Text[] _waitNames = new Text[4];
        private Image[] _waitRows = new Image[4];

        private Image[] _resRows = new Image[4];
        private Image[] _resIcons = new Image[4];
        private Text[] _resTexts = new Text[4];
        private Text[] _resScores = new Text[4];
        private Text[] _resRank = new Text[4];
        private Text[] _resKills = new Text[4];
        private Text[] _resReward = new Text[4];

        // [배틀로얄] 내 상태 (1 생존 · 0 탈락 · 2 다음 판 대기) — 서버 STATE 기준
        private int _myStatus = 1;
        private Text _bannerText;

        // STATE 로 받은 접속자 (id → 닉네임). 대기실/결과화면 그림에 사용
        private Dictionary<int, string> _names = new Dictionary<int, string>();
        private bool _seenMeInState;
        private float _helloTimer;

        private void Start()
        {
            SetupCamera();
            BuildBoard();
            BuildUI();
            StartGame();

            BuildLoginUI();
        }

        private void BuildLoginUI()
        {
            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<StandaloneInputModule>();
            }

            Canvas canvas = UIBuilder.CreateCanvas("LoginCanvas");
            canvas.sortingOrder = 100;
            _loginPanel = canvas.gameObject;
            Vector2 center = new Vector2(0.5f, 0.5f);

            // 배경 (숲 그림만). 화면 비율 달라도 꽉 차게 envelope
            // 캐릭터는 배경에 그려 넣지 않고 아래에 따로 놓음 (비율 바뀌면 잘리던 문제)
            Image bg = UIBuilder.CreatePanel(canvas.transform, "LoginBackground",
                new Color(0.06f, 0.13f, 0.10f), Vector2.zero, Vector2.one,
                center, Vector2.zero, Vector2.zero);
            Transform root = bg.transform;
            Image art = UIBuilder.CreateImage(root, "TitleArt", SpriteFactory.Load("title_bg"), Color.white,
                center, center, center, Vector2.zero, new Vector2(1920, 1080));
            AspectRatioFitter fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1920f / 1080f;

            UIBuilder.CreateImage(root, "Logo", SpriteFactory.Load("logo"), Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -24), new Vector2(760, 216));

            // 로그인 박스 (로고 밑, 캐릭터 위 — 서로 안 겹치게 자리 나눔)
            Image box = UIBuilder.CreateImage(root, "LoginBox", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.95f),
                center, center, center, new Vector2(0, 40), new Vector2(560, 320), true);
            box.raycastTarget = true;

            Text sub = UIBuilder.CreateText(box.transform, "Subtitle", "귀여운 동물들의 60초 배틀로얄", 26, new Color(1f, 0.9f, 0.6f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), center, new Vector2(0, -42), new Vector2(500, 40), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(sub, new Color(0, 0, 0, 0.6f));

            Image input = UIBuilder.CreateImage(box.transform, "NicknameInput", SpriteFactory.LoadUI("ui_round"), Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), center, new Vector2(0, -110), new Vector2(440, 64), true);
            input.raycastTarget = true;
            Text value = UIBuilder.CreateText(input.transform, "Value", "", 28, new Color(0.15f, 0.12f, 0.15f),
                Vector2.zero, Vector2.one, center, Vector2.zero, new Vector2(-36, -8), TextAnchor.MiddleLeft);
            value.horizontalOverflow = HorizontalWrapMode.Wrap;
            value.raycastTarget = false;
            Text placeholder = UIBuilder.CreateText(input.transform, "Placeholder", "닉네임을 입력하세요", 26,
                new Color(0.5f, 0.5f, 0.55f), Vector2.zero, Vector2.one, center, Vector2.zero,
                new Vector2(-36, -8), TextAnchor.MiddleLeft);
            placeholder.raycastTarget = false;
            _nicknameInput = input.gameObject.AddComponent<InputField>();
            _nicknameInput.targetGraphic = input;
            _nicknameInput.textComponent = value;
            _nicknameInput.placeholder = placeholder;
            _nicknameInput.characterLimit = 20;
            _nicknameInput.lineType = InputField.LineType.SingleLine;

            _loginButton = UIBuilder.CreateButton(box.transform, "StartButton", "게임 시작", "ui_button",
                new Vector2(0.5f, 1), new Vector2(-112, -200), new Vector2(216, 72), 30, BeginLogin);
            UIBuilder.CreateButton(box.transform, "ExitButton", "게임 종료", "ui_button_gray",
                new Vector2(0.5f, 1), new Vector2(112, -200), new Vector2(216, 72), 30, QuitGame);

            _loginMessage = UIBuilder.CreateText(box.transform, "LoginMessage", "", 22,
                new Color(1f, 0.6f, 0.5f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), center,
                new Vector2(0, 32), new Vector2(540, 40), TextAnchor.MiddleCenter);
            UIBuilder.AddOutline(_loginMessage, new Color(0, 0, 0, 0.7f));

            // 캐릭터 소개 (화면 아래 : 그림 + 이름표)
            float[] xs = { -600, -200, 200, 600 };
            for (int i = 0; i < 4; i++)
            {
                UIBuilder.CreateImage(root, "Animal" + i, SpriteFactory.Load(GameConfig.AnimalKeys[i] + "_idle0"), Color.white,
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(xs[i], 92), new Vector2(220, 220));
                Image tag = UIBuilder.CreateImage(root, "Tag" + i, SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.9f),
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), center, new Vector2(xs[i], 60), new Vector2(280, 62), true);
                Text t = UIBuilder.CreateText(tag.transform, "Text",
                    GameConfig.AnimalNames[i] + "  <size=20>" + GameConfig.AnimalRoles[i] + "</size>", 28, GameConfig.AnimalColors[i],
                    Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Bold);
                t.supportRichText = true;
            }
            Text note = UIBuilder.CreateText(root, "AnimalNote",
                "캐릭터는 서버가 정한 플레이어 번호 순서로 배정됩니다  (직접 선택은 서버 업데이트 예정)",
                20, new Color(1, 1, 1, 0.9f), center, center, center,
                new Vector2(0, -150), new Vector2(1200, 30), TextAnchor.MiddleCenter);
            UIBuilder.AddOutline(note, new Color(0, 0, 0, 0.8f));
        }

        private void BeginLogin()
        {
            if (_connecting) return;
            string nick = _nicknameInput.text.Trim();
            if (nick.Length == 0 || nick.IndexOfAny(new[] { ',', '|', '\r', '\n' }) >= 0)
            {
                _loginMessage.text = "닉네임을 입력하세요. 쉼표와 | 문자는 사용할 수 없습니다.";
                return;
            }
            _nickname = nick;
            ConnectToServer();
        }

        private async void ConnectToServer()
        {
            if (_connecting) return;
            _connecting = true;
            _loginPanel.SetActive(true);
            _loginButton.interactable = false;
            _nicknameInput.interactable = false;
            _loginMessage.text = "서버 접속 중...";
            _loginDeadline = Time.realtimeSinceStartup + 10f;
            _network?.Disconnect();
            _udp?.Stop();
            _udp = null;
            _myPlayerId = 0;
            _isPlaying = false;
            _nextRoundIn = 0f;
            _names.Clear();
            _seenMeInState = false;
            RemoveDisappeared(new HashSet<int>());
            foreach (var bullet in _bulletObjects.Values) Destroy(bullet);
            _bulletObjects.Clear();
            _bulletTargets.Clear();
            StartGame();
            var connection = new NetworkClient();
            _network = connection;
            bool ok = await connection.ConnectAsync(_nickname);
            if (this == null || _network != connection)
            {
                connection.Disconnect();
                return;
            }
            if (!ok) LoginFailed("서버에 접속하지 못했습니다. 서버를 확인하세요.");
        }

        private void LoginFailed(string message)
        {
            _network?.Disconnect();
            _network = null;
            _connecting = false;
            _loginButton.interactable = true;
            _nicknameInput.interactable = true;
            _loginMessage.text = message;
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void UpdatePredictText()
        {
            if (_predictText == null) return;

            if (_predictOn)
            {
                _predictText.text =
                    $"[네트워크] 예측 ON · 확인 안 됨 {_pendingInputs.Count} · " +
                    $"보정 {_corrections}회 · 서버 확인 번호 {_lastAck}   (P 전환)";
                _predictText.color = new Color(0.55f, 0.85f, 0.98f, 0.9f);
            }
            else
            {
                _predictText.text = "[네트워크] 예측 OFF · 서버 답을 기다립니다 (조작이 무거워짐)   (P 전환)";
                _predictText.color = new Color(0.98f, 0.62f, 0.14f, 0.9f);
            }
        }

        private void SetStatus(string text, Color color)
        {
            if (_statusText == null) return;
            _statusText.text  = text;
            _statusText.color = color;
        }

        private void AddChat(string line)
        {
            _chatLines.Add(line);
            if (_chatLines.Count > 5) _chatLines.RemoveAt(0);

            if (_chatLogText != null)
                _chatLogText.text = string.Join("\n", _chatLines);
        }

        private void ShowToast(string msg, Color color)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            _toastText.color = color;
            _toastTimer = 1.5f;
        }

        private void SetupCamera()
        {
            Camera cam = Camera.main;

            if (cam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                cam = camObj.AddComponent<Camera>();
            }

            cam.orthographic     = true;
            // 위 HUD, 아래 HP창 자리 남기려고 조금 더 넓게 (경기장 크기는 그대로)
            cam.orthographicSize = GameConfig.MAP_HEIGHT * 0.5f + 2.6f;
            cam.transform.position = new Vector3(0, 0.15f, -10);
            cam.backgroundColor  = GameConfig.ColorBackground;
            cam.clearFlags       = CameraClearFlags.SolidColor;
        }

        private void BuildBoard()
        {
            GameObject root = new GameObject("Board");
            _boardRoot = root.transform;

            // 맵 그림 1장 (20x12칸 + 바깥 5칸 여백, 한 칸 64px)
            // 칸 중심이 PlayerState.GridToWorld 와 딱 맞게 가운데 정렬
            GameObject map = new GameObject("Map");
            map.transform.SetParent(_boardRoot, false);
            map.transform.position = Vector3.zero;
            _mapRenderer = map.AddComponent<SpriteRenderer>();
            _mapRenderer.sortingOrder = -10;

            SetMap(0);
        }

        private void SetMap(int index)
        {
            if (index == _mapIndex) return;
            _mapIndex = index;
            _mapRenderer.sprite = SpriteFactory.Load(GameConfig.MapKeys[index], 64f);
            if (Camera.main != null) Camera.main.backgroundColor = GameConfig.MapBgColors[index];
            if (_mapText != null) _mapText.text = GameConfig.MapNames[index];
        }

        private void BuildUI()
        {
            Canvas canvas = UIBuilder.CreateCanvas("GameCanvas");
            Transform root = canvas.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);
            Vector2 tl = new Vector2(0, 1), tr = new Vector2(1, 1), bl = new Vector2(0, 0), br = new Vector2(1, 0);
            Color outline = new Color(0, 0, 0, 0.75f);

            // ── 위쪽 바 ──
            UIBuilder.CreateImage(root, "TopBar", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.92f),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                new Vector2(0, 10), new Vector2(-20, 110), true);

            UIBuilder.CreateImage(root, "KillIcon", SpriteFactory.Load("fx_hit"), Color.white,
                tl, tl, c, new Vector2(70, -48), new Vector2(64, 64));
            UIBuilder.CreateText(root, "ScoreLabel", "처치 (킬)", 20, new Color(1f, 0.9f, 0.6f),
                tl, tl, new Vector2(0, 0.5f), new Vector2(112, -30), new Vector2(200, 30), TextAnchor.MiddleLeft, FontStyle.Bold);
            _scoreText = UIBuilder.CreateText(root, "ScoreText", "0",
                44, new Color(1f, 0.88f, 0.35f),
                tl, tl, new Vector2(0, 0.5f),
                new Vector2(110, -64), new Vector2(300, 50),
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UIBuilder.AddOutline(_scoreText, outline, 3);

            Image timeBox = UIBuilder.CreateImage(root, "TimeBox", SpriteFactory.LoadUI("ui_button_gray"), new Color(0.55f, 0.6f, 0.85f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(220, 92), true);
            _timeText = UIBuilder.CreateText(timeBox.transform, "TimeText", "60",
                54, Color.white,
                Vector2.zero, Vector2.one, c,
                new Vector2(0, 6), Vector2.zero,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(_timeText, outline, 3);
            _roundText = UIBuilder.CreateText(timeBox.transform, "RoundText", "대기 중", 18, new Color(1, 1, 1, 0.85f),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), c, new Vector2(0, 12), new Vector2(200, 24), TextAnchor.MiddleCenter, FontStyle.Bold);

            _mapText = UIBuilder.CreateText(root, "MapText", GameConfig.MapNames[0], 28, Color.white,
                tr, tr, new Vector2(1, 0.5f), new Vector2(-40, -34), new Vector2(600, 36), TextAnchor.MiddleRight, FontStyle.Bold);
            UIBuilder.AddOutline(_mapText, outline);

            _statusText = UIBuilder.CreateText(root, "StatusText",
                "● 서버 접속 중...",
                22, new Color(0.98f, 0.45f, 0.45f),
                tr, tr, new Vector2(1, 0.5f),
                new Vector2(-40, -70), new Vector2(600, 30),
                TextAnchor.MiddleRight);
            UIBuilder.AddOutline(_statusText, outline);

            // 네트워크 디버그 (예측) — 오른쪽 아래 조작 안내 바로 위, 작게 (로그랑 안 겹치게)
            _predictText = UIBuilder.CreateText(root, "PredictText",
                "예측 ON",
                18, new Color(0.55f, 0.85f, 0.98f),
                br, br, new Vector2(1, 0.5f),
                new Vector2(-30, 98), new Vector2(900, 26),
                TextAnchor.MiddleRight);
            UIBuilder.AddOutline(_predictText, outline, 1.5f);

            // ── 오른쪽 점수판 ──
            Image boardPanel = UIBuilder.CreateImage(root, "BoardPanel", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.85f),
                tr, tr, new Vector2(1, 1), new Vector2(-16, -112), new Vector2(316, 230), true);
            UIBuilder.CreateText(boardPanel.transform, "BoardTitle", "참가자", 24, new Color(1f, 0.85f, 0.4f),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(-40, 30), TextAnchor.MiddleLeft, FontStyle.Bold);
            _boardText = UIBuilder.CreateText(boardPanel.transform, "BoardText", "", 21, Color.white,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(-40, 160), TextAnchor.UpperLeft);
            _boardText.lineSpacing = 1.2f;
            _boardText.supportRichText = true;

            // ── 왼쪽 아래 : 내 HP 창 ──
            Image hpPanel = UIBuilder.CreateImage(root, "HpPanel", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.92f),
                bl, bl, new Vector2(0, 0), new Vector2(20, 20), new Vector2(480, 130), true);
            Image frame = UIBuilder.CreateImage(hpPanel.transform, "PortraitFrame", SpriteFactory.LoadUI("ui_button_gray"), new Color(0.75f, 0.8f, 1f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(104, 104), true);
            _hpPortrait = UIBuilder.CreateImage(frame.transform, "Portrait", SpriteFactory.Load("rabbit_idle0"), Color.white,
                c, c, c, new Vector2(0, 4), new Vector2(100, 100));
            _hpName = UIBuilder.CreateText(hpPanel.transform, "HpName", "", 26, Color.white,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(132, -16), new Vector2(330, 34), TextAnchor.MiddleLeft, FontStyle.Bold);
            UIBuilder.AddOutline(_hpName, outline);
            Image hpBack = UIBuilder.CreateImage(hpPanel.transform, "HpBack", SpriteFactory.LoadUI("ui_round"), new Color(0.12f, 0.1f, 0.15f),
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(132, 24), new Vector2(320, 40), true);
            _hpFill = UIBuilder.CreateImage(hpBack.transform, "HpFill", SpriteFactory.LoadUI("ui_round"), new Color(0.35f, 0.9f, 0.4f),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(312, -8), true);
            _hpText = UIBuilder.CreateText(hpBack.transform, "HpText", "HP 100 / 100", 22, Color.white,
                Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(_hpText, outline);

            // ── 로그 (HP 창 위, 예측 글자와 안 겹치게 따로 자리) ──
            Image logPanel = UIBuilder.CreateImage(root, "LogPanel", SpriteFactory.LoadUI("ui_round"), new Color(0, 0, 0, 0.35f),
                bl, bl, new Vector2(0, 0), new Vector2(16, 168), new Vector2(300, 200), true);
            _chatLogText = UIBuilder.CreateText(logPanel.transform, "ChatLog",
                "",
                18, new Color(0.88f, 0.92f, 1f),
                Vector2.zero, Vector2.one, c,
                Vector2.zero, new Vector2(-30, -20),
                TextAnchor.LowerLeft);
            _chatLogText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _chatLogText.verticalOverflow = VerticalWrapMode.Truncate;

            // ── 오른쪽 아래 : 조작 안내 ──
            Image help = UIBuilder.CreateImage(root, "HelpPanel", SpriteFactory.LoadUI("ui_round"), new Color(0, 0, 0, 0.45f),
                br, br, new Vector2(1, 0), new Vector2(-20, 20), new Vector2(700, 56), true);
            UIBuilder.CreateText(help.transform, "HelpText",
                "WASD/방향키 이동   SPACE 공격   R 재접속   ESC 종료",
                22, new Color(0.9f, 0.92f, 1f),
                Vector2.zero, Vector2.one, c,
                Vector2.zero, Vector2.zero,
                TextAnchor.MiddleCenter);

            // ── [아이템] 공격력 강화 표시 (HP 창 오른쪽) ──
            Image power = UIBuilder.CreateImage(root, "PowerPanel", SpriteFactory.LoadUI("ui_button"), new Color(1f, 0.75f, 0.6f),
                bl, bl, new Vector2(0, 0), new Vector2(512, 20), new Vector2(330, 64), true);
            _powerText = UIBuilder.CreateText(power.transform, "PowerText", "", 26, new Color(0.35f, 0.08f, 0.05f),
                Vector2.zero, Vector2.one, c, new Vector2(0, 2), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Bold);
            _powerPanel = power.gameObject;
            _powerPanel.SetActive(false);

            // ── 가운데 알림 (아이템 획득 등) ──
            // 탈락/대기 안내 (계속 떠 있음)
            _bannerText = UIBuilder.CreateText(root, "Banner", "", 34, new Color(1f, 0.55f, 0.5f),
                c, c, c, new Vector2(0, 220), new Vector2(1200, 50), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(_bannerText, new Color(0, 0, 0, 0.85f), 3);

            _toastText = UIBuilder.CreateText(root, "Toast", "", 40, Color.white,
                c, c, c, new Vector2(0, 300), new Vector2(1000, 60), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(_toastText, new Color(0, 0, 0, 0.85f), 3);

            BuildWaitPanel(root);
            BuildResultPanel(root);
        }

        private void BuildWaitPanel(Transform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            Image p = UIBuilder.CreateImage(root, "WaitPanel", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.96f),
                c, c, c, new Vector2(0, -10), new Vector2(760, 560), true);
            _waitPanel = p.gameObject;

            Text title = UIBuilder.CreateText(p.transform, "Title", "매칭 대기 중", 48, new Color(1f, 0.85f, 0.35f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(0, -56), new Vector2(700, 60), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(title, new Color(0, 0, 0, 0.8f), 3);
            _waitCount = UIBuilder.CreateText(p.transform, "Count", "0 / 4", 30, Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(0, -108), new Vector2(700, 40), TextAnchor.MiddleCenter, FontStyle.Bold);

            for (int i = 0; i < 4; i++)
            {
                _waitRows[i] = UIBuilder.CreateImage(p.transform, "Row" + i, SpriteFactory.LoadUI("ui_round"), new Color(1, 1, 1, 0.08f),
                    new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(0, -175 - i * 78), new Vector2(640, 68), true);
                _waitIcons[i] = UIBuilder.CreateImage(_waitRows[i].transform, "Icon", SpriteFactory.Load("rabbit_idle0"), Color.white,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), c, new Vector2(46, 4), new Vector2(76, 76));
                _waitNames[i] = UIBuilder.CreateText(_waitRows[i].transform, "Name", "", 28, Color.white,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(100, 0), new Vector2(520, 40), TextAnchor.MiddleLeft, FontStyle.Bold);
                _waitNames[i].supportRichText = true;
            }

            UIBuilder.CreateText(p.transform, "Hint", "2명 이상 모이면 서버가 자동으로 게임을 시작합니다 (최대 4명)", 22, new Color(0.8f, 0.85f, 1f),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), c, new Vector2(0, 40), new Vector2(700, 30), TextAnchor.MiddleCenter);

            _waitPanel.SetActive(false);
        }

        private void BuildResultPanel(Transform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            Vector2 left = new Vector2(0, 0.5f), right = new Vector2(1, 0.5f);
            Image panel = UIBuilder.CreateImage(root, "ResultPanel", SpriteFactory.LoadUI("ui_panel"), new Color(1, 1, 1, 0.97f),
                c, c, c, new Vector2(0, -10), new Vector2(1000, 640), true);
            _resultPanel = panel.gameObject;

            _resultText = UIBuilder.CreateText(_resultPanel.transform, "ResultText",
                "", 46, new Color(1f, 0.85f, 0.35f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), c,
                new Vector2(0, -52), new Vector2(940, 56),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.AddOutline(_resultText, new Color(0, 0, 0, 0.8f), 3);

            // 열 제목
            Color head = new Color(0.75f, 0.8f, 1f);
            UIBuilder.CreateText(_resultPanel.transform, "HeadRank", "순위", 20, head, new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(-400, -108), new Vector2(100, 26), TextAnchor.MiddleCenter);
            UIBuilder.CreateText(_resultPanel.transform, "HeadName", "플레이어", 20, head, new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(-150, -108), new Vector2(200, 26), TextAnchor.MiddleCenter);
            UIBuilder.CreateText(_resultPanel.transform, "HeadKill", "킬", 20, head, new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(70, -108), new Vector2(80, 26), TextAnchor.MiddleCenter);
            UIBuilder.CreateText(_resultPanel.transform, "HeadReward", "순위 보상 + 킬 보상", 20, head, new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(210, -108), new Vector2(220, 26), TextAnchor.MiddleCenter);
            UIBuilder.CreateText(_resultPanel.transform, "HeadTotal", "랭킹 점수", 20, head, new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(400, -108), new Vector2(120, 26), TextAnchor.MiddleCenter);

            for (int i = 0; i < 4; i++)
            {
                // 한 줄 : [순위] [캐릭터] [닉네임/생존] [킬] [보상 내역] [최종 점수]  — 칸을 나눠서 안 겹치게
                _resRows[i] = UIBuilder.CreateImage(_resultPanel.transform, "Rank" + i, SpriteFactory.LoadUI("ui_round"), new Color(1, 1, 1, 0.08f),
                    new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(0, -170 - i * 96), new Vector2(940, 86), true);
                Transform row = _resRows[i].transform;

                _resRank[i] = UIBuilder.CreateText(row, "RankNo", "", 34, Color.white,
                    left, left, c, new Vector2(70, 0), new Vector2(100, 50), TextAnchor.MiddleCenter, FontStyle.Bold);
                _resIcons[i] = UIBuilder.CreateImage(row, "Icon", SpriteFactory.Load("rabbit_idle0"), Color.white,
                    left, left, c, new Vector2(165, 4), new Vector2(84, 84));
                _resTexts[i] = UIBuilder.CreateText(row, "Name", "", 26, Color.white,
                    left, left, new Vector2(0, 0.5f), new Vector2(215, 0), new Vector2(250, 76), TextAnchor.MiddleLeft, FontStyle.Bold);
                _resTexts[i].supportRichText = true;
                _resTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _resKills[i] = UIBuilder.CreateText(row, "Kills", "", 30, Color.white,
                    left, left, c, new Vector2(540, 0), new Vector2(80, 50), TextAnchor.MiddleCenter, FontStyle.Bold);
                _resReward[i] = UIBuilder.CreateText(row, "Reward", "", 24, new Color(0.85f, 0.9f, 1f),
                    left, left, c, new Vector2(680, 0), new Vector2(200, 50), TextAnchor.MiddleCenter);
                _resScores[i] = UIBuilder.CreateText(row, "Score", "", 32, new Color(1f, 0.88f, 0.35f),
                    right, right, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(130, 50), TextAnchor.MiddleRight, FontStyle.Bold);
            }

            _resultHint = UIBuilder.CreateText(_resultPanel.transform, "ResultHint",
                "",
                28, new Color(0.8f, 0.85f, 1f),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), c,
                new Vector2(0, 40), new Vector2(940, 40),
                TextAnchor.MiddleCenter, FontStyle.Bold);

            _resultPanel.SetActive(false);
        }

        private void StartGame()
        {
            ClearItems();
            if (_playerObject != null) Destroy(_playerObject);

            _localPlayer = new PlayerState
            {
                PlayerId = 1,
                Nickname = "나",
                X = GameConfig.MAP_WIDTH  / 2,
                Y = GameConfig.MAP_HEIGHT / 2,
                Score = 0,
                IsLocal = true,
            };

            _myView = PlayerView.Create("LocalPlayer", GameConfig.AnimalOf(_myPlayerId), _nickname, true,
                _localPlayer.WorldPosition);
            _playerObject = _myView.gameObject;

            _remainTime     = 0f;
            _isPlaying      = false;
            _moveTimer      = 0f;
            _myHp = 100;

            ShowWaiting("서버가 판을 시작하기를 기다리는 중...");

            UpdateUI();
        }

        private void Update()
        {
            ProcessServerMessages();

            if (_loginPanel.activeSelf)
            {
                if (_connecting && Time.realtimeSinceStartup >= _loginDeadline)
                    LoginFailed("로그인 응답이 없습니다. 다시 시도하세요.");
                if (Input.GetKeyDown(KeyCode.Escape)) QuitGame();
                return;
            }

            SendHelloIfNeeded();
            ProcessRemotePositions();
            ProcessServerItems();
            ProcessServerBullets();
            AnimateItemsAndBullets();
            UpdateWaitPanel();
            UpdateToast();

            if (Input.GetKeyDown(KeyCode.Escape))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }

            if (Input.GetKeyDown(KeyCode.P))
            {
                _predictOn = !_predictOn;
                _corrections = 0;
                AddChat(_predictOn
                    ? "예측 ON — 키를 누르면 바로 움직입니다"
                    : "예측 OFF — 서버 답이 와야 움직입니다");
            }

            UpdatePredictText();

            if (Input.GetKeyDown(KeyCode.R))
            {
                ConnectToServer();
                return;
            }

            if (!_isPlaying && _nextRoundIn > 0f)
            {
                _nextRoundIn -= Time.deltaTime;
                if (_resultHint != null)
                    _resultHint.text = $"다음 경기 시작까지 {Mathf.CeilToInt(Mathf.Max(0f, _nextRoundIn))}초";
                if (_nextRoundIn <= 0f) _resultPanel.SetActive(false);   // 끝나면 대기 화면으로
            }

            if (!_isPlaying) return;

            HandleInput();
            UpdateTimer();
        }

        // 서버가 내 UDP 주소를 알아야 대기실 목록(STATE)에 내가 나온다.
        // 원래 있던 MOVE 패킷을 방향 0,0 으로 보내서 주소만 등록 (패킷 구조 변경 없음)
        private void SendHelloIfNeeded()
        {
            if (_udp == null || !_udp.IsRunning || _seenMeInState) return;
            _helloTimer -= Time.deltaTime;
            if (_helloTimer > 0f) return;
            _helloTimer = 1f;
            _udp.SendDirection(0, 0);
        }

        private void ProcessServerMessages()
        {
            if (_network == null) return;

            while (_network.TryGetMessage(out string json))
            {
                Debug.Log($"[수신] {json}");

                int type = JsonUtilityWrapper.GetInt(json, "Type");

                switch (type)
                {
                    case 11:
                    {
                        string msg = JsonUtilityWrapper.GetString(json, "Message");
                        AddChat(msg);

                        string serverNick = JsonUtilityWrapper.GetString(json, "Nickname");
                        if (!string.IsNullOrEmpty(serverNick)) _nickname = serverNick;

                        _myPlayerId = JsonUtilityWrapper.GetInt(json, "PlayerId");

                        if (_myPlayerId > 0)
                        {
                            _udp?.Stop();

                            _udp = new UdpNetworkClient();
                            _udp.Start(_myPlayerId);

                            _pendingInputs.Clear();
                            _corrections = 0;
                            _lastAck     = 0;
                            _seenMeInState = false;
                            _helloTimer = 0f;

                            int animal = GameConfig.AnimalOf(_myPlayerId);
                            _myView.SetAnimal(animal);
                            _myView.SetNickname(_nickname);
                            _hpPortrait.sprite = SpriteFactory.Load(GameConfig.AnimalKeys[animal] + "_idle0");
                            _hpName.text = $"{_nickname}  <size=20><color=#{ColorUtility.ToHtmlStringRGB(GameConfig.AnimalColors[animal])}>{GameConfig.AnimalNames[animal]} · {GameConfig.AnimalRoles[animal]}</color></size>";
                            _hpName.supportRichText = true;

                            AddChat("위치 동기화를 시작합니다.");
                            _connecting = false;
                            _loginButton.interactable = true;
                            _nicknameInput.interactable = true;
                            _loginPanel.SetActive(false);
                            SetStatus("● 서버 연결됨 · " + _nickname, new Color(0.35f, 0.9f, 0.5f));
                        }
                        break;
                    }

                    case 20:
                    case 21:
                    {
                        string msg = JsonUtilityWrapper.GetString(json, "Message");
                        AddChat(msg);
                        if (_connecting && type == 21)
                        {
                            LoginFailed(msg);
                            return;
                        }
                        break;
                    }

                    case 12:
                    {
                        string nick = JsonUtilityWrapper.GetString(json, "Nickname");
                        string msg  = JsonUtilityWrapper.GetString(json, "Message");
                        AddChat($"{nick} : {msg}");
                        break;
                    }


                    case 30:
                    {
                        string nick = JsonUtilityWrapper.GetString(json, "Nickname");
                        int who     = JsonUtilityWrapper.GetInt(json, "PlayerId");
                        int points  = JsonUtilityWrapper.GetInt(json, "Points");
                        int kind    = JsonUtilityWrapper.GetInt(json, "ItemType");
                        int heal    = JsonUtilityWrapper.GetInt(json, "Heal");      // 서버가 실제로 회복시킨 양
                        int powerSec = JsonUtilityWrapper.GetInt(json, "PowerSec");
                        bool isGem = kind == (int)ItemType.Gem;
                        string what = isGem ? "보석" : "코인";
                        // [배틀로얄] 아이템 점수 없음 → 효과만 안내

                        string effect = isGem
                            ? $"공격력 2배 ({powerSec}초)"
                            : (heal > 0 ? $"HP +{heal}" : "HP 이미 가득");

                        AddChat(who == _myPlayerId
                            ? $"{what} 획득! {effect}"
                            : $"{nick}님이 {what} 획득 · {effect}");
                        if (who == _myPlayerId)
                            ShowToast($"{what}  ·  {effect}", isGem ? new Color(0.5f, 0.85f, 1f) : new Color(0.5f, 1f, 0.55f));
                        break;
                    }


                    case 40:
                    {
                        _roundNo    = JsonUtilityWrapper.GetInt(json, "RoundNo");
                        _remainTime = JsonUtilityWrapper.GetInt(json, "Seconds");
                        _isPlaying  = true;
                        _nextRoundIn = 0f;

                        if (_localPlayer != null) _localPlayer.Score = 0;
                        _resultPanel.SetActive(false);
                        _waitPanel.SetActive(false);
                        if (_bannerText != null) _bannerText.text = "";

                        // 맵은 판 번호로 정함 → 모든 클라가 같은 맵
                        SetMap(GameConfig.MapOf(_roundNo));
                        if (_roundText != null) _roundText.text = $"ROUND {_roundNo}";

                        AddChat($"── {_roundNo}판 시작! ({Mathf.CeilToInt(_remainTime)}초) ──");
                        ShowToast($"ROUND {_roundNo}  START!", new Color(1f, 0.9f, 0.4f));
                        UpdateUI();
                        break;
                    }

                    case 41:
                    {
                        string board = JsonUtilityWrapper.GetString(json, "Board");
                        _nextRoundIn = JsonUtilityWrapper.GetInt(json, "NextInSec");
                        EndGame(JsonUtilityWrapper.GetInt(json, "RoundNo"), board);
                        break;
                    }

                    case 31:
                    {
                        _scoreBoard = JsonUtilityWrapper.GetString(json, "Board");
                        ApplyScoreBoard();
                        break;
                    }
                }
            }
        }


        private void ProcessRemotePositions()
        {
            if (_udp == null || !_udp.IsRunning) return;

            if (!_udp.TryGetLatestState(out List<RemotePlayer> players, out int ackSeq)) return;
            if (players == null) return;

            _lastAck = ackSeq;

            HashSet<int> alive = new HashSet<int>();
            _names.Clear();

            foreach (var p in players)
            {
                _names[p.PlayerId] = p.Nickname;

                if (p.PlayerId == _myPlayerId)
                {
                    _seenMeInState = true;
                    ReconcileLocal(p.X, p.Y, ackSeq);
                    _myView.SetHp(p.Hp);
                    _myView.SetPower(p.PowerTenths);
                    SetMyHp(p.Hp);
                    SetMyPower(p.PowerTenths);
                    SetMyStatus(p.Status, p.Kills);
                    _myView.SetStatus(p.Status);
                    continue;
                }

                alive.Add(p.PlayerId);

                Vector3 worldPos = PlayerState.GridToWorld(p.X, p.Y);

                if (!_remoteObjects.ContainsKey(p.PlayerId))
                {
                    CreateRemotePlayer(p, worldPos);
                    AddChat($"{p.Nickname}님이 보이기 시작했습니다.");
                }

                PlayerView v = _remoteObjects[p.PlayerId];
                v.Target = worldPos;
                v.SetNickname(p.Nickname);
                v.SetHp(p.Hp);
                v.SetPower(p.PowerTenths);
                v.SetStatus(p.Status);
            }

            RemoveDisappeared(alive);
            UpdatePlayerBoard(players);
        }

        // [배틀로얄] 오른쪽 참가자 목록 : 닉네임 · HP · 킬 · 생존 여부 (서버 STATE 그대로)
        private void UpdatePlayerBoard(List<RemotePlayer> players)
        {
            if (_boardText == null) return;
            players.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));

            var sb = new System.Text.StringBuilder();
            foreach (var p in players)
            {
                string col = ColorUtility.ToHtmlStringRGB(GameConfig.AnimalColors[GameConfig.AnimalOf(p.PlayerId)]);
                string name = p.PlayerId == _myPlayerId ? $"<color=#FFD84A>▶ {p.Nickname}</color>" : $"<color=#{col}>●</color> {p.Nickname}";
                string state;
                if (p.Status == 2) state = "<color=#9AA3C8>다음 판 대기</color>";
                else if (p.Status == 0 || p.Hp <= 0) state = $"<color=#FF8A7A>탈락</color> · {p.Kills}킬";
                else state = $"HP {p.Hp} · {p.Kills}킬";
                sb.Append($"{name}  <size=18>{state}</size>\n");
            }
            _boardText.text = sb.ToString();
        }

        private void SetMyStatus(int status, int kills)
        {
            if (_localPlayer != null && _localPlayer.Score != kills)
            {
                _localPlayer.Score = kills;   // [배틀로얄] Score 칸을 내 킬 수로 사용
                UpdateUI();
            }

            if (status == 0 && _myStatus == 1 && _isPlaying)
                ShowToast("탈락!", new Color(1f, 0.4f, 0.35f));
            _myStatus = status;

            if (_bannerText == null) return;
            if (!_isPlaying) _bannerText.text = "";
            else if (status == 0) _bannerText.text = "탈락했습니다 — 라운드가 끝날 때까지 관전합니다";
            else if (status == 2) _bannerText.text = "경기 진행 중 — 다음 판부터 참가합니다 (관전 중)";
            else _bannerText.text = "";
            if (status == 2 && _hpText != null) _hpText.text = "다음 판 대기 중";
        }

        private void SetMyHp(int hp)
        {
            if (hp < _myHp && hp >= 0 && Camera.main != null)
                StartCoroutine(Shake(0.15f, hp == 0 ? 0.25f : 0.12f));
            _myHp = hp;
            float r = Mathf.Clamp01(hp / 100f);
            if (_hpFill != null)
            {
                _hpFill.rectTransform.sizeDelta = new Vector2(312 * r, -8);
                _hpFill.enabled = hp > 0;
                _hpFill.color = r > 0.5f ? new Color(0.35f, 0.9f, 0.4f) : (r > 0.25f ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.3f, 0.25f));
            }
            if (_hpText != null) _hpText.text = hp > 0 ? $"HP {hp} / 100" : "탈락 — 다음 판을 기다리세요";
        }

        // 서버가 STATE 로 보내준 남은 시간 그대로 표시 (클라에서 따로 세지 않음)
        private void SetMyPower(int tenths)
        {
            if (_powerPanel == null) return;
            bool on = tenths > 0;
            if (_powerPanel.activeSelf != on) _powerPanel.SetActive(on);
            if (on) _powerText.text = $"공격력 2배   {tenths / 10f:0.0}초";
        }

        private System.Collections.IEnumerator Shake(float time, float power)
        {
            Transform cam = Camera.main.transform;
            Vector3 basePos = new Vector3(0, 0.15f, -10);
            float t = 0;
            while (t < time)
            {
                t += Time.deltaTime;
                cam.position = basePos + (Vector3)Random.insideUnitCircle * power;
                yield return null;
            }
            cam.position = basePos;
        }

        private void CreateRemotePlayer(RemotePlayer p, Vector3 pos)
        {
            PlayerView v = PlayerView.Create($"Remote_{p.PlayerId}", GameConfig.AnimalOf(p.PlayerId), p.Nickname, false, pos);
            _remoteObjects[p.PlayerId] = v;
        }

        private void RemoveDisappeared(HashSet<int> alive)
        {
            List<int> toRemove = new List<int>();

            foreach (var id in _remoteObjects.Keys)
                if (!alive.Contains(id)) toRemove.Add(id);

            foreach (int id in toRemove)
            {
                if (_remoteObjects.TryGetValue(id, out PlayerView v) && v != null)
                    Destroy(v.gameObject);

                _remoteObjects.Remove(id);
            }
        }

        private void OnApplicationQuit()
        {
            _network?.Disconnect();
            _udp?.Stop();
        }

        private void OnDestroy()
        {
            _network?.Disconnect();
            _udp?.Stop();
        }


        private int _fireDx = 1;
        private int _fireDy = 0;

        private void HandleInput()
        {
            // 탈락했거나 다음 판 대기 중이면 조작 안 보냄 (서버도 막지만 예측 이동이 튀지 않게)
            if (_myStatus != 1) return;

            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (_udp != null && _udp.IsRunning)
                {
                    _udp.SendFire(_fireDx, _fireDy);
                    if (_myHp > 0) _myView.PlayAttack();
                }
            }

            _moveTimer -= Time.deltaTime;
            if (_moveTimer > 0f) return;

            int dx = 0, dy = 0;

            if (Input.GetKey(KeyCode.UpArrow)    || Input.GetKey(KeyCode.W)) dy =  1;
            if (Input.GetKey(KeyCode.DownArrow)  || Input.GetKey(KeyCode.S)) dy = -1;
            if (Input.GetKey(KeyCode.LeftArrow)  || Input.GetKey(KeyCode.A)) dx = -1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) dx =  1;

            if (dx == 0 && dy == 0) return;

            _fireDx = dx;
            _fireDy = dy;

            _moveTimer = GameConfig.MOVE_COOLDOWN;

            if (_udp == null || !_udp.IsRunning) return;

            int seq = _udp.SendDirection(dx, dy);
            if (seq == 0) return;

            _pendingInputs.Add(new PendingInput { Seq = seq, Dx = dx, Dy = dy });

            if (_predictOn)
            {
                StepGrid(_localPlayer, dx, dy);
                DrawLocalPlayer();
            }
        }

        private static void StepGrid(PlayerState p, int dx, int dy)
        {
            p.X = Mathf.Clamp(p.X + dx, 0, GameConfig.MAP_WIDTH  - 1);
            p.Y = Mathf.Clamp(p.Y + dy, 0, GameConfig.MAP_HEIGHT - 1);
        }

        private void DrawLocalPlayer()
        {
            if (_myView == null || _localPlayer == null) return;

            // 위치 값은 바로 바꾸고, 그림은 PlayerView 가 부드럽게 따라감
            _myView.Target = PlayerState.GridToWorld(_localPlayer.X, _localPlayer.Y);
        }

        private void ReconcileLocal(int serverX, int serverY, int ackSeq)
        {
            if (_localPlayer == null) return;

            _pendingInputs.RemoveAll(i => i.Seq <= ackSeq);

            if (!_predictOn)
            {
                _localPlayer.X = serverX;
                _localPlayer.Y = serverY;
                DrawLocalPlayer();
                return;
            }

            int beforeX = _localPlayer.X;
            int beforeY = _localPlayer.Y;

            _localPlayer.X = serverX;
            _localPlayer.Y = serverY;

            for (int i = 0; i < _pendingInputs.Count; i++)
                StepGrid(_localPlayer, _pendingInputs[i].Dx, _pendingInputs[i].Dy);

            if (_localPlayer.X != beforeX || _localPlayer.Y != beforeY)
                _corrections++;

            DrawLocalPlayer();
        }

        private void ProcessServerBullets()
        {
            if (_udp == null || !_udp.IsRunning) return;

            if (!_udp.TryGetLatestBullets(out List<RemoteItem> bullets))
                return;

            HashSet<int> alive = new HashSet<int>();

            foreach (var b in bullets)
            {
                alive.Add(b.ItemId);

                Vector3 pos = PlayerState.GridToWorld(b.X, b.Y);

                if (!_bulletObjects.ContainsKey(b.ItemId))
                {
                    GameObject go = SpriteFactory.CreateSpriteObject(
                            $"Bullet_{b.ItemId}",
                            SpriteFactory.Load("bullet", 80),
                            Color.white, pos, 1f, 15, null);
                    _bulletObjects[b.ItemId] = go;

                    // 새 총알이 생긴 칸 근처 플레이어 → 공격 모션 (서버가 만든 총알 기준)
                    PlayAttackNear(pos);
                }
                else
                {
                    // 방향은 서버가 안 보내줘서 이전 위치랑 비교해서 돌림
                    Vector3 before = _bulletTargets[b.ItemId];
                    Vector3 dir = pos - before;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        _bulletObjects[b.ItemId].transform.rotation = Quaternion.Euler(0, 0, ang);
                    }
                }

                _bulletTargets[b.ItemId] = pos;
            }

            var gone = new List<int>();

            foreach (var kv in _bulletObjects)
                if (!alive.Contains(kv.Key))
                    gone.Add(kv.Key);

            foreach (int id in gone)
            {
                Destroy(_bulletObjects[id]);
                _bulletObjects.Remove(id);
                _bulletTargets.Remove(id);
            }
        }

        private void PlayAttackNear(Vector3 pos)
        {
            PlayerView best = null;
            float bestDist = 1.6f;
            foreach (var v in _remoteObjects.Values)
            {
                float d = Vector3.Distance(v.Target, pos);
                if (d < bestDist) { bestDist = d; best = v; }
            }
            if (best != null) best.PlayAttack();
        }

        private void ProcessServerItems()
        {
            if (_udp == null || !_udp.IsRunning) return;

            if (!_udp.TryGetLatestItems(out List<RemoteItem> items)) return;
            if (items == null) return;

            HashSet<int> alive = new HashSet<int>();

            foreach (var it in items)
            {
                alive.Add(it.ItemId);

                if (_itemObjects.ContainsKey(it.ItemId)) continue;

                Vector3 pos = PlayerState.GridToWorld(it.X, it.Y);
                bool gem = it.Type == (int)ItemType.Gem;

                GameObject go = SpriteFactory.CreateSpriteObject(
                    $"Item_{it.ItemId}", SpriteFactory.Load(gem ? "item_gem0" : "item_coin0", 100),
                    Color.white, pos,
                    gem ? 0.95f : 0.8f, 5, null);

                // 아이템 밑 그림자
                SpriteFactory.CreateSpriteObject("Shadow", SpriteFactory.Load("shadow", 200),
                    Color.white, pos + new Vector3(0, -0.28f, 0), 1f, 4, go.transform);

                _itemObjects[it.ItemId] = go;
                _itemTypes[it.ItemId] = it.Type;
            }

            var gone = new List<int>();
            foreach (var kv in _itemObjects)
                if (!alive.Contains(kv.Key)) gone.Add(kv.Key);

            foreach (int id in gone)
            {
                GameObject go = _itemObjects[id];
                if (go != null)
                {
                    // 판 도중에 사라졌으면 누가 먹은 것 → 반짝이
                    if (_isPlaying && SomeoneNear(go.transform.position))
                    {
                        bool gem = _itemTypes.TryGetValue(id, out int t) && t == (int)ItemType.Gem;
                        Fx.Burst(go.transform.position, gem ? new Color(0.5f, 0.85f, 1f) : new Color(1f, 0.85f, 0.3f));
                    }
                    Destroy(go);
                }
                _itemObjects.Remove(id);
                _itemTypes.Remove(id);
            }
        }

        // 판 끝날 때 아이템이 한꺼번에 지워지는 경우는 빼려고 (누가 그 칸에 있을 때만)
        private bool SomeoneNear(Vector3 pos)
        {
            if (_myView != null && Vector3.Distance(_myView.Target, pos) < 0.6f) return true;
            foreach (var v in _remoteObjects.Values)
                if (v != null && Vector3.Distance(v.Target, pos) < 0.6f) return true;
            return false;
        }

        // 아이템 반짝/둥실, 총알 부드럽게 이동
        private void AnimateItemsAndBullets()
        {
            int frame = (int)(Time.time * 8f) % 4;
            foreach (var kv in _itemObjects)
            {
                if (kv.Value == null) continue;
                bool gem = _itemTypes.TryGetValue(kv.Key, out int t) && t == (int)ItemType.Gem;
                SpriteRenderer sr = kv.Value.GetComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Load((gem ? "item_gem" : "item_coin") + frame, 100);
                // 그림만 위아래로 (오브젝트 위치=서버 칸 그대로)
                sr.transform.GetChild(0).localPosition = new Vector3(0, -0.3f - Mathf.Sin(Time.time * 4f + kv.Key) * 0.05f, 0);
            }

            foreach (var kv in _bulletObjects)
            {
                if (kv.Value == null) continue;
                if (_bulletTargets.TryGetValue(kv.Key, out Vector3 target))
                    kv.Value.transform.position = Vector3.Lerp(kv.Value.transform.position, target, Time.deltaTime * 20f);
            }
        }

        private void ClearItems()
        {
            foreach (var kv in _itemObjects)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _itemObjects.Clear();
            _itemTypes.Clear();
        }

        private void UpdateTimer()
        {
            _remainTime -= Time.deltaTime;
            if (_remainTime < 0f) _remainTime = 0f;

            UpdateUI();
        }

        private void UpdateToast()
        {
            if (_toastText == null) return;
            _toastTimer -= Time.deltaTime;
            Color c = _toastText.color;
            c.a = Mathf.Clamp01(_toastTimer / 0.4f);
            _toastText.color = c;
            _toastText.transform.localScale = Vector3.one * (1f + Mathf.Clamp01(_toastTimer - 1.2f) * 0.6f);
        }

        // 대기 화면 : 서버 STATE 에 실제로 들어있는 사람만 보여줌
        private void UpdateWaitPanel()
        {
            if (_waitPanel == null) return;
            bool show = !_isPlaying && !_resultPanel.activeSelf && _myPlayerId > 0;
            if (_waitPanel.activeSelf != show) _waitPanel.SetActive(show);
            if (!show) return;

            List<int> ids = new List<int>(_names.Keys);
            ids.Sort();
            _waitCount.text = $"접속 인원  {ids.Count} / {GameConfig.MAX_PLAYERS}";

            for (int i = 0; i < 4; i++)
            {
                if (i < ids.Count)
                {
                    int id = ids[i];
                    int animal = GameConfig.AnimalOf(id);
                    _waitIcons[i].enabled = true;
                    _waitIcons[i].sprite = SpriteFactory.Load(GameConfig.AnimalKeys[animal] + "_idle" + ((int)(Time.time * 2 + i) % 2));
                    string me = id == _myPlayerId ? "  <color=#FFD84A>(나)</color>" : "";
                    _waitNames[i].text = $"{_names[id]}{me}   <size=20><color=#BFC8FF>{GameConfig.AnimalNames[animal]}</color></size>";
                    _waitRows[i].color = id == _myPlayerId ? new Color(1f, 0.85f, 0.3f, 0.25f) : new Color(1, 1, 1, 0.1f);
                }
                else
                {
                    _waitIcons[i].enabled = false;
                    _waitNames[i].text = "<color=#7F86A8>빈 자리 — 다른 플레이어를 기다리는 중...</color>";
                    _waitRows[i].color = new Color(1, 1, 1, 0.04f);
                }
            }
        }

        private void EndGame(int roundNo, string board)
        {
            _isPlaying  = false;
            _remainTime = 0f;
            UpdateUI();
            _waitPanel.SetActive(false);
            if (_bannerText != null) _bannerText.text = "";

            _resultText.text = $"ROUND {roundNo} 최종 순위";

            // 서버가 보낸 결과 그대로 표시
            // 한 줄 = 순위,닉네임,최종점수,킬,생존(1/0),순위보상,킬보상,접속번호
            int shown = 0;
            if (!string.IsNullOrEmpty(board))
            {
                foreach (string row in board.Split('|'))
                {
                    string[] f = row.Split(',');
                    if (f.Length < 3) continue;
                    if (shown >= 4) break;

                    string kills = f.Length >= 4 ? f[3] : "0";
                    bool alive = f.Length >= 5 && f[4] == "1";
                    string rankReward = f.Length >= 6 ? f[5] : "?";
                    string killReward = f.Length >= 7 ? f[6] : "?";
                    int pid = 0;
                    if (f.Length >= 8) int.TryParse(f[7], out pid);

                    bool me = pid > 0 ? pid == _myPlayerId : f[1] == _nickname;
                    string medal = f[0] == "1" ? "#FFD84A" : (f[0] == "2" ? "#D8E0F0" : (f[0] == "3" ? "#E0A070" : "#FFFFFF"));

                    _resRows[shown].gameObject.SetActive(true);
                    _resRank[shown].text = $"<color={medal}>{f[0]}위</color>";
                    _resRank[shown].supportRichText = true;
                    _resTexts[shown].text = f[1] + (me ? " <color=#FFD84A>(나)</color>" : "") + "\n" +
                        (alive ? "<size=20><color=#7CFF8A>생존</color></size>" : "<size=20><color=#FF8A7A>탈락</color></size>");
                    _resKills[shown].text = kills;
                    _resReward[shown].text = $"{rankReward} + {killReward}";
                    _resScores[shown].text = $"{f[2]}점";
                    _resRows[shown].color = me ? new Color(1f, 0.85f, 0.3f, 0.3f) : new Color(1, 1, 1, 0.08f);

                    if (pid > 0)
                    {
                        _resIcons[shown].enabled = true;
                        _resIcons[shown].sprite = SpriteFactory.Load(GameConfig.AnimalKeys[GameConfig.AnimalOf(pid)] + (alive ? "_idle0" : "_dead"));
                    }
                    else _resIcons[shown].enabled = false;

                    shown++;
                }
            }

            for (int i = shown; i < 4; i++) _resRows[i].gameObject.SetActive(false);
            if (shown == 0) _resultText.text = $"ROUND {roundNo} 결과 — 참가자 없음";

            if (_resultHint != null)
                _resultHint.text = $"다음 경기 시작까지 {Mathf.CeilToInt(_nextRoundIn)}초";
            _resultPanel.SetActive(true);
            if (_roundText != null) _roundText.text = "경기 종료";

            AddChat($"── {roundNo}판 끝 ──");
        }

        private void ShowWaiting(string message)
        {
            // 예전에는 결과창에 글자로 띄웠는데 이제 대기 화면(UpdateWaitPanel)이 따로 있음
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_roundText != null) _roundText.text = "대기 중";
        }

        private void ApplyScoreBoard()
        {
            if (string.IsNullOrEmpty(_scoreBoard)) return;

            var sb = new System.Text.StringBuilder();

            foreach (string row in _scoreBoard.Split('|'))
            {
                string[] f = row.Split(',');
                if (f.Length < 3) continue;

                if (!int.TryParse(f[0], out int id)) continue;
                if (!int.TryParse(f[2], out int kills)) continue;

                // [배틀로얄] 31번 패킷은 이제 킬 수. 내 킬만 반영 (참가자 목록은 STATE 로 그림)
                if (id == _myPlayerId && _localPlayer != null)
                    _localPlayer.Score = kills;
            }

            UpdateUI();
        }

        private void UpdateUI()
        {
            if (_scoreText != null)
                _scoreText.text = $"{_localPlayer.Score}";

            if (_timeText != null)
            {
                int sec = Mathf.CeilToInt(_remainTime);
                _timeText.text = _isPlaying ? sec.ToString() : "--";

                _timeText.color = _isPlaying && sec <= 10
                    ? new Color(1f, 0.38f, 0.40f)
                    : Color.white;
            }
        }
    }
}
