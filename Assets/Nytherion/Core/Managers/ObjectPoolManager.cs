using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Nytherion.Core.Data;

namespace Nytherion.Core.Managers
{
    public class ObjectPoolManager : BaseManager
    {
        public static ObjectPoolManager Instance { get; private set; }

        [System.Serializable]
        public class Pool
        {
            public string tag;
            public GameObject prefab;
            public int size;
        }
        public List<Pool> pools;
        public Dictionary<string, Queue<GameObject>> poolDictionary;

        public const int DefaultPrewarmPerFrame = 3;

        private struct PrewarmRequest
        {
            public GameObject Prefab;
            public int TargetTotalCount;
            public int MaxPerFrame;
        }

        private Dictionary<string, Transform> poolRoots;
        private Dictionary<string, Transform> categoryRoots;
        private Dictionary<GameObject, string> instancePoolTags;
        private Dictionary<string, Pool> poolConfigurations;
        private Dictionary<string, int> poolTotalCounts;
        private Dictionary<string, int> fallbackInstantiateCounts;
        private HashSet<GameObject> pooledInstances;
        private Transform inactivePrewarmHolder;
        private readonly Dictionary<string, PrewarmRequest> prewarmRequests = new Dictionary<string, PrewarmRequest>();
        private readonly List<string> prewarmOrder = new List<string>();

        private IObjectResolver container;

        public bool HasPendingPrewarm => prewarmOrder.Count > 0;

        [Inject]
        public void Construct(IObjectResolver container)
        {
            this.container = container;
        }

        protected override void Awake()
        {
            // Resolve 중에는 UI 의존성이 있는 풀 오브젝트를 생성하지 않는다.
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        private void Start()
        {
            if (Instance == this && autoInitializeOnAwake)
            {
                Initialize();
            }
        }

        protected override void OnInitializeInternal()
        {
            poolDictionary = new Dictionary<string, Queue<GameObject>>();
            poolRoots = new Dictionary<string, Transform>();
            categoryRoots = new Dictionary<string, Transform>();
            instancePoolTags = new Dictionary<GameObject, string>();
            poolConfigurations = new Dictionary<string, Pool>();
            poolTotalCounts = new Dictionary<string, int>();
            fallbackInstantiateCounts = new Dictionary<string, int>();
            pooledInstances = new HashSet<GameObject>();

            if (pools == null)
            {
                pools = new List<Pool>();
            }

            foreach (Pool pool in pools)
            {
                if (pool.prefab == null) continue;
                CreateNewPool(pool.tag, pool.prefab, pool.size);
            }
        }

        private void Update()
        {
            if (prewarmOrder.Count > 0)
            {
                StepPrewarm();
            }
        }

        protected override void OnDestroy()
        {
            prewarmRequests.Clear();
            prewarmOrder.Clear();
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnDestroy();
        }

        /// <summary>
        /// 지정한 프리팹의 풀 총 개수(대기 중 + 사용 중)가 targetTotalCount에 도달할 때까지
        /// 부족분만 여러 프레임에 나눠 미리 생성합니다.
        /// 같은 프리팹을 다시 요청하면 더 큰 목표만 반영하며 중복 생성하지 않습니다.
        /// </summary>
        public void PrewarmPool(GameObject prefab, int targetTotalCount, int maxPerFrame = DefaultPrewarmPerFrame)
        {
            if (this == null || prefab == null || targetTotalCount <= 0) return;

            string tag = prefab.name;
            int clampedPerFrame = Mathf.Max(1, maxPerFrame);

            // 초기화 전(DI Resolve/로드 단계)에는 Initialize나 풀 구조를 미리 만들지 않고 요청만 보관합니다.
            if (poolDictionary != null)
            {
                EnsurePoolStructure(tag, prefab);
                if (GetPoolTotalCount(tag) >= targetTotalCount) return;
            }

            if (prewarmRequests.TryGetValue(tag, out PrewarmRequest existing))
            {
                if (targetTotalCount > existing.TargetTotalCount || clampedPerFrame > existing.MaxPerFrame)
                {
                    existing.TargetTotalCount = Mathf.Max(existing.TargetTotalCount, targetTotalCount);
                    existing.MaxPerFrame = Mathf.Max(existing.MaxPerFrame, clampedPerFrame);
                    prewarmRequests[tag] = existing;
                }
                return;
            }

            prewarmRequests[tag] = new PrewarmRequest
            {
                Prefab = prefab,
                TargetTotalCount = targetTotalCount,
                MaxPerFrame = clampedPerFrame
            };
            prewarmOrder.Add(tag);
        }

        /// <summary>
        /// 대기 중인 미리 채우기 요청을 1프레임 분량만큼 진행합니다. (런타임 Update 및 편집 모드 검증 공용)
        /// </summary>
        public int StepPrewarm(int? overrideBudget = null)
        {
            if (this == null || poolDictionary == null || prewarmOrder.Count == 0) return 0;

            int frameBudget = overrideBudget.HasValue ? Mathf.Max(0, overrideBudget.Value) : DefaultPrewarmPerFrame;
            if (frameBudget <= 0) return 0;

            int createdThisStep = 0;
            int index = 0;
            while (index < prewarmOrder.Count && createdThisStep < frameBudget)
            {
                string tag = prewarmOrder[index];
                if (!prewarmRequests.TryGetValue(tag, out PrewarmRequest req) || req.Prefab == null)
                {
                    prewarmRequests.Remove(tag);
                    prewarmOrder.RemoveAt(index);
                    continue;
                }

                EnsurePoolStructure(tag, req.Prefab);

                int currentTotal = GetPoolTotalCount(tag);
                if (currentTotal >= req.TargetTotalCount)
                {
                    prewarmRequests.Remove(tag);
                    prewarmOrder.RemoveAt(index);
                    continue;
                }

                int remainingForTag = req.TargetTotalCount - currentTotal;
                int allowedForTag = Mathf.Min(req.MaxPerFrame, frameBudget - createdThisStep);
                int toCreate = Mathf.Min(remainingForTag, allowedForTag);

                if (poolRoots.TryGetValue(tag, out Transform root) && poolDictionary.TryGetValue(tag, out Queue<GameObject> queue))
                {
                    for (int i = 0; i < toCreate; i++)
                    {
                        GameObject obj = InstantiateInactiveForPool(req.Prefab, root);
                        if (obj == null) break;
                        instancePoolTags[obj] = tag;
                        if (pooledInstances.Add(obj))
                        {
                            queue.Enqueue(obj);
                        }
                        poolTotalCounts[tag] = GetPoolTotalCount(tag) + 1;
                        createdThisStep++;
                    }
                }

                if (GetPoolTotalCount(tag) >= req.TargetTotalCount)
                {
                    prewarmRequests.Remove(tag);
                    prewarmOrder.RemoveAt(index);
                }
                else
                {
                    index++;
                }
            }

            return createdThisStep;
        }

        public int GetPoolTotalCount(string tag)
        {
            if (string.IsNullOrEmpty(tag) || poolTotalCounts == null) return 0;
            return poolTotalCounts.TryGetValue(tag, out int total) ? total : 0;
        }

        public int GetPoolAvailableCount(string tag)
        {
            if (string.IsNullOrEmpty(tag) || poolDictionary == null) return 0;
            return poolDictionary.TryGetValue(tag, out Queue<GameObject> queue) ? queue.Count : 0;
        }

        public int GetFallbackInstantiateCount(string tag)
        {
            if (string.IsNullOrEmpty(tag) || fallbackInstantiateCounts == null) return 0;
            return fallbackInstantiateCounts.TryGetValue(tag, out int count) ? count : 0;
        }

        public void ResetFallbackInstantiateCounts()
        {
            fallbackInstantiateCounts?.Clear();
        }

        private Transform EnsureInactivePrewarmHolder()
        {
            if (inactivePrewarmHolder != null) return inactivePrewarmHolder;
            GameObject holderObj = new GameObject("[PrewarmHolder]");
            holderObj.SetActive(false);
            holderObj.transform.SetParent(transform, false);
            inactivePrewarmHolder = holderObj.transform;
            return inactivePrewarmHolder;
        }

        private GameObject InstantiateInactiveForPool(GameObject prefab, Transform poolRoot)
        {
            if (prefab == null) return null;
            // 비활성 홀더 아래에서 생성해 OnEnable·소리·이펙트·자동 반환 타이머가 발동하지 않게 합니다.
            Transform holder = EnsureInactivePrewarmHolder();
            GameObject obj = container != null ? container.Instantiate(prefab, holder) : Instantiate(prefab, holder);
            obj.SetActive(false);
            if (poolRoot != null)
            {
                obj.transform.SetParent(poolRoot, false);
            }
            return obj;
        }

        private void EnsurePoolStructure(string tag, GameObject prefab)
        {
            if (poolDictionary.ContainsKey(tag)) return;

            Transform categoryRoot = GetCategoryRoot(prefab.name);
            GameObject rootObj = new GameObject($"[Pool] {tag}");
            rootObj.transform.SetParent(categoryRoot);
            poolRoots.Add(tag, rootObj.transform);

            Pool configuration = pools.Find(p => p.tag == tag);
            if (configuration == null)
            {
                configuration = new Pool { tag = tag, prefab = prefab, size = 0 };
                pools.Add(configuration);
            }
            poolConfigurations.Add(tag, configuration);
            poolDictionary.Add(tag, new Queue<GameObject>());
            poolTotalCounts[tag] = 0;
        }

        public GameObject SpawnFromPool(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            return SpawnFromPool(prefab, position, rotation, 10);
        }

        public GameObject SpawnFromPool(GameObject prefab, Vector3 position, Quaternion rotation, int initialSize)
        {
            if (prefab == null) return null;

            if (poolDictionary == null)
            {
                Initialize();
            }

            string tag = prefab.name;

            if (!poolDictionary.ContainsKey(tag))
            {
                CreateNewPool(tag, prefab, Mathf.Max(1, initialSize));
            }

            return SpawnFromPool(tag, position, rotation);
        }

        private Transform GetCategoryRoot(string prefabName)
        {
            string category = "Etc";
            
            if (prefabName.StartsWith("Player_")) category = "Player";
            else if (prefabName.StartsWith("Enemy_")) category = "Enemy";
            else if (prefabName.StartsWith("Effect_") || prefabName.EndsWith("VFX")) category = "VFX";
            else if (prefabName.StartsWith("UI_")) category = "UI";
            else if (prefabName.StartsWith("Item_")) category = "Item";

            if (!categoryRoots.TryGetValue(category, out Transform categoryRoot))
            {
                GameObject catObj = new GameObject($"[Category] {category}");
                catObj.transform.SetParent(this.transform);
                categoryRoot = catObj.transform;
                categoryRoots.Add(category, categoryRoot);
            }

            return categoryRoot;
        }

        private void CreateNewPool(string tag, GameObject prefab, int size)
        {
            if (poolDictionary.ContainsKey(tag)) return;

            Transform categoryRoot = GetCategoryRoot(prefab.name);

            GameObject rootObj = new GameObject($"[Pool] {tag}");
            rootObj.transform.SetParent(categoryRoot);
            poolRoots.Add(tag, rootObj.transform);

            Queue<GameObject> objectPool = new Queue<GameObject>();
            for (int i = 0; i < size; i++)
            {
                GameObject obj = container != null ? container.Instantiate(prefab) : Instantiate(prefab);
                obj.transform.SetParent(rootObj.transform);
                obj.SetActive(false);
                instancePoolTags[obj] = tag;
                if (pooledInstances.Add(obj))
                {
                    objectPool.Enqueue(obj);
                }
            }

            // 설정 목록은 풀 생성 시 한 번만 찾고, 생성·확장 시에는 태그로 바로 조회한다.
            Pool configuration = pools.Find(p => p.tag == tag);
            if (configuration == null)
            {
                configuration = new Pool { tag = tag, prefab = prefab, size = size };
                pools.Add(configuration);
            }
            poolConfigurations.Add(tag, configuration);
            
            poolDictionary.Add(tag, objectPool);
            poolTotalCounts[tag] = size;
        }

        public GameObject SpawnFromPool(string tag, Vector3 position, Quaternion rotation)
        {
            if (poolDictionary == null)
            {
                Initialize();
            }

            if (!poolDictionary.TryGetValue(tag, out Queue<GameObject> queue))
            {
                Debug.LogWarning($"Pool with tag '{tag}' doesn't exist.");
                return null;
            }

            poolConfigurations.TryGetValue(tag, out Pool pool);
            Vector3 originalScale = Vector3.one;
            if (pool != null && pool.prefab != null)
            {
                originalScale = pool.prefab.transform.localScale;
            }

            if (queue.Count == 0)
            {
                if (pool != null && pool.prefab != null)
                {
                    GameObject newObj = container != null ? container.Instantiate(pool.prefab) : Instantiate(pool.prefab);
                    instancePoolTags[newObj] = tag;
                    poolTotalCounts[tag] = GetPoolTotalCount(tag) + 1;
                    fallbackInstantiateCounts[tag] = GetFallbackInstantiateCount(tag) + 1;
                    
                    if (poolRoots.TryGetValue(tag, out Transform root))
                    {
                        newObj.transform.SetParent(root);
                    }
                    
                    newObj.transform.position = position;
                    newObj.transform.rotation = rotation;
                    newObj.transform.localScale = originalScale;
                    newObj.SetActive(true);
                    return newObj;
                }
                return null;
            }

            GameObject obj = queue.Dequeue();
            pooledInstances.Remove(obj);
            obj.transform.position = position;
            obj.transform.rotation = rotation;
            obj.transform.localScale = originalScale;
            obj.SetActive(true);
            return obj;
        }

        public bool TryGetPoolTag(GameObject instance, out string tag)
        {
            tag = null;
            return instance != null && instancePoolTags != null && instancePoolTags.TryGetValue(instance, out tag);
        }

        public void ReturnToPool(string tag, GameObject objectToReturn)
        {
            if (objectToReturn == null) return;

            if (poolDictionary == null)
            {
                Initialize();
            }

            if (instancePoolTags != null && instancePoolTags.TryGetValue(objectToReturn, out string registeredTag))
            {
                tag = registeredTag;
            }

            if (!poolDictionary.ContainsKey(tag))
            {
                Destroy(objectToReturn);
                return;
            }

            if (!pooledInstances.Add(objectToReturn))
            {
                return;
            }

            objectToReturn.SetActive(false);

            if (poolRoots.TryGetValue(tag, out Transform root))
            {
                objectToReturn.transform.SetParent(root);
            }
            else
            {
                objectToReturn.transform.SetParent(null);
            }

            poolDictionary[tag].Enqueue(objectToReturn);
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            // ObjectPoolManager는 저장할 데이터가 없음 (런타임 풀 관리)
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            // ObjectPoolManager는 로드할 데이터가 없음 (런타임 풀 관리)
        }
    }
}
