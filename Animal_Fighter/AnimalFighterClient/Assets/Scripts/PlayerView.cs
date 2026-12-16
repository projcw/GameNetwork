using UnityEngine;

namespace BattleArena
{
    /// <summary>
    /// [기말 디자인] 플레이어 한 명의 겉모습
    /// - 동물 그림, 그림자, 내 캐릭터 표시, 닉네임, HP 바
    /// - 대기/이동/공격/피격/사망 그림 바꾸기
    ///
    /// 판정은 전부 서버가 하고 여기서는 받은 값(위치, HP)으로 그림만 바꾼다.
    /// </summary>
    public class PlayerView : MonoBehaviour
    {
        public int Animal;
        public bool IsMe;
        public Vector3 Target;     // 가야 할 위치 (서버/예측 위치)

        private SpriteRenderer _body;
        private SpriteRenderer _shadow;
        private SpriteRenderer _ring;
        private SpriteRenderer _arrow;
        private SpriteRenderer _hpBack;
        private SpriteRenderer _hpFill;
        private SpriteRenderer _aura;    // [아이템] 공격력 강화 중 빛
        private int _power;
        private bool _waiting;           // [배틀로얄] 판 도중 들어와서 다음 판 대기
        private TextMesh _name;
        private TextMesh _nameShadow;

        private Sprite[] _idle = new Sprite[2];
        private Sprite[] _walk = new Sprite[2];
        private Sprite _attack, _hit, _dead;

        private int _hp = 100;
        private bool _isDead;
        private float _attackTimer;
        private float _hitTimer;
        private float _animTimer;
        private float _moveTimer;
        private bool _faceLeft;

        private const float HP_W = 0.9f;

        public static PlayerView Create(string name, int animal, string nickname, bool isMe, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            PlayerView v = go.AddComponent<PlayerView>();
            v.IsMe = isMe;
            v.Target = pos;
            v.Build(nickname);
            v.SetAnimal(animal);
            return v;
        }

        private void Build(string nickname)
        {
            int order = IsMe ? 12 : 10;

            _shadow = MakeSprite("Shadow", SpriteFactory.Load("shadow", 110), new Vector3(0, -0.4f, 0), order - 3);
            if (IsMe)
            {
                _ring = MakeSprite("MeRing", SpriteFactory.Load("me_ring", 100), new Vector3(0, -0.4f, 0), order - 2);
                _arrow = MakeSprite("MeArrow", SpriteFactory.Load("me_arrow", 80), new Vector3(0, 1.45f, 0), 31);
            }

            _aura = MakeSprite("PowerAura", SpriteFactory.Load("fx_soft", 70), new Vector3(0, 0.2f, 0), order - 1);
            _aura.color = new Color(1f, 0.45f, 0.15f, 0.8f);
            _aura.enabled = false;

            _body = MakeSprite("Body", null, new Vector3(0, 0.24f, 0), order);

            // HP 바 (Square 스프라이트를 늘려서 사용)
            _hpBack = MakeSprite("HpBack", SpriteFactory.Square, new Vector3(0, 0.95f, 0), 30);
            _hpBack.color = new Color(0.1f, 0.08f, 0.12f, 0.9f);
            _hpBack.transform.localScale = new Vector3(HP_W + 0.06f, 0.14f, 1);
            _hpFill = MakeSprite("HpFill", SpriteFactory.Square, new Vector3(0, 0.95f, 0), 31);
            _hpFill.transform.localScale = new Vector3(HP_W, 0.09f, 1);

            // 닉네임 (그림자 글자 하나 더 깔아서 잘 보이게)
            _nameShadow = MakeText("NameShadow", nickname, new Vector3(0.025f, 1.17f - 0.025f, 0), new Color(0, 0, 0, 0.8f), 32);
            _name = MakeText("Name", nickname, new Vector3(0, 1.17f, 0), IsMe ? new Color(1f, 0.9f, 0.3f) : Color.white, 33);

            SetHp(100);
        }

        private SpriteRenderer MakeSprite(string n, Sprite sp, Vector3 local, int order)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            return sr;
        }

        private TextMesh MakeText(string n, string text, Vector3 local, Color c, int order)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = UIBuilder.DefaultFont;
            tm.fontSize = 64;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = c;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.sortingOrder = order;
            return tm;
        }

        public void SetAnimal(int animal)
        {
            Animal = animal;
            string key = GameConfig.AnimalKeys[animal];
            float ppu = 110f;   // 160px 그림 → 약 1.45칸 (판정은 서버 1칸 그대로, 그림만 조금 큼)
            _idle[0] = SpriteFactory.Load(key + "_idle0", ppu);
            _idle[1] = SpriteFactory.Load(key + "_idle1", ppu);
            _walk[0] = SpriteFactory.Load(key + "_walk0", ppu);
            _walk[1] = SpriteFactory.Load(key + "_walk1", ppu);
            _attack  = SpriteFactory.Load(key + "_attack", ppu);
            _hit     = SpriteFactory.Load(key + "_hit", ppu);
            _dead    = SpriteFactory.Load(key + "_dead", ppu);
            _body.sprite = _idle[0];
        }

        public void SetNickname(string nick)
        {
            if (_name.text == nick) return;
            _name.text = nick;
            _nameShadow.text = nick;
        }

        // 서버가 보내준 HP로만 피격/사망 표현
        public void SetHp(int hp)
        {
            if (hp > _hp && _hp > 0 && hp > 0)
            {
                // 코인 회복 (서버 HP가 올라갔을 때만)
                Fx.Spawn("fx_pickup", transform.position + new Vector3(0, 0.3f, 0), 0.9f, 0.35f, 40, new Color(0.4f, 1f, 0.5f), Vector3.zero);
            }
            if (hp < _hp && hp > 0)
            {
                _hitTimer = 0.25f;
                Fx.Spawn("fx_hit", transform.position + new Vector3(0, 0.3f, 0), 0.7f, 0.25f, 40);
            }
            if (hp <= 0 && !_isDead)
            {
                Fx.Spawn("fx_poof", transform.position + new Vector3(0, 0.2f, 0), 1.3f, 0.5f, 40);
                Fx.Spawn("fx_hit", transform.position + new Vector3(0, 0.3f, 0), 1.0f, 0.3f, 41);
            }

            _hp = hp;
            _isDead = hp <= 0;

            float r = Mathf.Clamp01(hp / 100f);
            _hpFill.transform.localScale = new Vector3(HP_W * r, 0.09f, 1);
            _hpFill.transform.localPosition = new Vector3(-HP_W * (1 - r) * 0.5f, 0.95f, 0);
            if (r > 0.5f) _hpFill.color = new Color(0.35f, 0.9f, 0.4f);
            else if (r > 0.25f) _hpFill.color = new Color(1f, 0.8f, 0.2f);
            else _hpFill.color = new Color(1f, 0.3f, 0.25f);

            _hpBack.enabled = !_isDead;
            _hpFill.enabled = !_isDead;
            if (_arrow != null) _arrow.enabled = !_isDead;
        }

        public void SetStatus(int status)
        {
            _waiting = status == 2;
            if (status == 0 && !_isDead) SetHp(0);   // 서버가 탈락이라고 하면 탈락 모습
            bool showHp = !_isDead && !_waiting;
            _hpBack.enabled = showHp;
            _hpFill.enabled = showHp;
        }

        public void SetPower(int tenths)
        {
            _power = tenths;
            _aura.enabled = tenths > 0 && !_isDead;
        }

        public void PlayAttack()
        {
            if (_isDead) return;
            _attackTimer = 0.18f;
        }

        public void Snap(Vector3 pos)
        {
            Target = pos;
            transform.position = pos;
        }

        private void Update()
        {
            // 위치는 부드럽게 따라가기
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(transform.position, Target, Time.deltaTime * (IsMe ? 18f : 12f));
            Vector3 delta = transform.position - before;
            if (delta.sqrMagnitude > 0.00001f) _moveTimer = 0.15f;
            if (delta.x < -0.001f) _faceLeft = true;
            else if (delta.x > 0.001f) _faceLeft = false;

            _animTimer += Time.deltaTime;
            _attackTimer -= Time.deltaTime;
            _hitTimer -= Time.deltaTime;
            _moveTimer -= Time.deltaTime;

            Sprite sp;
            if (_isDead) sp = _dead;
            else if (_hitTimer > 0) sp = _hit;
            else if (_attackTimer > 0) sp = _attack;
            else if (_moveTimer > 0) sp = _walk[(int)(_animTimer * 8) % 2];
            else sp = _idle[(int)(_animTimer * 2) % 2];

            _body.sprite = sp;
            _body.flipX = _faceLeft && !_isDead;
            _body.color = _hitTimer > 0 ? new Color(1f, 0.75f, 0.75f) : Color.white;
            _body.color = _isDead ? new Color(1f, 1f, 1f, 0.85f) : _body.color;
            if (_waiting) _body.color = new Color(1f, 1f, 1f, 0.4f);   // 대기자는 반투명

            if (_aura.enabled)
            {
                float k = 1.6f + Mathf.Sin(Time.time * 10f) * 0.15f;
                _aura.transform.localScale = new Vector3(k, k, 1);
            }

            if (_arrow != null)
                _arrow.transform.localPosition = new Vector3(0, 1.5f + Mathf.Sin(Time.time * 5f) * 0.06f, 0);
        }
    }

    /// <summary>
    /// [기말 디자인] 잠깐 나왔다가 사라지는 효과 (커지면서 흐려짐)
    /// </summary>
    public class Fx : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _life;
        private float _time;
        private float _size;
        private Vector3 _vel;

        public static Fx Spawn(string sprite, Vector3 pos, float size, float life, int order)
        {
            return Spawn(sprite, pos, size, life, order, Color.white, Vector3.zero);
        }

        public static Fx Spawn(string sprite, Vector3 pos, float size, float life, int order, Color color, Vector3 vel)
        {
            GameObject go = new GameObject("Fx_" + sprite);
            go.transform.position = pos;
            Fx fx = go.AddComponent<Fx>();
            fx._sr = go.AddComponent<SpriteRenderer>();
            fx._sr.sprite = SpriteFactory.Load(sprite, 128);
            fx._sr.sortingOrder = order;
            fx._sr.color = color;
            fx._life = life;
            fx._size = size;
            fx._vel = vel;
            go.transform.localScale = Vector3.one * size * 0.6f;
            return fx;
        }

        // 아이템 먹었을 때 작은 반짝이 여러 개
        public static void Burst(Vector3 pos, Color color)
        {
            Spawn("fx_pickup", pos, 0.8f, 0.3f, 39, color, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 v = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 2.2f;
                Spawn("fx_particle", pos, 0.6f, 0.45f, 40, color, v);
            }
        }

        private void Update()
        {
            _time += Time.deltaTime;
            float t = _time / _life;
            if (t >= 1f) { Destroy(gameObject); return; }

            transform.position += _vel * Time.deltaTime;
            transform.localScale = Vector3.one * _size * Mathf.Lerp(0.6f, 1.1f, t);
            Color c = _sr.color;
            c.a = 1f - t * t;
            _sr.color = c;
        }
    }
}
