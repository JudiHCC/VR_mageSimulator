using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MagicTraining
{
    // Keeps N dragons alive around the player. Each time one dies, a new random one
    // appears at a random spot on the ground within spawnRadius of the player.
    public class DragonSpawner : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public GameObject prefab;
            [Tooltip("Controller sense transicions automàtiques (generat a Scripts/Enemies/Generated)")]
            public RuntimeAnimatorController aiController;
        }

        public Entry[] dragons;
        [Min(1)] public int aliveCount = 3;
        public float spawnRadius = 20f;
        public float minSpawnDistance = 8f;
        public float respawnDelay = 2f;
        public float dragonScale = 1f;
        public int dragonHealth = 3;

        // Escenes on el spawner es crea sol en fer Play si no n'hi ha cap a l'escena
        public static readonly string[] AutoScenes = { "BasicScene" };

        static Transform player;
        static Transform playerRoot;
        static readonly RaycastHit[] rayBuf = new RaycastHit[16];

        public static Transform Player
        {
            get
            {
                if (player == null)
                {
                    var cam = Camera.main;
                    if (cam == null) cam = FindFirstObjectByType<Camera>();
                    if (cam != null) { player = cam.transform; playerRoot = cam.transform.root; }
                }
                return player;
            }
        }

        // ---------- auto bootstrap (no need to touch the scene) ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            TryAutoCreate(SceneManager.GetActiveScene());
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryAutoCreate(s);

        static void TryAutoCreate(Scene s)
        {
            if (System.Array.IndexOf(AutoScenes, s.name) < 0) return;
            if (FindFirstObjectByType<DragonSpawner>() != null) return;
            var prefab = Resources.Load<GameObject>("DragonSpawner");
            if (prefab == null)
            {
                Debug.LogWarning("[Dragon] No trobo Resources/DragonSpawner.prefab. Fes Tools > Dragons > Rebuild spawner prefab.");
                return;
            }
            Instantiate(prefab).name = "DragonSpawner";
        }

        // ---------- spawning ----------

        IEnumerator Start()
        {
            // wait for the XR rig to settle
            yield return null;
            yield return null;
            for (int i = 0; i < aliveCount; i++) Spawn();
        }

        public DragonEnemy Spawn()
        {
            if (dragons == null || dragons.Length == 0 || Player == null) return null;
            var e = dragons[Random.Range(0, dragons.Length)];
            if (e == null || e.prefab == null) return null;
            if (!FindSpawnPoint(out Vector3 pos)) return null;

            var go = Instantiate(e.prefab, pos, Quaternion.identity);
            go.name = e.prefab.name + " Dragon";
            go.transform.localScale = e.prefab.transform.localScale * dragonScale;
            var d = go.AddComponent<DragonEnemy>();
            d.maxHealth = dragonHealth;
            d.Init(e.aiController);
            Vector3 look = Player.position - pos; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(look);
            d.Died += OnDragonDied;
            return d;
        }

        void OnDragonDied(DragonEnemy d)
        {
            d.Died -= OnDragonDied;
            StartCoroutine(RespawnLater());
        }

        IEnumerator RespawnLater()
        {
            yield return new WaitForSeconds(respawnDelay);
            for (int tries = 0; tries < 10; tries++)
            {
                if (Spawn() != null) yield break;
                yield return new WaitForSeconds(0.5f);
            }
        }

        bool FindSpawnPoint(out Vector3 pos)
        {
            Vector3 c = Player.position;
            float baseY = c.y;
            if (TryGround(c + Vector3.up * 2f, 50f, out Vector3 pg, out _)) baseY = pg.y;

            for (int i = 0; i < 40; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                float r = Random.Range(minSpawnDistance, spawnRadius);
                Vector3 p = new Vector3(c.x + dir.x * r, baseY + 30f, c.z + dir.y * r);
                if (!TryGround(p, 60f, out Vector3 g, out Vector3 n)) continue;
                if (n.y < 0.7f || Mathf.Abs(g.y - baseY) > 6f) continue;
                if (TooCloseToOthers(g, 5f)) continue;
                pos = g;
                return true;
            }
            pos = default;
            return false;
        }

        static bool TooCloseToOthers(Vector3 p, float minDist)
        {
            foreach (var d in FindObjectsByType<DragonEnemy>(FindObjectsSortMode.None))
                if ((d.transform.position - p).sqrMagnitude < minDist * minDist) return true;
            return false;
        }

        // Raycast down, ignoring dragons, the player rig and triggers.
        public static bool TryGround(Vector3 from, float maxDist, out Vector3 point, out Vector3 normal)
        {
            point = default; normal = Vector3.up;
            if (playerRoot == null) _ = Player;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, rayBuf, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = rayBuf[i];
                if (h.collider.GetComponentInParent<DragonEnemy>() != null) continue;
                if (playerRoot != null && h.collider.transform.IsChildOf(playerRoot)) continue;
                if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; found = true; }
            }
            return found;
        }

        void OnDrawGizmosSelected()
        {
            if (Player == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(Player.position, spawnRadius);
            Gizmos.DrawWireSphere(Player.position, minSpawnDistance);
        }
    }
}
