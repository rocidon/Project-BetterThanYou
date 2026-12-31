using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    /// <summary>
    /// Title 인트로 흐름 관리.
    /// ① 인트로 하나를 뽑아 재생 → ② UI 등장 → ③ BGM → ④ UI 연출(배경음 펄스) → ⑤ 방 생성/입장 가능.
    /// 아무 키로 Skip하면 바로 ⑤의 모습이 된다. 게임을 켠 뒤 처음 한 번만 재생하고,
    /// 다시 Title에 오면 직전 인트로의 마지막 장면으로 바로 시작한다.
    /// 다른 시스템의 코드는 부르지 않고, 오브젝트를 켜고 끄거나 값을 바꾸기만 한다.
    /// </summary>
    public class TitleIntroDirector : MonoBehaviour
    {
        [Tooltip("뽑을 인트로 목록. 뽑히지 않은 인트로는 꺼 둔다.")]
        [SerializeField] private TitleIntroSequence[] intros;

        [Tooltip("Title UI 묶음(TitlePanel)의 CanvasGroup. 인트로 동안 숨기고 막는다.")]
        [SerializeField] private CanvasGroup titlePanel;

        [SerializeField] private TitleUIFlyIn uiFlyIn;

        [Tooltip("Title BGM(SceneMusic). Scene에서는 꺼 두고, UI 등장과 함께 켠다.")]
        [SerializeField] private Behaviour sceneMusic;

        [Tooltip("④ UI 연출. 꺼 둔 채로 두고 마지막에 켠다.")]
        [SerializeField] private MusicPulse musicPulse;

        [Tooltip("Skip 안내 문구.")]
        [SerializeField] private CanvasGroup skipHint;
        [SerializeField] private float skipHintBlinkSpeed = 2.5f;

        // 게임을 켠 동안 유지된다 (Scene을 다시 열어도 남는다).
        private static bool hasPlayed;
        private static int lastIntroIndex = -1;

        // Domain Reload를 끈 에디터 설정에서도 Play마다 처음 상태로 시작하게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            hasPlayed = false;
            lastIntroIndex = -1;
        }

        private enum Phase { Intro, UI, Done }
        private Phase phase = Phase.Done;
        private TitleIntroSequence current;

        private void Awake()
        {
            if (sceneMusic != null) sceneMusic.enabled = false;
            if (musicPulse != null) musicPulse.enabled = false;

            int index = PickIntro();
            for (int i = 0; i < intros.Length; i++)
                if (intros[i] != null) intros[i].gameObject.SetActive(i == index);
            current = index >= 0 ? intros[index] : null;
            lastIntroIndex = index;
        }

        private void Start()
        {
            if (current == null) { Finish(); return; }

            if (hasPlayed)
            {
                current.JumpToEnd();
                ShowFinal();
                return;
            }

            SetPanel(0f, false);
            if (uiFlyIn != null) uiFlyIn.Hide();
            SetSkipHint(true);
            current.PlayFromStart();
            phase = Phase.Intro;
        }

        private int PickIntro()
        {
            if (intros == null || intros.Length == 0) return -1;
            if (hasPlayed && lastIntroIndex >= 0 && lastIntroIndex < intros.Length) return lastIntroIndex;
            return Random.Range(0, intros.Length);
        }

        private void Update()
        {
            if (phase == Phase.Done) return;

            if (SkipPressed())
            {
                current.JumpToEnd();
                ShowFinal();
                return;
            }

            if (phase == Phase.Intro && current.Time >= current.UiStartTime)
                StartUI();

            if (skipHint != null && skipHint.gameObject.activeSelf)
                skipHint.alpha = 0.45f + 0.35f * Mathf.Sin(UnityEngine.Time.unscaledTime * skipHintBlinkSpeed);
        }

        // ② UI 등장 + ③ BGM
        private void StartUI()
        {
            phase = Phase.UI;
            SetPanel(1f, false);
            StartMusic();
            if (uiFlyIn != null) uiFlyIn.Play(Finish);
            else Finish();
        }

        // Skip 또는 두 번째 입장: 바로 마지막 모습
        private void ShowFinal()
        {
            if (uiFlyIn != null) uiFlyIn.ShowImmediate();
            SetPanel(1f, false);
            Finish();
        }

        // ④ UI 연출 + ⑤ 방 생성/입장 가능
        private void Finish()
        {
            phase = Phase.Done;
            hasPlayed = true;
            SetSkipHint(false);
            StartMusic();
            if (musicPulse != null) musicPulse.enabled = true;
            // Skip에 쓴 입력이 같은 프레임에 버튼을 누르지 않도록 한 프레임 뒤에 연다.
            StartCoroutine(EnableInputNextFrame());
        }

        private System.Collections.IEnumerator EnableInputNextFrame()
        {
            yield return null;
            SetPanel(1f, true);
        }

        private void StartMusic()
        {
            if (sceneMusic != null && !sceneMusic.enabled) sceneMusic.enabled = true;
        }

        private void SetPanel(float alpha, bool interactable)
        {
            if (titlePanel == null) return;
            titlePanel.alpha = alpha;
            titlePanel.interactable = interactable;
            titlePanel.blocksRaycasts = interactable;
        }

        private void SetSkipHint(bool visible)
        {
            if (skipHint != null) skipHint.gameObject.SetActive(visible);
        }

        private static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
            return false;
        }
    }
}
