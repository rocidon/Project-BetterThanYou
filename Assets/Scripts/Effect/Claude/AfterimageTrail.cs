using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    // 글러브 스텝 잔상 (2026-12-27, claude/GloveStepAfterimageProposal.md)
    // 이펙트 Prefab 루트에 둔다. 무기 쪽 PlayerEffectSpawner가 스텝(IsStepping) 동안 BodySlot에 붙이고,
    // 스텝이 끝나면 EffectFade로 떼어 낸다(부모가 없어진다).
    // 붙어 있는 동안 interval마다 캐릭터 몸(SkinnedMeshRenderer)과 손 슬롯의 무기 모델(MeshRenderer)을
    // 그 순간 자세로 복사해 월드에 따로 남긴다. 잔상은 이 이펙트와 상관없이 ghostLifetime 동안 옅어지다 스스로 지워진다.
    // 화면마다 각자 만든다(네트워크 없음).
    public class AfterimageTrail : MonoBehaviour
    {
        [SerializeField] private Material ghostMaterial;
        [SerializeField] private float interval = 0.04f;      // 잔상을 남기는 간격 (초)
        [SerializeField] private float ghostLifetime = 0.25f; // 잔상 하나가 사라지는 시간 (초)
        [SerializeField] private string colorProperty = "_TintColor"; // ghostMaterial의 색 속성 (알파를 줄여 옅어지게 한다)
        [SerializeField] private bool includeWeaponModels = true;      // 손 슬롯의 무기 모델(글러브)도 복사
        [SerializeField] private string[] weaponSlotNames = { "RWeaponSlot", "LWeaponSlot" };

        private readonly List<SkinnedMeshRenderer> skinned = new List<SkinnedMeshRenderer>();
        private readonly List<MeshRenderer> weaponRenderers = new List<MeshRenderer>();
        private float timer;
        private bool found;

        private void Start()
        {
            FindTargets();
            timer = 0f; // 붙은 순간 한 장
        }

        private void Update()
        {
            // 떼어 내지면(스텝 끝) 더 남기지 않는다. 이미 나온 잔상은 스스로 사라진다
            if (transform.parent == null)
            {
                enabled = false;
                return;
            }

            if (!found)
            {
                return;
            }

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer += Mathf.Max(0.01f, interval);
                SpawnGhosts();
            }
        }

        // 붙은 Player에서 복사할 렌더러를 고른다.
        // BodySlot은 Player 루트 바로 아래, Animator는 형제 오브젝트(Y Bot)에 있으므로 루트까지 올라간 뒤 아래에서 찾는다.
        // 다른 이펙트·투사체 모델은 빼기 위해 몸은 Animator 아래의 SkinnedMeshRenderer만, 무기는 손 슬롯 아래 MeshRenderer만 고른다.
        private void FindTargets()
        {
            skinned.Clear();
            weaponRenderers.Clear();
            found = false;

            Transform root = transform.root;
            if (root == transform)
            {
                return;
            }

            Animator animator = root.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                return;
            }

            foreach (SkinnedMeshRenderer smr in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!IsEffect(smr.transform, root))
                {
                    skinned.Add(smr);
                }
            }

            if (includeWeaponModels)
            {
                foreach (Transform t in animator.GetComponentsInChildren<Transform>())
                {
                    if (System.Array.IndexOf(weaponSlotNames, t.name) < 0)
                    {
                        continue;
                    }

                    foreach (MeshRenderer mr in t.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!IsEffect(mr.transform, root) && mr.GetComponent<MeshFilter>() != null)
                        {
                            weaponRenderers.Add(mr);
                        }
                    }
                }
            }

            found = ghostMaterial != null && (skinned.Count > 0 || weaponRenderers.Count > 0);
        }

        // 이펙트 아래의 렌더러는 복사하지 않는다 (이펙트 Prefab 이름은 FX_로 시작한다)
        private static bool IsEffect(Transform t, Transform root)
        {
            for (Transform p = t; p != null && p != root; p = p.parent)
            {
                if (p.name.StartsWith("FX_") || p.GetComponent<AfterimageTrail>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void SpawnGhosts()
        {
            for (int i = 0; i < skinned.Count; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr == null || !smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null)
                {
                    continue;
                }

                Mesh mesh = new Mesh();
                smr.BakeMesh(mesh, true); // 크기까지 구운 메시라 잔상 크기는 1
                CreateGhost(mesh, true, smr.transform.position, smr.transform.rotation, Vector3.one);
            }

            for (int i = 0; i < weaponRenderers.Count; i++)
            {
                MeshRenderer mr = weaponRenderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy)
                {
                    continue;
                }

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                Transform t = mr.transform;
                CreateGhost(mf.sharedMesh, false, t.position, t.rotation, t.lossyScale);
            }
        }

        private void CreateGhost(Mesh mesh, bool ownsMesh, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            GameObject ghost = new GameObject("Afterimage");
            ghost.transform.SetPositionAndRotation(position, rotation);
            ghost.transform.localScale = scale;
            ghost.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer renderer = ghost.AddComponent<MeshRenderer>();
            Material[] materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = ghostMaterial;
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            AfterimageGhost fade = ghost.AddComponent<AfterimageGhost>();
            fade.Init(ghostLifetime, mesh, ownsMesh, colorProperty, ghostMaterial);
        }
    }

    // 잔상 하나. 색의 알파를 줄이며 옅어지다 지워진다. 복사한(구운) 메시는 같이 해제한다
    public class AfterimageGhost : MonoBehaviour
    {
        private float lifetime;
        private float age;
        private Mesh mesh;
        private bool ownsMesh;
        private int colorId;
        private Color baseColor = Color.white;
        private bool hasColor;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;

        public void Init(float lifetime, Mesh mesh, bool ownsMesh, string colorProperty, Material material)
        {
            this.lifetime = Mathf.Max(0.01f, lifetime);
            this.mesh = mesh;
            this.ownsMesh = ownsMesh;
            meshRenderer = GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();

            if (!string.IsNullOrEmpty(colorProperty) && material != null && material.HasProperty(colorProperty))
            {
                colorId = Shader.PropertyToID(colorProperty);
                baseColor = material.GetColor(colorId);
                hasColor = true;
            }
            Apply(1f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(age / lifetime);
            Apply(k);
            if (age >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        private void Apply(float k)
        {
            if (!hasColor || meshRenderer == null)
            {
                return;
            }

            Color c = baseColor;
            c.a = baseColor.a * k;
            meshRenderer.GetPropertyBlock(block);
            block.SetColor(colorId, c);
            meshRenderer.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (ownsMesh && mesh != null)
            {
                Destroy(mesh);
            }
        }
    }
}
