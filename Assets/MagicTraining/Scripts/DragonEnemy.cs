using UnityEngine;

namespace MagicTraining
{
    [DisallowMultipleComponent]
    public class DragonEnemy : MonoBehaviour
    {
        [Header("Vida")]
        public int maxHealth = 100;
        public float hitCooldown = 0.3f;

        [Header("Detecció")]
        public float detectRadius = 15f;
        public float loseRadius = 25f;
        public float attackRange = 0f;
        [Header("Moviment")]
        public float walkSpeed = 1.5f;
        public float runSpeed = 4.5f;
        public float turnSpeed = 240f;
        public float wanderRadius = 6f;
        [Header("Atac")]
        public int damage = 10;
        public float attackCooldown = 1.5f;
        [Range(0f, 1f)] public float damageMoment = 0.45f;
        [Header("Mort")]
        public float deathAnimTime = 2.5f;
        public float shrinkTime = 0.6f;
        public event System.Action<DragonEnemy> Died;
        public static event System.Action<DragonEnemy, int> PlayerDamaged;
        enum State { Idle, Wander, Alert, Chase, Attack, Hit, Dead }
        State state = State.Idle;
        Animator anim;
        CapsuleCollider body;
        int health, lastDamage;
        float lastHit = -10f, lastAttack = -10f, stateTime, nextWander;
        bool damageDone, aggro;
        Vector3 wanderTarget, baseScale;
        int currentAnim;
        int hIdle, hIdle2, hWalk, hRun, hHit, hDie, hScream;
        int[] hAttacks;
        int currentAttack;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HookSpells()
        {
            SpellTarget.ColliderHit -= OnSpellHit;
            SpellTarget.ColliderHit += OnSpellHit;
        }
        static void OnSpellHit(Collider c, int damage)
        {
            var d = c.GetComponentInParent<DragonEnemy>();
            if (d != null) d.TakeHit(damage);
        }
        public void Init(RuntimeAnimatorController aiController)
        {
            initialized = true;
            anim = GetComponentInChildren<Animator>();
            if (anim != null)
            {
                if (aiController != null) anim.runtimeAnimatorController = aiController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            ResolveAnims();
            BuildCollider();
            health = maxHealth;
            baseScale = transform.localScale;
            nextWander = Time.time + Random.Range(2f, 5f);
            Play(hIdle);
        }
        bool initialized;
        void Start()
        {
            if (!initialized) Init(null);
        }

        int Find(params string[] names)
        {
            if (anim == null) return 0;
            foreach (var n in names)
            {
                int h = Animator.StringToHash(n);
                if (anim.HasState(0, h)) return h;
            }
            return 0;
        }
        void ResolveAnims()
        {
            hIdle = Find("Idle", "Idle01");
            hIdle2 = Find("Idle 2", "Idle02");
            hWalk = Find("Walk");
            hRun = Find("Run", "Walk");
            hHit = Find("Get Hit");
            hDie = Find("Die");
            hScream = Find("Scream");
            var list = new System.Collections.Generic.List<int>();
            foreach (var n in new[] { "Basic Attack", "Claw Attack", "Horn Attack", "Tail Attack", "Flame Attack", "Fireball Shoot" })
            {
                int h = Find(n);
                if (h != 0) list.Add(h);
            }
            hAttacks = list.ToArray();
        }
        void BuildCollider()
        {
            body = GetComponent<CapsuleCollider>();
            if (body != null) return;
            var rends = GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            Vector3 s = transform.lossyScale;
            Vector3 size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
            body = gameObject.AddComponent<CapsuleCollider>();
            body.center = transform.InverseTransformPoint(b.center);
            body.direction = 2;
            body.radius = Mathf.Max(0.3f, Mathf.Min(size.x, size.y) * 0.5f);
            body.height = Mathf.Max(size.z, body.radius * 2f);
            if (attackRange <= 0f) attackRange = body.height * 0.5f + 1.2f;
        }

        void Play(int hash, float fade = 0.2f, bool restart = false)
        {
            if (anim == null || hash == 0) return;
            if (hash == currentAnim && !restart) return;
            currentAnim = hash;
            anim.CrossFadeInFixedTime(hash, fade, 0, 0f);
        }

        bool AnimDone(int hash, float timeout)
        {
            if (stateTime > timeout) return true;
            if (anim == null || hash == 0) return stateTime > 0.5f;
            if (anim.IsInTransition(0)) return false;
            var info = anim.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash == hash && info.normalizedTime >= 0.97f;
        }
        void Enter(State s)
        {
            state = s;
            stateTime = 0f;
        }

        public void TakeHit(int damage = 10)
        {
            if (state == State.Dead) return;
            if (Time.time - lastHit < hitCooldown && damage <= lastDamage) return;
            lastHit = Time.time;
            lastDamage = damage;
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * Random.Range(0.85f, 1.15f)));
            health -= damage;
            DamageText.Spawn(HeadPoint(), damage, health <= 0);
            aggro = true;
            if (health <= 0) { Die(); return; }
            Enter(State.Hit);
            Play(hHit, 0.1f, true);
        }
        Vector3 HeadPoint()
        {
            if (body != null)
            {
                var b = body.bounds;
                return new Vector3(b.center.x, b.max.y + 0.3f, b.center.z);
            }
            return transform.position + Vector3.up * 2f;
        }
        void Die()
        {
            Enter(State.Dead);
            Play(hDie, 0.1f, true);
            if (body != null) body.enabled = false;
            Died?.Invoke(this);
        }

        void Update()
        {
            stateTime += Time.deltaTime;
            Transform player = DragonSpawner.Player;
            if (state == State.Dead)
            {
                float t = stateTime - deathAnimTime;
                if (t > 0f) transform.localScale = baseScale * Mathf.Clamp01(1f - t / shrinkTime);
                if (t >= shrinkTime) Destroy(gameObject);
                return;
            }
            float dist = float.MaxValue;
            Vector3 toPlayer = Vector3.zero;
            if (player != null)
            {
                toPlayer = player.position - transform.position;
                toPlayer.y = 0f;
                dist = toPlayer.magnitude;
            }
            switch (state)
            {
                case State.Idle:
                    Play(hIdle);
                    if (dist < detectRadius || aggro) { StartAlert(); break; }
                    if (Time.time > nextWander) PickWander();
                    break;
                case State.Wander:
                    Play(hWalk);
                    if (dist < detectRadius || aggro) { StartAlert(); break; }
                    if (MoveTowards(wanderTarget, walkSpeed) < 0.5f || stateTime > 10f)
                    {
                        Enter(State.Idle);
                        nextWander = Time.time + Random.Range(3f, 7f);
                    }
                    break;
                case State.Alert:
                    Face(toPlayer);
                    if (AnimDone(hScream, 3f)) Enter(State.Chase);
                    break;
                case State.Chase:
                    if (player == null) { Enter(State.Idle); break; }
                    if (dist > loseRadius && !aggro) { Enter(State.Idle); break; }
                    if (dist <= attackRange)
                    {
                        Face(toPlayer);
                        if (Time.time - lastAttack >= attackCooldown) StartAttack();
                        else Play(hIdle);
                    }
                    else
                    {
                        Play(hRun);
                        MoveTowards(player.position, runSpeed, attackRange * 0.9f);
                    }
                    if (dist > loseRadius) aggro = false;
                    break;
                case State.Attack:
                    Face(toPlayer, 0.35f);
                    if (!damageDone && AttackProgress() >= damageMoment)
                    {
                        damageDone = true;
                        if (dist <= attackRange + 0.75f)
                        {
                            Debug.Log($"[Dragon] {name} ataca al jugador (-{damage})");
                            PlayerDamaged?.Invoke(this, damage);
                        }
                    }
                    if (AnimDone(currentAttack, 4f)) Enter(State.Chase);
                    break;
                case State.Hit:
                    if (AnimDone(hHit, 1.5f)) Enter(State.Chase);
                    break;
            }
            SnapToGround();
        }
        float AttackProgress()
        {
            if (anim == null) return stateTime;
            var info = anim.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash != currentAttack) return 0f;
            return info.normalizedTime;
        }
        void StartAlert()
        {
            aggro = true;
            if (hScream == 0) { Enter(State.Chase); return; }
            Enter(State.Alert);
            Play(hScream, 0.2f, true);
        }
        void StartAttack()
        {
            lastAttack = Time.time;
            damageDone = false;
            currentAttack = hAttacks.Length > 0 ? hAttacks[Random.Range(0, hAttacks.Length)] : hIdle;
            Enter(State.Attack);
            Play(currentAttack, 0.15f, true);
        }
        void PickWander()
        {
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            wanderTarget = transform.position + new Vector3(r.x, 0f, r.y);
            Enter(State.Wander);
        }

        float MoveTowards(Vector3 target, float speed, float stopAt = 0f)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            Face(d);
            if (dist <= stopAt) return dist;
            float facing = Vector3.Dot(transform.forward, d / Mathf.Max(dist, 0.001f));
            float step = Mathf.Min(speed * Time.deltaTime * Mathf.Clamp01(facing + 0.3f), dist - stopAt);
            transform.position += transform.forward * Mathf.Max(0f, step);
            return dist;
        }
        void Face(Vector3 dir, float speedMul = 1f)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion want = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * speedMul * Time.deltaTime);
        }
        void SnapToGround()
        {
            if (DragonSpawner.TryGround(transform.position + Vector3.up * 3f, 8f, out Vector3 p, out _))
                transform.position = new Vector3(transform.position.x, Mathf.Lerp(transform.position.y, p.y, 1f - Mathf.Exp(-Time.deltaTime * 12f)), transform.position.z);
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange > 0 ? attackRange : 3f);
        }
    }

    public class DamageText : MonoBehaviour
    {
        const float Life = 1.1f;
        TMPro.TextMeshPro text;
        Vector3 velocity;
        Color color;
        float t, baseScale;

        public static void Spawn(Vector3 pos, int amount, bool kill)
        {
            var go = new GameObject("Damage " + amount);
            go.transform.position = pos + Random.insideUnitSphere * 0.25f;
            var d = go.AddComponent<DamageText>();
            d.text = go.AddComponent<TMPro.TextMeshPro>();
            d.text.text = amount.ToString();
            d.text.alignment = TMPro.TextAlignmentOptions.Center;
            d.text.fontStyle = TMPro.FontStyles.Bold;
            d.text.fontSize = Mathf.Lerp(3f, 6f, Mathf.InverseLerp(5f, 40f, amount));
            d.text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            d.text.outlineWidth = 0.25f;
            d.text.outlineColor = Color.black;
            d.color = kill ? new Color(1f, 0.25f, 0.2f) : amount >= 25 ? new Color(1f, 0.8f, 0.2f) : Color.white;
            d.text.color = d.color;
            d.velocity = Vector3.up * 1.4f + Random.insideUnitSphere * 0.3f;
            d.baseScale = 1f;
            var cam = DragonSpawner.Player;
            if (cam != null) d.baseScale = Mathf.Clamp(Vector3.Distance(cam.position, pos) / 6f, 0.6f, 3f);
            d.Face();
        }

        void Face()
        {
            var cam = DragonSpawner.Player;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.position);
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            float k = t / Life;
            if (k >= 1f) { Destroy(gameObject); return; }
            transform.position += velocity * Time.deltaTime;
            velocity *= 1f - Mathf.Clamp01(Time.deltaTime * 2.5f);
            float pop = k < 0.15f ? Mathf.Lerp(0.4f, 1.3f, k / 0.15f) : Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((k - 0.15f) / 0.15f));
            transform.localScale = Vector3.one * baseScale * pop;
            var c = color;
            c.a = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            text.color = c;
            Face();
        }
    }
}
