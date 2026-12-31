using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 사운드 재생 (2026-12-27, claude/SoundSystem.md).
    /// - 게임 전체에 하나. 처음 Instance를 부를 때 스스로 만들어지고 Scene이 바뀌어도 남는다(DontDestroyOnLoad).
    /// - 네트워크와 관계없다. 각 화면이 자기 화면에서 부른다. 언제 울릴지는 부르는 쪽(무기, UI, SceneMusic)이 정한다.
    /// - BGM은 한 번에 하나. 새 곡을 부르면 이전 곡과 바꾼다(페이드).
    /// - 볼륨은 GameSettings(설정 창 SOUND 탭)의 MASTER × MUSIC / EFFECTS를 따른다. 바뀌면 재생 중인 소리에도 바로 적용한다.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        private const int MaxSfxSources = 32;
        private const float DefaultFade = 0.5f;

        private static SoundManager instance;
        private static bool quitting;

        /// <summary>SoundManager. 없으면 만든다. 게임 종료 중에는 null.</summary>
        public static SoundManager Instance
        {
            get
            {
                if (instance == null && !quitting && Application.isPlaying)
                {
                    var go = new GameObject("SoundManager");
                    instance = go.AddComponent<SoundManager>();
                    DontDestroyOnLoad(go);
                }
                return instance;
            }
        }

        /// <summary>이미 있는 SoundManager. 없으면 만들지 않고 null. 정리(OnDestroy) 중에 쓴다.</summary>
        public static SoundManager Existing { get { return instance; } }

        // Enter Play Mode 옵션에서 도메인 리로드를 끈 경우에도 정적 값을 비운다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            quitting = false;
        }

        private class SfxVoice
        {
            public AudioSource source;
            public SoundCue cue;
            public float baseVolume;
            public float fade = 1f;      // 0 ~ 1. StopSfx로 작아질 때만 줄어든다 (2026-12-30)
            public float fadeSpeed;      // 초당 줄어드는 양. 0이면 페이드 없음
        }

        private class MusicVoice
        {
            public AudioSource source;
            public SoundCue cue;
            public float fade;      // 0 ~ 1
            public float fadeSpeed; // 초당, +면 커짐, -면 작아짐
        }

        private readonly List<SfxVoice> sfxVoices = new List<SfxVoice>();
        private readonly Dictionary<SoundCue, float> lastPlayTime = new Dictionary<SoundCue, float>();
        private MusicVoice musicA;
        private MusicVoice musicB;
        private MusicVoice currentMusic; // 지금 들리는(또는 커지는) 곡

        /// <summary>지금 재생 중인(또는 시작 중인) BGM. 없으면 null.</summary>
        public SoundCue CurrentMusic { get { return currentMusic != null ? currentMusic.cue : null; } }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            musicA = CreateMusicVoice("Music_A");
            musicB = CreateMusicVoice("Music_B");
        }

        private void OnEnable()
        {
            GameSettings.Changed += ApplyVolumes;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= ApplyVolumes;
        }

        private void OnApplicationQuit()
        {
            quitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ───── BGM ─────

        /// <summary>BGM 재생. 같은 곡이 이미 재생 중이면 그대로 둔다. 다른 곡이면 fade초 동안 바꾼다.</summary>
        public void PlayMusic(SoundCue cue, float fade = DefaultFade)
        {
            if (!IsPlayable(cue, "PlayMusic")) return;
            if (currentMusic != null && currentMusic.cue == cue && currentMusic.source.isPlaying && currentMusic.fadeSpeed >= 0f)
            {
                return;
            }

            var next = currentMusic == musicA ? musicB : musicA;
            if (currentMusic != null) FadeOut(currentMusic, fade);

            next.cue = cue;
            next.source.clip = cue.PickClip();
            next.source.loop = cue.Loop;
            next.source.pitch = cue.PickPitch();
            next.fade = fade > 0f ? 0f : 1f;
            next.fadeSpeed = fade > 0f ? 1f / fade : 0f;
            ApplyMusicVolume(next);
            next.source.Play();
            currentMusic = next;
        }

        /// <summary>BGM 멈춤 (fade초 동안 작아진 뒤).</summary>
        public void StopMusic(float fade = DefaultFade)
        {
            if (musicA != null) FadeOut(musicA, fade);
            if (musicB != null) FadeOut(musicB, fade);
            currentMusic = null;
        }

        /// <summary>그 곡이 지금 BGM일 때만 멈춘다. Scene이 사라질 때 자기 곡만 끄는 용도(SceneMusic).</summary>
        public void StopMusicIf(SoundCue cue, float fade = DefaultFade)
        {
            if (cue != null && currentMusic != null && currentMusic.cue == cue)
            {
                StopMusic(fade);
            }
        }

        // ───── 효과음 ─────

        /// <summary>화면 전체음(2D)으로 재생. UI 소리, 경고음 등.</summary>
        public void PlaySfx(SoundCue cue)
        {
            PlaySfxInternal(cue, null);
        }

        /// <summary>그 위치에서 재생. cue의 spatial이 켜져 있으면 공간음(3D), 꺼져 있으면 화면 전체음.</summary>
        public void PlaySfxAt(SoundCue cue, Vector3 position)
        {
            PlaySfxInternal(cue, position);
        }

        private void PlaySfxInternal(SoundCue cue, Vector3? position)
        {
            if (!IsPlayable(cue, "PlaySfx")) return;
            if (cue.Channel == SoundChannel.Music)
            {
                Debug.LogWarning("[Sound] " + cue.name + "은(는) Music 채널이라 PlayMusic으로 재생해야 합니다.");
                return;
            }

            float now = Time.unscaledTime;
            float last;
            if (cue.Cooldown > 0f && lastPlayTime.TryGetValue(cue, out last) && now - last < cue.Cooldown)
            {
                return;
            }
            if (cue.MaxInstances > 0 && CountPlaying(cue) >= cue.MaxInstances)
            {
                return;
            }

            var voice = GetFreeVoice();
            if (voice == null)
            {
                return; // 동시에 너무 많이 울림. 새 소리를 버린다
            }

            bool spatial = position.HasValue && cue.Spatial;
            var src = voice.source;
            src.transform.position = position.HasValue ? position.Value : Vector3.zero;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = cue.MinDistance;
            src.maxDistance = cue.MaxDistance;
            src.dopplerLevel = 0f;
            src.clip = cue.PickClip();
            src.loop = false; // 효과음은 반복하지 않는다. 중간에 멈추려면 StopSfx (2026-12-30)
            src.pitch = cue.PickPitch();
            voice.cue = cue;
            voice.baseVolume = cue.Volume;
            voice.fade = 1f;
            voice.fadeSpeed = 0f;
            src.volume = voice.baseVolume * EffectsScale();
            src.Play();
            lastPlayTime[cue] = now;
        }

        /// <summary>
        /// 그 Cue로 재생 중인 효과음만 fade초 동안 작아진 뒤 멈춘다 (2026-12-30, claude/SfxStopRequest.md). 다른 효과음은 그대로.
        /// 재생 중인 것이 없거나 cue가 null이면 아무 일도 없다. fade가 0 이하면 바로 멈춘다. 로컬(각 화면)이다.
        /// </summary>
        public void StopSfx(SoundCue cue, float fade = 0.2f)
        {
            if (cue == null) return;
            foreach (var v in sfxVoices)
            {
                if (v.cue != cue || !v.source.isPlaying) continue;
                if (fade <= 0f)
                {
                    StopVoice(v);
                }
                else if (v.fadeSpeed == 0f) // 이미 작아지는 중이면 그대로
                {
                    v.fadeSpeed = 1f / fade;
                }
            }
        }

        // ───── 내부 ─────

        private void Update()
        {
            float dt = Time.unscaledDeltaTime; // 일시정지(timeScale 0)와 관계없이 페이드
            StepFade(musicA, dt);
            StepFade(musicB, dt);
            StepSfxFades(dt);
        }

        // StopSfx로 작아지는 효과음. 다 작아지면 멈추고 칸을 비운다(멈춘 칸만 다른 소리에 다시 쓰인다)
        private void StepSfxFades(float dt)
        {
            float scale = EffectsScale();
            foreach (var v in sfxVoices)
            {
                if (v.fadeSpeed == 0f) continue;
                if (!v.source.isPlaying)
                {
                    v.fade = 1f;
                    v.fadeSpeed = 0f;
                    continue;
                }
                v.fade = Mathf.Clamp01(v.fade - v.fadeSpeed * dt);
                v.source.volume = v.baseVolume * v.fade * scale;
                if (v.fade <= 0f) StopVoice(v);
            }
        }

        private static void StopVoice(SfxVoice v)
        {
            v.source.Stop();
            v.source.clip = null;
            v.cue = null;
            v.fade = 1f;
            v.fadeSpeed = 0f;
        }

        private void StepFade(MusicVoice v, float dt)
        {
            if (v == null || v.fadeSpeed == 0f) return;
            v.fade = Mathf.Clamp01(v.fade + v.fadeSpeed * dt);
            ApplyMusicVolume(v);
            if (v.fadeSpeed > 0f && v.fade >= 1f)
            {
                v.fadeSpeed = 0f;
            }
            else if (v.fadeSpeed < 0f && v.fade <= 0f)
            {
                v.fadeSpeed = 0f;
                v.source.Stop();
                v.source.clip = null;
                v.cue = null;
            }
        }

        private void FadeOut(MusicVoice v, float fade)
        {
            if (v.cue == null && !v.source.isPlaying) return;
            if (fade <= 0f)
            {
                v.fade = 0f;
                v.fadeSpeed = 0f;
                v.source.Stop();
                v.source.clip = null;
                v.cue = null;
                return;
            }
            v.fadeSpeed = -1f / fade;
        }

        private MusicVoice CreateMusicVoice(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return new MusicVoice { source = src };
        }

        private SfxVoice GetFreeVoice()
        {
            foreach (var v in sfxVoices)
            {
                if (!v.source.isPlaying) return v;
            }
            if (sfxVoices.Count >= MaxSfxSources) return null;

            var go = new GameObject("Sfx_" + sfxVoices.Count);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            var voice = new SfxVoice { source = src };
            sfxVoices.Add(voice);
            return voice;
        }

        private int CountPlaying(SoundCue cue)
        {
            int n = 0;
            foreach (var v in sfxVoices)
            {
                if (v.cue == cue && v.source.isPlaying) n++;
            }
            return n;
        }

        private bool IsPlayable(SoundCue cue, string from)
        {
            if (cue == null) return false; // 칸이 비어 있으면 조용히 넘어간다
            if (!cue.HasClips)
            {
                return false; // 클립이 아직 없는 Cue(자리만 만든 것)도 조용히 넘어간다
            }
            return true;
        }

        private void ApplyVolumes()
        {
            ApplyMusicVolume(musicA);
            ApplyMusicVolume(musicB);
            float scale = EffectsScale();
            foreach (var v in sfxVoices)
            {
                if (v.source.isPlaying) v.source.volume = v.baseVolume * v.fade * scale;
            }
        }

        private void ApplyMusicVolume(MusicVoice v)
        {
            if (v == null || v.source == null) return;
            float cueVolume = v.cue != null ? v.cue.Volume : 1f;
            v.source.volume = cueVolume * v.fade * MusicScale();
        }

        private static float MusicScale()
        {
            return ToGain(GameSettings.MasterVolume) * ToGain(GameSettings.MusicVolume);
        }

        private static float EffectsScale()
        {
            return ToGain(GameSettings.MasterVolume) * ToGain(GameSettings.EffectsVolume);
        }

        // 슬라이더 0~100 → 크기. 제곱 곡선: 작은 값에서도 귀로 느끼기에 고르게 줄어든다(비례로 넣으면 50에서도 거의 그대로 들림)
        private static float ToGain(float value)
        {
            float t = Mathf.Clamp01(value / 100f);
            return t * t;
        }
    }
}
