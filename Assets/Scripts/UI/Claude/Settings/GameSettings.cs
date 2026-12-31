using System;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 설정 값 보관소. 설정 창(SettingsPanelUI)이 값을 바꾸고, 각 시스템(사운드, 카메라, Player 입력)은 값을 읽기만 한다.
    /// 값은 PlayerPrefs에 저장되어 게임을 다시 켜도 유지된다. 값이 바뀌면 Changed가 발행된다.
    /// 해상도·화면 모드는 Unity(Screen)가 직접 기억하므로 여기에 두지 않는다.
    /// </summary>
    public static class GameSettings
    {
        public const float DefaultVolume = 100f;
        public const float MinMouseSensitivity = 0.1f;
        public const float MaxMouseSensitivity = 3f;
        public const float DefaultMouseSensitivity = 1f;

        private const string MasterKey = "Settings.MasterVolume";
        private const string MusicKey = "Settings.MusicVolume";
        private const string EffectsKey = "Settings.EffectsVolume";
        private const string SensitivityKey = "Settings.MouseSensitivity";
        private const string KeyBindingKey = "Settings.KeyBindingOverrides";

        private static bool loaded;
        private static float masterVolume;
        private static float musicVolume;
        private static float effectsVolume;
        private static float mouseSensitivity;
        private static string keyBindingOverrides;

        /// <summary>어떤 값이든 바뀌면 발행된다. 구독한 쪽은 필요한 값을 다시 읽는다. 해제는 구독한 쪽이 맡는다.</summary>
        public static event Action Changed;

        /// <summary>전체 소리 크기 (0 ~ 100).</summary>
        public static float MasterVolume
        {
            get { EnsureLoaded(); return masterVolume; }
            set { SetFloat(ref masterVolume, Mathf.Clamp(value, 0f, 100f), MasterKey); }
        }

        /// <summary>배경 음악 크기 (0 ~ 100).</summary>
        public static float MusicVolume
        {
            get { EnsureLoaded(); return musicVolume; }
            set { SetFloat(ref musicVolume, Mathf.Clamp(value, 0f, 100f), MusicKey); }
        }

        /// <summary>효과음 크기 (0 ~ 100).</summary>
        public static float EffectsVolume
        {
            get { EnsureLoaded(); return effectsVolume; }
            set { SetFloat(ref effectsVolume, Mathf.Clamp(value, 0f, 100f), EffectsKey); }
        }

        /// <summary>마우스 감도 배율 (0.1 ~ 3.0, 기본 1.0). 카메라 쪽 기본 감도에 곱한다.</summary>
        public static float MouseSensitivity
        {
            get { EnsureLoaded(); return mouseSensitivity; }
            set { SetFloat(ref mouseSensitivity, Mathf.Clamp(value, MinMouseSensitivity, MaxMouseSensitivity), SensitivityKey); }
        }

        /// <summary>바뀐 키 정보 (Input System의 SaveBindingOverridesAsJson 결과). 바꾼 키가 없으면 빈 문자열.</summary>
        public static string KeyBindingOverrides
        {
            get { EnsureLoaded(); return keyBindingOverrides; }
            set
            {
                EnsureLoaded();
                string next = value ?? string.Empty;
                if (keyBindingOverrides == next) return;
                keyBindingOverrides = next;
                PlayerPrefs.SetString(KeyBindingKey, next);
                if (Changed != null) Changed();
            }
        }

        /// <summary>바뀐 값을 디스크에 기록한다. 설정 창을 닫을 때 부른다.</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        private static void SetFloat(ref float field, float next, string key)
        {
            EnsureLoaded();
            if (Mathf.Approximately(field, next)) return;
            field = next;
            PlayerPrefs.SetFloat(key, next);
            if (Changed != null) Changed();
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            masterVolume = Mathf.Clamp(PlayerPrefs.GetFloat(MasterKey, DefaultVolume), 0f, 100f);
            musicVolume = Mathf.Clamp(PlayerPrefs.GetFloat(MusicKey, DefaultVolume), 0f, 100f);
            effectsVolume = Mathf.Clamp(PlayerPrefs.GetFloat(EffectsKey, DefaultVolume), 0f, 100f);
            mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, DefaultMouseSensitivity), MinMouseSensitivity, MaxMouseSensitivity);
            keyBindingOverrides = PlayerPrefs.GetString(KeyBindingKey, string.Empty);
        }
    }
}
