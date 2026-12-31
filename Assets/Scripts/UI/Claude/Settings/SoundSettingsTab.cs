using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 설정 창 SOUND 탭. 슬라이더를 움직이면 바로 GameSettings에 저장한다.
    /// 사운드 시스템이 아직 없어 값만 저장한다. 적용은 사운드 담당이 GameSettings를 읽어 한다(claude/SoundSystem.md).
    /// </summary>
    public class SoundSettingsTab : MonoBehaviour, ISettingsTab
    {
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TMP_Text masterValueText;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private TMP_Text musicValueText;
        [SerializeField] private Slider effectsSlider;
        [SerializeField] private TMP_Text effectsValueText;

        private void Awake()
        {
            if (masterSlider != null) masterSlider.onValueChanged.AddListener(OnMasterChanged);
            if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
            if (effectsSlider != null) effectsSlider.onValueChanged.AddListener(OnEffectsChanged);
        }

        public bool IsCapturingInput { get { return false; } }

        public void DiscardChanges() { }

        public void Refresh()
        {
            Show(masterSlider, masterValueText, GameSettings.MasterVolume);
            Show(musicSlider, musicValueText, GameSettings.MusicVolume);
            Show(effectsSlider, effectsValueText, GameSettings.EffectsVolume);
        }

        public void ResetToDefault()
        {
            GameSettings.MasterVolume = GameSettings.DefaultVolume;
            GameSettings.MusicVolume = GameSettings.DefaultVolume;
            GameSettings.EffectsVolume = GameSettings.DefaultVolume;
            Refresh();
        }

        private void OnMasterChanged(float value)
        {
            GameSettings.MasterVolume = value;
            SetText(masterValueText, value);
        }

        private void OnMusicChanged(float value)
        {
            GameSettings.MusicVolume = value;
            SetText(musicValueText, value);
        }

        private void OnEffectsChanged(float value)
        {
            GameSettings.EffectsVolume = value;
            SetText(effectsValueText, value);
        }

        private static void Show(Slider slider, TMP_Text text, float value)
        {
            if (slider != null) slider.SetValueWithoutNotify(value);
            SetText(text, value);
        }

        private static void SetText(TMP_Text text, float value)
        {
            if (text != null) text.text = Mathf.RoundToInt(value).ToString();
        }

        private void OnDestroy()
        {
            if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
            if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            if (effectsSlider != null) effectsSlider.onValueChanged.RemoveListener(OnEffectsChanged);
        }
    }
}
