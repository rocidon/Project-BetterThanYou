using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템 등장·존재 연출 확인용 (ItemPreview Scene 전용, 2026-12-27).
    /// 네트워크 없이 Pickup Prefab 복사본을 줄지어 놓고, 등장 Dissolve → 회전하며 존재 → 숨김을 반복한다.
    /// - Pickup 루트의 스크립트(NetworkObject, Pickup, FieldItemAppear)와 Visual의 FieldItemAppearDissolve는 꺼 둔다.
    ///   네트워크가 없으면 FieldItemAppear 진행도가 항상 1이라, FieldItemAppearDissolve가 연출을 끄기 때문이다.
    /// - 연출은 Visual의 DissolveDriver를 직접 움직인다. 회전은 PickupSpinner가 그대로 한다.
    /// - Prefab과 기존 스크립트는 바꾸지 않는다. 게임에서는 쓰지 않는다.
    /// </summary>
    public class ItemAppearPreview : MonoBehaviour
    {
        [System.Serializable]
        public class Row
        {
            public string label = "Row";
            public GameObject[] prefabs;
            public Vector3 start = Vector3.zero;   // 첫 Pickup 위치(이 오브젝트 기준). 마커와 같이 바닥 + 1
            public Vector3 step = new Vector3(2f, 0f, 0f);
        }

        [SerializeField] private Row[] rows;

        [Tooltip("등장 Dissolve 길이(초). 게임은 FieldItemAppear.appearDuration 1초")]
        [SerializeField] private float appearDuration = 1f;
        [Tooltip("등장 뒤 회전하며 보여 주는 시간(초)")]
        [SerializeField] private float holdDuration = 5f;
        [Tooltip("다음 등장 전 숨겨 두는 시간(초)")]
        [SerializeField] private float hiddenDuration = 0.5f;

        private readonly List<DissolveDriver> drivers = new List<DissolveDriver>();
        private float cycleTime;

        private void Start()
        {
            // 꺼진 묶음 아래에 만들어, 네트워크 스크립트가 깨어나기 전에 끈다
            var holder = new GameObject("Instances");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);

            if (rows != null)
            {
                foreach (var row in rows)
                {
                    if (row == null || row.prefabs == null) continue;
                    for (int i = 0; i < row.prefabs.Length; i++)
                    {
                        var prefab = row.prefabs[i];
                        if (prefab == null) continue;
                        var go = Instantiate(prefab, holder.transform);
                        go.name = prefab.name;
                        go.transform.localPosition = row.start + row.step * i;
                        go.transform.localRotation = Quaternion.identity;
                        Prepare(go);
                    }
                }
            }

            holder.SetActive(true);
            cycleTime = 0f;
            Apply();
        }

        private void Prepare(GameObject go)
        {
            foreach (var behaviour in go.GetComponents<MonoBehaviour>())
            {
                behaviour.enabled = false; // NetworkObject, Pickup, FieldItemAppear
            }
            foreach (var col in go.GetComponents<Collider>())
            {
                col.enabled = false;
            }
            foreach (var link in go.GetComponentsInChildren<FieldItemAppearDissolve>(true))
            {
                link.enabled = false;
            }
            foreach (var driver in go.GetComponentsInChildren<DissolveDriver>(true))
            {
                drivers.Add(driver);
            }
        }

        private void Update()
        {
            cycleTime += Time.deltaTime;
            float cycle = Mathf.Max(0.01f, appearDuration + holdDuration + hiddenDuration);
            if (cycleTime >= cycle)
            {
                cycleTime -= cycle;
            }
        }

        private void LateUpdate()
        {
            Apply(); // PickupSpinner 회전 뒤에 적용 (FieldItemAppearDissolve와 같은 순서)
        }

        private void Apply()
        {
            float progress;
            if (cycleTime < appearDuration)
            {
                progress = appearDuration > 0f ? cycleTime / appearDuration : 1f;
            }
            else if (cycleTime < appearDuration + holdDuration)
            {
                progress = 1f;
            }
            else
            {
                progress = 0f; // 숨김
            }

            foreach (var driver in drivers)
            {
                if (driver == null) continue;
                if (progress < 1f)
                {
                    driver.Begin();
                    driver.SetProgress(progress);
                }
                else if (driver.IsActive)
                {
                    driver.End();
                }
            }
        }
    }
}
