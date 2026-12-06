using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static MagicTraining.MagicFX;

namespace MagicTraining
{
    public class SpellTarget : MonoBehaviour
    {
        public string arenaName = "ArenaMagia";
        public Vector3 center;
        public float minDistance = 5f;
        public float maxDistance = 12f;
        public float minHeight = 2f;
        public float maxHeight = 4f;
        public float cooldown = 0.3f;
        public float minJump = 1.5f;
        public int hits;
        Vector3 baseScale;
        float lastHit = -10f, popT = 1f;
        Rigidbody rb;
        float tiltX, tiltZ;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            AttachToNamed();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        static void OnSceneLoaded(Scene s, LoadSceneMode m) => AttachToNamed();
        static void AttachToNamed()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "Diana" && !t.name.StartsWith("Diana ")) continue;
                if (t.GetComponent<SpellTarget>() == null) t.gameObject.AddComponent<SpellTarget>();
            }
        }
        public static event System.Action<Collider, int> ColliderHit;

        public static void HitCollider(Collider c, int damage = 10)
        {
            if (c == null) return;
            ColliderHit?.Invoke(c, damage);
            var target = c.GetComponentInParent<SpellTarget>();
            if (target != null) target.Hit();
        }
        public static void HitArea(Vector3 point, float radius, int damage = 10)
        {
            foreach (var c in Physics.OverlapSphere(point, radius, ~0, QueryTriggerInteraction.Collide))
                HitCollider(c, damage);
        }
        void Awake()
        {
            baseScale = transform.localScale;
            rb = GetComponent<Rigidbody>();
            Vector3 e = transform.eulerAngles;
            tiltX = e.x;
            tiltZ = e.z;
            FindArenaCenter();
            FaceCenter();
        }
        void FindArenaCenter()
        {
            var arena = string.IsNullOrEmpty(arenaName) ? null : GameObject.Find(arenaName);
            if (arena == null) return;
            var rends = arena.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) { center = arena.transform.position; return; }
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            center = b.center;
        }
        Vector3 RandomPoint()
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(minDistance, maxDistance);
            return new Vector3(center.x + Mathf.Cos(a) * r, Random.Range(minHeight, maxHeight), center.z + Mathf.Sin(a) * r);
        }
        void FaceCenter()
        {
            Vector3 d = center - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(tiltX, yaw, tiltZ);
            transform.rotation = rot;
            if (rb != null) rb.rotation = rot;
        }
        public void Hit()
        {
            if (Time.time - lastHit < cooldown) return;
            lastHit = Time.time;
            hits++;
            Vector3 from = transform.position;
            Vector3 to = from;
            for (int i = 0; i < 10; i++)
            {
                to = RandomPoint();
                if (Vector3.Distance(to, from) >= minJump) break;
            }
            SpawnTeleportPoof(from, true);
            if (rb != null)
            {
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.position = to;
            }
            transform.position = to;
            FaceCenter();
            SpawnTeleportPoof(to, false);
            popT = 0f;
            transform.localScale = Vector3.zero;
        }
        void Update()
        {
            if (popT >= 1f) return;
            popT = Mathf.Min(1f, popT + Time.deltaTime / 0.25f);
            float k = popT - 1f;
            float e = 1f + 2.70158f * k * k * k + 1.70158f * k * k;
            transform.localScale = baseScale * e;
        }
        void OnDisable()
        {
            if (popT < 1f) { popT = 1f; transform.localScale = baseScale; }
        }
    }
}
