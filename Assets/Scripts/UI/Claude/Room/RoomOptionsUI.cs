using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Room의 판 수(1 / 3 / 5)와 색 선택, Room 모델의 몸 색. RoomSession을 읽고 요청만 보낸다
    /// (claude/RoomOptionsUIRequest.md).
    /// 판 수: Host만 누른다, 고른 것에 밑줄. 색: 각자 자기 색만, Client가 Ready면 잠긴다.
    /// </summary>
    public class RoomOptionsUI : MonoBehaviour
    {
        [Header("Rounds")]
        [SerializeField] private Button[] roundButtons;
        [SerializeField] private int[] roundValues = { 1, 3, 5 };
        [SerializeField] private RectTransform roundUnderline;
        [SerializeField] private Color roundSelectedColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Color roundIdleColor = new Color(0.62f, 0.72f, 0.8f, 0.7f);

        [Header("Color")]
        [SerializeField] private Button[] swatchButtons;   // 팔레트 순서
        [SerializeField] private Outline[] swatchOutlines; // 고른 색 표시
        [SerializeField] private CanvasGroup colorGroup;   // 잠그면 흐리게
        [SerializeField] private float lockedAlpha = 0.4f;

        [Header("Room models")]
        [SerializeField] private PlayerColorPalette palette;
        [SerializeField] private Renderer hostBody;
        [SerializeField] private Renderer hostJoints;
        [SerializeField] private Renderer guestBody;
        [SerializeField] private Renderer guestJoints;
        [SerializeField] private float jointShade = 0.55f; // 관절 = 몸 색 × 이 값

        private RoomSession session;
        private MaterialPropertyBlock block;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            for (int i = 0; roundButtons != null && i < roundButtons.Length; i++)
            {
                int value = i < roundValues.Length ? roundValues[i] : 3;
                if (roundButtons[i] != null) roundButtons[i].onClick.AddListener(() => OnRound(value));
            }
            for (int i = 0; swatchButtons != null && i < swatchButtons.Length; i++)
            {
                int index = i;
                if (swatchButtons[i] != null) swatchButtons[i].onClick.AddListener(() => OnSwatch(index));
            }
        }

        private void Update()
        {
            // RoomSession은 접속 뒤에 생기므로 매 프레임 찾는다 (RoomPlayersUI와 같은 방식)
            if (session == RoomSession.Instance) return;
            if (session != null) session.Changed -= Refresh;
            session = RoomSession.Instance;
            if (session != null) session.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Refresh;
        }

        private void Refresh()
        {
            bool has = session != null && session.IsSpawned;
            bool host = has && session.IsLocalHost;
            bool entering = has && session.IsEntering;

            // 판 수
            int bestOf = has ? session.BestOf : MatchSettings.DefaultBestOf;
            for (int i = 0; roundButtons != null && i < roundButtons.Length; i++)
            {
                if (roundButtons[i] == null) continue;
                roundButtons[i].interactable = host && !entering;
                bool selected = i < roundValues.Length && roundValues[i] == bestOf;
                var label = roundButtons[i].targetGraphic;
                if (label != null) label.color = selected ? roundSelectedColor : roundIdleColor;
                if (selected && roundUnderline != null)
                {
                    var p = roundUnderline.anchoredPosition;
                    p.x = ((RectTransform)roundButtons[i].transform).anchoredPosition.x;
                    roundUnderline.anchoredPosition = p;
                }
            }

            // 색
            int local = has ? session.LocalColor : 0;
            int count = has ? session.ColorCount : 0;
            bool locked = !has || entering || (!host && session.IsGuestReady);
            for (int i = 0; swatchButtons != null && i < swatchButtons.Length; i++)
            {
                if (swatchButtons[i] != null) swatchButtons[i].interactable = !locked && i < count;
                if (swatchOutlines != null && i < swatchOutlines.Length && swatchOutlines[i] != null) swatchOutlines[i].enabled = i == local;
            }
            if (colorGroup != null) colorGroup.alpha = locked && has ? lockedAlpha : 1f;

            // 모델 색
            if (has)
            {
                Paint(hostBody, hostJoints, session.HostColor);
                Paint(guestBody, guestJoints, session.GuestColor);
            }
        }

        private void Paint(Renderer body, Renderer joints, int colorIndex)
        {
            Color c;
            if (palette == null || !palette.TryGetColor(colorIndex, out c)) return;
            if (block == null) block = new MaterialPropertyBlock();
            if (body != null) { block.SetColor(BaseColorId, c); body.SetPropertyBlock(block); }
            if (joints != null)
            {
                var j = new Color(c.r * jointShade, c.g * jointShade, c.b * jointShade, c.a);
                block.SetColor(BaseColorId, j);
                joints.SetPropertyBlock(block);
            }
        }

        private void OnRound(int value)
        {
            if (session != null && session.IsLocalHost && !session.IsEntering) session.RequestChangeRounds(value);
        }

        private void OnSwatch(int index)
        {
            if (session != null) session.RequestSetColor(index);
        }
    }
}
