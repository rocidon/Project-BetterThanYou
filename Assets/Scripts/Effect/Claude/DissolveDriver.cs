using UnityEngine;

namespace ClaudeScript
{
    // 모델을 Dissolve로 생겨나게(또는 사라지게) 하는 범용 연출 (2026-12-27, claude/FieldItemAppearEffectRequest.md)
    // 이 오브젝트 아래의 MeshRenderer·SkinnedMeshRenderer 머티리얼을 Dissolve 머티리얼 사본으로 바꿔 끼우고,
    // Progress(0 = 안 보임, 1 = 다 보임)에 따라 월드 아래쪽부터 보이게 한다. End에서 원래 머티리얼로 되돌린다.
    // 셰이더: Shader Graphs/URP Dissolve/Dissolve_Direction_Metallic (Assets/VFX/ShaderGraph_Dissolve), 월드 기준, 방향 아래(-Y).
    //   이 설정에서 _DissolveOffest.y(렌더러 원점 기준 높이)보다 아래만 보인다.
    // 원래 머티리얼(URP Lit)의 기본 텍스처·색은 이름이 같아 그대로 쓰고, 노멀 맵·금속·매끄러움·Tiling은 옮긴다.
    // 생겨남 = SetProgress 0 → 1, 사라짐 = 1 → 0 (위에서부터 사라진다).
    public class DissolveDriver : MonoBehaviour
    {
        [Tooltip("Dissolve_Direction_Metallic 셰이더의 머티리얼. 테두리 색·폭·노이즈는 이 머티리얼 값을 쓴다")]
        [SerializeField] private Material dissolveTemplate;
        [Tooltip("모델 위·아래로 더 쓸어 가는 거리(m). 테두리가 다 지나가도록 여유를 준다")]
        [SerializeField] private float edgeMargin = 0.2f;

        private static readonly int OffsetId = Shader.PropertyToID("_DissolveOffest");

        private Renderer[] renderers;
        private Material[][] originals;
        private Material[][] dissolves;
        private bool active;
        private bool rebuild; // SetTemplate로 템플릿이 바뀜 → 다음 Begin에서 사본을 다시 만든다

        public bool IsActive { get { return active; } }

        // 실행 중 AddComponent로 붙인 뒤 템플릿을 넣는다 (2026-12-27, claude/WeaponBreakDissolveRequest.md 요청 1)
        // Begin() 전에 부른다. Begin() 뒤(연출 중)에 부르면 지금 연출은 그대로 두고 다음 Begin()부터 새 템플릿을 쓴다.
        public void SetTemplate(Material template)
        {
            if (template == dissolveTemplate)
            {
                return;
            }
            dissolveTemplate = template;
            rebuild = true;
        }

        public void Begin()
        {
            if (active || dissolveTemplate == null)
            {
                return;
            }

            if (renderers == null || rebuild)
            {
                DestroyInstances();
                Build();
                rebuild = false;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }
                originals[i] = renderers[i].sharedMaterials;
                renderers[i].sharedMaterials = dissolves[i];
            }
            active = true;
        }

        // progress: 0 = 안 보임, 1 = 다 보임
        public void SetProgress(float progress)
        {
            if (!active)
            {
                return;
            }

            bool hasBounds = false;
            Bounds bounds = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (!hasBounds)
                {
                    bounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            if (!hasBounds)
            {
                return;
            }

            float cut = Mathf.Lerp(bounds.min.y - edgeMargin, bounds.max.y + edgeMargin, Mathf.Clamp01(progress));
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }
                Vector4 offset = new Vector4(0f, cut - renderers[i].transform.position.y, 0f, 0f);
                Material[] mats = dissolves[i];
                for (int m = 0; m < mats.Length; m++)
                {
                    mats[m].SetVector(OffsetId, offset);
                }
            }
        }

        public void End()
        {
            if (!active)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && originals[i] != null)
                {
                    renderers[i].sharedMaterials = originals[i];
                }
            }
            active = false;
        }

        // 머티리얼 사본은 한 번만 만들고 다시 쓴다 (Pool 재사용 대비)
        private void Build()
        {
            System.Collections.Generic.List<Renderer> list = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer)
                {
                    list.Add(r);
                }
            }
            renderers = list.ToArray();
            originals = new Material[renderers.Length][];
            dissolves = new Material[renderers.Length][];

            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] src = renderers[i].sharedMaterials;
                Material[] dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    dst[m] = CreateDissolveMaterial(src[m]);
                }
                dissolves[i] = dst;
            }
        }

        private Material CreateDissolveMaterial(Material source)
        {
            Material mat = new Material(dissolveTemplate);
            mat.name = dissolveTemplate.name + "_" + (source != null ? source.name : "none");
            if (source == null)
            {
                return mat;
            }

            CopyTexture(source, "_BaseMap", mat, "_BaseMap");
            CopyColor(source, "_BaseColor", mat, "_BaseColor");
            CopyTexture(source, "_BumpMap", mat, "_NormalMap");
            CopyFloat(source, "_BumpScale", mat, "_NormalScale");
            CopyFloat(source, "_Metallic", mat, "_Metallic");
            CopyFloat(source, "_Smoothness", mat, "_Smoothness");
            if (source.HasProperty("_BaseMap"))
            {
                Vector2 tiling = source.GetTextureScale("_BaseMap");
                Vector2 offset = source.GetTextureOffset("_BaseMap");
                if (mat.HasProperty("_Tiling")) mat.SetVector("_Tiling", new Vector4(tiling.x, tiling.y, 0f, 0f));
                if (mat.HasProperty("_Offest")) mat.SetVector("_Offest", new Vector4(offset.x, offset.y, 0f, 0f));
            }
            return mat;
        }

        private static void CopyTexture(Material from, string fromName, Material to, string toName)
        {
            if (from.HasProperty(fromName) && to.HasProperty(toName))
            {
                to.SetTexture(toName, from.GetTexture(fromName));
            }
        }

        private static void CopyColor(Material from, string fromName, Material to, string toName)
        {
            if (from.HasProperty(fromName) && to.HasProperty(toName))
            {
                to.SetColor(toName, from.GetColor(fromName));
            }
        }

        private static void CopyFloat(Material from, string fromName, Material to, string toName)
        {
            if (from.HasProperty(fromName) && to.HasProperty(toName))
            {
                to.SetFloat(toName, from.GetFloat(fromName));
            }
        }

        private void OnDisable()
        {
            End();
        }

        private void OnDestroy()
        {
            End();
            DestroyInstances();
        }

        private void DestroyInstances()
        {
            if (dissolves == null)
            {
                return;
            }
            for (int i = 0; i < dissolves.Length; i++)
            {
                if (dissolves[i] == null) continue;
                for (int m = 0; m < dissolves[i].Length; m++)
                {
                    if (dissolves[i][m] != null) Destroy(dissolves[i][m]);
                }
            }
            dissolves = null;
        }
    }
}
