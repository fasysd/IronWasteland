using UnityEngine;

namespace IronWasteland.Stages
{
    /// <summary>
    /// Cụm Nấm Mẹ định kỳ sinh thêm Nấm Độc Gai Thạch (docs/ManChoi.md, ải 2-2).
    /// Gắn lên chính cụm nấm: khi cụm bị phá hủy thì ngừng sinh.
    /// </summary>
    [RequireComponent(typeof(IronWasteland.Enemies.EnemyBrain))]
    public class NestSpawner : MonoBehaviour
    {
        [SerializeField] private IronWasteland.Enemies.EnemyBrain spawnPrefab;
        [SerializeField, Min(1f)] private float interval = 8f;
        [SerializeField, Min(1)] private int countPerTick = 1;
        [SerializeField, Min(0.5f)] private float radius = 2f;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private bool logEvents;

        private IronWasteland.Enemies.EnemyBrain m_Host;
        private float m_Timer;

        public float Interval => interval;

        private void Awake()
        {
            m_Host = GetComponent<IronWasteland.Enemies.EnemyBrain>();
            if (spawner == null) spawner = FindAnyObjectByType<EnemySpawner>();
        }

        private void Update()
        {
            if (spawnPrefab == null || spawner == null || m_Host == null || !m_Host.IsAlive) return;

            m_Timer += Time.deltaTime;
            if (m_Timer < interval) return;

            m_Timer -= interval;
            for (int i = 0; i < countPerTick; i++)
            {
                Vector2 position = (Vector2)transform.position + Random.insideUnitCircle * radius;
                if (spawner.Spawn(spawnPrefab, position) != null && logEvents)
                    Debug.Log($"[NestSpawner] {name} sinh thêm quái tại {position}.", this);
            }
        }
    }
}
