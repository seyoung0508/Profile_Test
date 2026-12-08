using System.Collections.Generic;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 단순 GameObject 풀. Opt.Pooling 이 꺼져 있으면(최적화 전) 매번 Instantiate/Destroy 한다.
    /// </summary>
    public sealed class Pool
    {
        readonly GameObject template;
        readonly Transform parent;
        readonly Stack<GameObject> free = new Stack<GameObject>();
        public readonly string Name;
        public int CreatedCount { get; private set; }
        public int ActiveCount { get; private set; }

        public Pool(string name, GameObject template, Transform parent, int prewarm)
        {
            Name = name;
            this.template = template;
            this.parent = parent;
            for (int i = 0; i < prewarm; i++)
            {
                var go = Create();
                go.SetActive(false);
                free.Push(go);
            }
        }

        GameObject Create()
        {
            var go = Object.Instantiate(template, parent);
            go.name = Name;
            var po = go.GetComponent<PooledObject>();
            if (po == null) po = go.AddComponent<PooledObject>();
            po.Owner = this;
            po.FromPool = true;
            CreatedCount++;
            return go;
        }

        public GameObject Spawn(Vector3 position, Quaternion rotation)
        {
#if PT_UNOPTIMIZED
            if (!Opt.Pooling)
            {
                // 최적화 전: 매번 새로 만들고 수명이 끝나면 Destroy -> GC 와 Instantiate 비용 발생
                var fresh = Object.Instantiate(template, position, rotation);
                var fpo = fresh.GetComponent<PooledObject>();
                if (fpo == null) fpo = fresh.AddComponent<PooledObject>();
                fpo.Owner = this;
                fpo.FromPool = false;
                fresh.SetActive(true);
                return fresh;
            }
#endif
            var go = free.Count > 0 ? free.Pop() : Create();
            if (go == null) go = Create(); // 씬 언로드 등으로 파괴된 경우 대비
            var t = go.transform;
            t.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            ActiveCount++;
            return go;
        }

        public void Despawn(GameObject go)
        {
            if (go == null) return;
            var po = go.GetComponent<PooledObject>();
            if (po == null || !po.FromPool || po.Owner != this)
            {
                Object.Destroy(go);
                return;
            }
            if (!go.activeSelf) return; // 이미 반환됨
            go.SetActive(false);
            if (go.transform.parent != parent) go.transform.SetParent(parent, false);
            free.Push(go);
            ActiveCount--;
        }
    }

    /// <summary>풀에서 나온 오브젝트 표식 + 선택적 자동 반환 타이머</summary>
    public sealed class PooledObject : MonoBehaviour
    {
        public Pool Owner;
        public bool FromPool;
        float despawnAt = -1f;

        public void DespawnAfter(float seconds) => despawnAt = Time.time + seconds;

        public void Despawn()
        {
            despawnAt = -1f;
            if (Owner != null) Owner.Despawn(gameObject);
            else Destroy(gameObject);
        }

        void OnDisable() => despawnAt = -1f;

        void Update()
        {
            if (despawnAt > 0f && Time.time >= despawnAt) Despawn();
        }
    }
}
