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
        private Dictionary<int, GameObject> _itemObjects = new Dictionary<int, GameObject>();
        private Dictionary<int, GameObject> _bulletObjects = new Dictionary<int, GameObject>();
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

        private Dictionary<int, GameObject> _remoteObjects = new Dictionary<int, GameObject>();

        private Dictionary<int, Vector3> _remoteTargets = new Dictionary<int, Vector3>();

        private Dictionary<int, GameObject> _remoteLabels = new Dictionary<int, GameObject>();


        private GameObject _loginPanel;
        private InputField _nicknameInput;
        private Button _loginButton;
        private Text _loginMessage;
        private bool _connecting;
        private float _loginDeadline;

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
            Transform root = UIBuilder.CreatePanel(canvas.transform, "LoginBackground",
                new Color(0.06f, 0.13f, 0.10f), Vector2.zero, Vector2.one,
                center, Vector2.zero, Vector2.zero).transform;

            UIBuilder.CreateText(root, "Title", "ANIMAL FIGHTER", 58,
                new Color(1f, 0.84f, 0.48f), center, center, center,
                new Vector2(0, 190), new Vector2(800, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIBuilder.CreateText(root, "Subtitle", "멀티플레이 생존 배틀", 24, Color.white,
                center, center, center, new Vector2(0, 125), new Vector2(500, 40), TextAnchor.MiddleCenter);

            Image input = UIBuilder.CreatePanel(root, "NicknameInput", Color.white,
                center, center, center, new Vector2(0, 35), new Vector2(360, 54));
            Text value = UIBuilder.CreateText(input.transform, "Value", "", 24, Color.black,
                Vector2.zero, Vector2.one, center, Vector2.zero, new Vector2(-24, -8), TextAnchor.MiddleLeft);
            value.horizontalOverflow = HorizontalWrapMode.Wrap;
            value.raycastTarget = false;
            Text placeholder = UIBuilder.CreateText(input.transform, "Placeholder", "닉네임을 입력하세요", 22,
                Color.gray, Vector2.zero, Vector2.one, center, Vector2.zero,
                new Vector2(-24, -8), TextAnchor.MiddleLeft);
            placeholder.raycastTarget = false;
            _nicknameInput = input.gameObject.AddComponent<InputField>();
            _nicknameInput.targetGraphic = input;
            _nicknameInput.textComponent = value;
            _nicknameInput.placeholder = placeholder;
            _nicknameInput.characterLimit = 20;
            _nicknameInput.lineType = InputField.LineType.SingleLine;

            _loginButton = CreateLoginButton(root, "StartButton", "게임 시작", -40, BeginLogin);
            CreateLoginButton(root, "ExitButton", "게임 종료", -110, QuitGame);
            _loginMessage = UIBuilder.CreateText(root, "LoginMessage", "", 20,
                new Color(1f, 0.55f, 0.45f), center, center, center,
                new Vector2(0, -180), new Vector2(700, 40), TextAnchor.MiddleCenter);
        }

        private Button CreateLoginButton(Transform root, string name, string label, float y,
            UnityEngine.Events.UnityAction action)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            Image image = UIBuilder.CreatePanel(root, name, new Color(0.85f, 0.68f, 0.38f),
                center, center, center, new Vector2(0, y), new Vector2(360, 54));
            Text text = UIBuilder.CreateText(image.transform, "Label", label, 24, Color.black,
                Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            text.raycastTarget = false;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            return button;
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
            RemoveDisappeared(new HashSet<int>());
            foreach (var bullet in _bulletObjects.Values) Destroy(bullet);
            _bulletObjects.Clear();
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
                    $"예측 ON    확인 안 됨 {_pendingInputs.Count}    " +
                    $"보정 {_corrections}회    서버 확인 번호 {_lastAck}";
                _predictText.color = new Color(0.55f, 0.85f, 0.98f);
            }
            else
            {
                _predictText.text = "예측 OFF   (서버 답을 기다립니다 — 조작이 무거워집니다)";
                _predictText.color = new Color(0.98f, 0.62f, 0.14f);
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
            cam.orthographicSize = GameConfig.MAP_HEIGHT * 0.5f + 1.5f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor  = GameConfig.ColorBackground;
            cam.clearFlags       = CameraClearFlags.SolidColor;
        }

        private void BuildBoard()
        {
            GameObject root = new GameObject("Board");
            _boardRoot = root.transform;

            GameObject bg = SpriteFactory.CreateSpriteObject(
                "Background", SpriteFactory.Square,
                new Color(0.12f, 0.22f, 0.14f),
                Vector3.zero,
                1f, -10, _boardRoot);

            bg.transform.localScale = new Vector3(
                GameConfig.MAP_WIDTH + 0.6f,
                GameConfig.MAP_HEIGHT + 0.6f, 1f);

            for (int y = 0; y < GameConfig.MAP_HEIGHT; y++)
            {
                for (int x = 0; x < GameConfig.MAP_WIDTH; x++)
                {
                    SpriteFactory.CreateSpriteObject(
                        $"Grid_{x}_{y}", SpriteFactory.Circle,
                        GameConfig.ColorGrid,
                        PlayerState.GridToWorld(x, y),
                        0.12f, -5, _boardRoot);
                }
            }
        }

        private void BuildUI()
        {
            Canvas canvas = UIBuilder.CreateCanvas("GameCanvas");
            Transform root = canvas.transform;

            UIBuilder.CreatePanel(root, "TopBar",
                new Color(0.11f, 0.14f, 0.28f, 0.95f),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                Vector2.zero, new Vector2(0, 70));

            _scoreText = UIBuilder.CreateText(root, "ScoreText", "점수  0",
                30, new Color(0.98f, 0.91f, 0.58f),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(30, -20), new Vector2(300, 40),
                TextAnchor.MiddleLeft, FontStyle.Bold);

            _timeText = UIBuilder.CreateText(root, "TimeText", "60",
                34, Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -20), new Vector2(200, 40),
                TextAnchor.MiddleCenter, FontStyle.Bold);

            _statusText = UIBuilder.CreateText(root, "StatusText",
                "● 서버 접속 중...",
                20, new Color(0.98f, 0.45f, 0.45f),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-30, -22), new Vector2(400, 36),
                TextAnchor.MiddleRight);

            _predictText = UIBuilder.CreateText(root, "PredictText",
                "예측 ON",
                20, new Color(0.55f, 0.85f, 0.98f),
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(30, 60), new Vector2(520, 32),
                TextAnchor.MiddleLeft);

            UIBuilder.CreateText(root, "HelpText",
                "WASD 이동  |  SPACE 공격  |  P 예측 전환  |  R 재접속  |  ESC 종료",
                20, new Color(0.55f, 0.60f, 0.75f),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 24), new Vector2(800, 34),
                TextAnchor.MiddleCenter);

            _chatLogText = UIBuilder.CreateText(root, "ChatLog",
                "",
                18, new Color(0.75f, 0.80f, 0.92f),
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(30, 100), new Vector2(600, 130),
                TextAnchor.LowerLeft);

            Image panel = UIBuilder.CreatePanel(root, "ResultPanel",
                new Color(0.05f, 0.06f, 0.14f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(600, 420));
            _resultPanel = panel.gameObject;

            _resultText = UIBuilder.CreateText(_resultPanel.transform, "ResultText",
                "", 28, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 30), new Vector2(560, 320),
                TextAnchor.MiddleCenter, FontStyle.Bold);

            _resultHint = UIBuilder.CreateText(_resultPanel.transform, "ResultHint",
                "",
                22, new Color(0.60f, 0.65f, 0.80f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -170), new Vector2(560, 40),
                TextAnchor.MiddleCenter);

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

            _playerObject = SpriteFactory.CreateSpriteObject(
                "LocalPlayer", SpriteFactory.Circle,
                GameConfig.PlayerColors[0],
                _localPlayer.WorldPosition,
                0.8f, 10, null);

            _remainTime     = 0f;
            _isPlaying      = false;
            _moveTimer      = 0f;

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

            ProcessRemotePositions();
            ProcessServerItems();
            ProcessServerBullets();
            InterpolateRemotes();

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
                    _resultHint.text = $"다음 판까지 {Mathf.CeilToInt(Mathf.Max(0f, _nextRoundIn))}초";
            }

            if (!_isPlaying) return;

            HandleInput();
            UpdateTimer();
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

                            AddChat("위치 동기화를 시작합니다.");
                            _connecting = false;
                            _loginButton.interactable = true;
                            _nicknameInput.interactable = true;
                            _loginPanel.SetActive(false);
                            SetStatus("● 서버 연결됨 · " + _nickname, new Color(0.18f, 0.75f, 0.44f));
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
                        string what = kind == (int)ItemType.Gem ? "보석" : "코인";
                        if (points <= 0) points = 1;

                        AddChat(who == _myPlayerId
                            ? $"{what}을 먹었습니다! +{points}"
                            : $"{nick}님이 {what}을 먹었습니다. +{points}");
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

                        AddChat($"── {_roundNo}판 시작! ({Mathf.CeilToInt(_remainTime)}초) ──");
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

            foreach (var p in players)
            {
                if (p.PlayerId == _myPlayerId)
                {
                    ReconcileLocal(p.X, p.Y, ackSeq);
                    _playerObject.SetActive(p.Hp > 0);
                    _statusText.text = $"HP : {p.Hp}/100";
                    continue;
                }

                alive.Add(p.PlayerId);

                Vector3 worldPos = PlayerState.GridToWorld(p.X, p.Y);
                _remoteTargets[p.PlayerId] = worldPos;

                if (!_remoteObjects.ContainsKey(p.PlayerId))
                {
                    CreateRemotePlayer(p, worldPos);
                    AddChat($"{p.Nickname}님이 보이기 시작했습니다.");
                }

                _remoteObjects[p.PlayerId].SetActive(p.Hp > 0);
                _remoteLabels[p.PlayerId].GetComponent<TextMesh>().text = $"{p.Nickname} HP:{p.Hp}";

                if (_remoteLabels.TryGetValue(p.PlayerId, out GameObject label) && label != null)
                    label.transform.position = _remoteObjects[p.PlayerId].transform.position
                                               + Vector3.up * 0.65f;
            }

            RemoveDisappeared(alive);
        }

        private void CreateRemotePlayer(RemotePlayer p, Vector3 pos)
        {
            Color color = GameConfig.PlayerColors[
                1 + (p.PlayerId % (GameConfig.PlayerColors.Length - 1))];

            GameObject go = SpriteFactory.CreateSpriteObject(
                $"Remote_{p.PlayerId}", SpriteFactory.Circle,
                color, pos, 0.8f, 9, null);

            _remoteObjects[p.PlayerId] = go;

            GameObject labelGo = new GameObject($"Label_{p.PlayerId}");
            labelGo.transform.position = pos + Vector3.up * 0.65f;

            TextMesh tm = labelGo.AddComponent<TextMesh>();
            tm.text = p.Nickname;
            tm.fontSize = 48;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = color;

            MeshRenderer mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 20;

            _remoteLabels[p.PlayerId] = labelGo;
        }

        private void RemoveDisappeared(HashSet<int> alive)
        {
            List<int> toRemove = new List<int>();

            foreach (var id in _remoteObjects.Keys)
                if (!alive.Contains(id)) toRemove.Add(id);

            foreach (int id in toRemove)
            {
                if (_remoteObjects.TryGetValue(id, out GameObject go) && go != null)
                    Destroy(go);
                if (_remoteLabels.TryGetValue(id, out GameObject label) && label != null)
                    Destroy(label);

                _remoteObjects.Remove(id);
                _remoteLabels.Remove(id);
                _remoteTargets.Remove(id);
            }
        }

        private void InterpolateRemotes()
        {
            foreach (var pair in _remoteObjects)
            {
                GameObject go = pair.Value;
                if (go == null) continue;

                if (!_remoteTargets.TryGetValue(pair.Key, out Vector3 target)) continue;

                go.transform.position = Vector3.Lerp(
                    go.transform.position, target, Time.deltaTime * 12f);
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
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (_udp != null && _udp.IsRunning)
                    _udp.SendFire(_fireDx, _fireDy);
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
            if (_playerObject == null || _localPlayer == null) return;

            _playerObject.transform.position =
                PlayerState.GridToWorld(_localPlayer.X, _localPlayer.Y);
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
                    _bulletObjects[b.ItemId] =
                        SpriteFactory.CreateSpriteObject(
                            $"Bullet_{b.ItemId}",
                            SpriteFactory.Circle,
                            Color.red, pos, 0.25f, 15, null);
                }

                _bulletObjects[b.ItemId].transform.position = pos;
            }

            var gone = new List<int>();

            foreach (var kv in _bulletObjects)
                if (!alive.Contains(kv.Key))
                    gone.Add(kv.Key);

            foreach (int id in gone)
            {
                Destroy(_bulletObjects[id]);
                _bulletObjects.Remove(id);
            }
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
                    $"Item_{it.ItemId}", SpriteFactory.Circle,
                    gem ? GameConfig.ColorGem : GameConfig.ColorCoin, pos,
                    gem ? 0.55f : 0.4f, 5, null);

                _itemObjects[it.ItemId] = go;
            }

            var gone = new List<int>();
            foreach (var kv in _itemObjects)
                if (!alive.Contains(kv.Key)) gone.Add(kv.Key);

            foreach (int id in gone)
            {
                if (_itemObjects.TryGetValue(id, out GameObject go) && go != null)
                    Destroy(go);

                _itemObjects.Remove(id);
            }
        }

        private void ClearItems()
        {
            foreach (var kv in _itemObjects)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _itemObjects.Clear();
        }

        private void UpdateTimer()
        {
            _remainTime -= Time.deltaTime;
            if (_remainTime < 0f) _remainTime = 0f;

            UpdateUI();
        }

        private void EndGame(int roundNo, string board)
        {
            _isPlaying  = false;
            _remainTime = 0f;
            UpdateUI();

            var sb = new System.Text.StringBuilder();
            sb.Append($"{roundNo}판 결과\n\n");

            int shown = 0;
            if (!string.IsNullOrEmpty(board))
            {
                foreach (string row in board.Split('|'))
                {
                    string[] f = row.Split(',');
                    if (f.Length < 3) continue;

                    bool me = _localPlayer != null && f[1] == _nickname;
                    sb.Append(me ? $"{f[0]}위  {f[1]}  {f[2]}점   ← 나\n" : $"{f[0]}위  {f[1]}  {f[2]}점\n");

                    if (++shown >= 6) break;
                }
            }

            if (shown == 0) sb.Append("참가자 없음\n");

            _resultText.text = sb.ToString();
            if (_resultHint != null)
                _resultHint.text = $"다음 판까지 {Mathf.CeilToInt(_nextRoundIn)}초";
            _resultPanel.SetActive(true);

            AddChat($"── {roundNo}판 끝 ──");
        }

        private void ShowWaiting(string message)
        {
            if (_resultPanel == null) return;
            _resultText.text = message;
            if (_resultHint != null) _resultHint.text = "";
            _resultPanel.SetActive(true);
        }

        private void ApplyScoreBoard()
        {
            if (string.IsNullOrEmpty(_scoreBoard)) return;

            foreach (string row in _scoreBoard.Split('|'))
            {
                string[] f = row.Split(',');
                if (f.Length < 3) continue;

                if (!int.TryParse(f[0], out int id)) continue;
                if (!int.TryParse(f[2], out int score)) continue;

                if (id == _myPlayerId && _localPlayer != null)
                    _localPlayer.Score = score;
            }

            UpdateUI();
        }

        private void UpdateUI()
        {
            if (_scoreText != null)
                _scoreText.text = $"점수  {_localPlayer.Score}";

            if (_timeText != null)
            {
                int sec = Mathf.CeilToInt(_remainTime);
                _timeText.text = sec.ToString();

                _timeText.color = sec <= 10
                    ? new Color(0.98f, 0.38f, 0.40f)
                    : Color.white;
            }
        }
    }
}
