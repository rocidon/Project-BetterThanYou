using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // Player 몸 색 (2026-12-29, Room 캐릭터 색 선택 claude/RoomColorRequest.md).
    // 색 번호 하나를 모든 화면에 동기화하고(서버만 씀), 각 화면이 몸 렌더러에 색을 덮어쓴다.
    // 재질 파일은 바꾸지 않는다(MaterialPropertyBlock). 두 Player가 같은 재질을 써도 각자 다른 색이 된다.
    // 서버: Spawn 때 PlayerColorSelection에서 이 Player 주인의 번호를 읽는다. 없으면 Host 0, Client 1.
    // 같은 색 허용 (2026-12-29 사용자 결정).
    public class PlayerBodyColor : NetworkBehaviour
    {
        private const int HostDefaultIndex = 0;
        private const int ClientDefaultIndex = 1;

        [SerializeField] private PlayerColorPalette palette;
        [SerializeField] private Renderer[] bodyRenderers; // 색을 바꿀 몸 렌더러 (Alpha_Surface). 관절은 넣지 않는다
        [SerializeField] private string colorProperty = "_BaseColor"; // URP Lit 기본 색

        private readonly NetworkVariable<int> colorIndex = new NetworkVariable<int>(-1,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private MaterialPropertyBlock block;
        private int colorPropertyId;

        public int ColorIndex { get { return colorIndex.Value; } }

        public override void OnNetworkSpawn()
        {
            colorPropertyId = Shader.PropertyToID(colorProperty);
            colorIndex.OnValueChanged += OnColorIndexChanged;

            if (IsServer)
            {
                int index;
                if (!PlayerColorSelection.TryGet(OwnerClientId, out index))
                {
                    index = IsOwnedByServer ? HostDefaultIndex : ClientDefaultIndex;
                }
                SetColorIndex(index);
            }

            Apply(colorIndex.Value);
        }

        public override void OnNetworkDespawn()
        {
            colorIndex.OnValueChanged -= OnColorIndexChanged;
        }

        // 서버: 색 번호를 바꾼다 (표 밖의 번호는 무시)
        public void SetColorIndex(int index)
        {
            if (!IsServer)
            {
                return;
            }

            if (palette != null && !palette.IsValidIndex(index))
            {
                Debug.LogWarning("[PlayerBodyColor] Color index " + index + " is out of the palette. Ignored.");
                return;
            }

            colorIndex.Value = index;
        }

        private void OnColorIndexChanged(int previous, int current)
        {
            Apply(current);
        }

        private void Apply(int index)
        {
            if (bodyRenderers == null || palette == null)
            {
                return;
            }

            Color color;
            bool hasColor = palette.TryGetColor(index, out color);
            if (block == null)
            {
                block = new MaterialPropertyBlock();
            }

            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Renderer target = bodyRenderers[i];
                if (target == null)
                {
                    continue;
                }

                target.GetPropertyBlock(block);
                if (hasColor)
                {
                    block.SetColor(colorPropertyId, color);
                }
                else
                {
                    block.Clear(); // 번호 없음: 재질 원래 색
                }
                target.SetPropertyBlock(block);
            }
        }
    }
}
