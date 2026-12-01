using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.Game.Audio;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Single Adventure music bus. Silences Classic/legacy sources and crossfades
    /// World 2 (VS) → World 3 (lock phase). Stingers use the SFX source.
    /// </summary>
    public class ShellMusicService : MonoBehaviour
    {
        private static ShellMusicService _instance;

        private AudioSource _musicA;
        private AudioSource _musicB;
        private AudioSource _activeMusic;
        private AudioSource _sfx;
        // SW3: the comm noise bed (Forge noiseProfiles). Its own bus; never the music track and never
        // counted as one by the one-music-track checks below.
        private AudioSource _noise;
        private float _noiseIntensity = 1f;
        private bool _silencedForeign;
        private int _crossfadeGen;
        private int _sfxScheduleGen;
        private readonly List<AudioSource> _cueSources = new List<AudioSource>();

        public static ShellMusicService Ensure()
        {
            if (_instance != null) return _instance;
            // Reclaim an existing DDOL instance after domain reload / duplicate spawn.
            var existing = Object.FindFirstObjectByType<ShellMusicService>();
            if (existing != null)
            {
                _instance = existing;
                if (Application.isPlaying) DontDestroyOnLoad(existing.gameObject);
                return _instance;
            }
            var go = new GameObject("ShellMusicService");
            _instance = go.AddComponent<ShellMusicService>();
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }
            _instance.Build();
            return _instance;
        }

        public static ShellMusicService Instance => Ensure();

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning("[ShellMusicService] Duplicate destroyed — singleton guard");
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            if (_musicA == null) Build();
        }

        private void Build()
        {
            _musicA = CreateSource("MusicA", true);
            _musicB = CreateSource("MusicB", true);
            _activeMusic = _musicA;
            _sfx = CreateSource("Sfx", false);
            _noise = CreateSource("NoiseBed", false);
            ApplyVolumes();
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        public void SilenceForeignAudio()
        {
            // Stop Classic AudioManager without destroying the singleton (Classic scenes need it later).
            var am = AudioManager.Instance;
            if (am != null)
            {
                am.StopBackgroundMusic();
            }

            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (src == null) continue;
                if (src.transform.IsChildOf(transform)) continue;
                // Leave our own sources alone.
                if (src.isPlaying || src.playOnAwake)
                {
                    src.Stop();
                }
                // Prevent auto-restart from Classic controllers / Title leftovers.
                src.playOnAwake = false;
                src.loop = false;
            }

            foreach (var pac in Object.FindObjectsByType<PatternAudioController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                pac.enabled = false;
            }

            // Mute every VideoPlayer so clip embeds never stack a music bed.
            foreach (var vp in Object.FindObjectsByType<UnityEngine.Video.VideoPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (vp == null) continue;
                vp.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.None;
                try
                {
                    vp.SetDirectAudioMute(0, true);
                }
                catch { /* track may not exist */ }
            }

            // Always allow re-silence after Classic systems try to restart BGM.
            _silencedForeign = true;
            Debug.Log("[ShellMusicService] Silenced foreign Adventure audio sources");
        }

        /// <summary>
        /// Count AudioSources that look like music beds (looping or long clips), excluding quiet buses.
        /// Used by PlayMode to assert a single music track across Title/VS/Watch/Hit/Results.
        /// </summary>
        public int CountMusicRoleSourcesPlaying()
        {
            // Snap quiet partner buses so a mid-crossfade sample cannot count as two beds.
            if (_musicA != null && _musicA != _activeMusic && _musicA.volume < 0.15f)
            {
                _musicA.Stop();
                _musicA.volume = 0f;
            }
            if (_musicB != null && _musicB != _activeMusic && _musicB.volume < 0.15f)
            {
                _musicB.Stop();
                _musicB.volume = 0f;
            }

            int n = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (src == null || !src.isPlaying || src.clip == null) continue;
                if (src.volume < 0.15f) continue;
                if (src == _sfx) continue;
                if (IsNoiseBus(src)) continue;
                bool musicLike = src.loop || src.clip.length > 5f || IsMusicClipName(src.clip.name);
                if (!musicLike) continue;
                n++;
            }
            return n;
        }

        private static bool IsMusicClipName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("World_", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Music", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("BGM", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Cyberpunk", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Sunset", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Circuit", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Force re-run of SilenceForeignAudio even if already silenced once.</summary>
        public void ResilenceForeignAudio()
        {
            _silencedForeign = false;
            SilenceForeignAudio();
        }

        public void ApplyVolumes()
        {
            float music = AudioVolumeService.MusicVolume;
            float sfx = AudioVolumeService.SfxVolume;
            if (_activeMusic != null && _activeMusic.isPlaying)
            {
                _activeMusic.volume = music;
            }
            if (_musicA != null && _musicA != _activeMusic) _musicA.volume = 0f;
            if (_musicB != null && _musicB != _activeMusic) _musicB.volume = 0f;
            if (_sfx != null) _sfx.volume = sfx;
            if (_noise != null) _noise.volume = sfx * _noiseIntensity;
        }

        /// <summary>Play a noise profile stage on the noise bus (replaces the previous stage; music is untouched).</summary>
        public void PlayNoise(AudioClip clip, bool loop, float intensity)
        {
            if (_noise == null) _noise = CreateSource("NoiseBed", false);
            _noiseIntensity = Mathf.Clamp01(intensity);
            if (clip == null)
            {
                StopNoise();
                return;
            }

            _noise.loop = loop;
            _noise.volume = AudioVolumeService.SfxVolume * _noiseIntensity;
            if (_noise.clip == clip && _noise.isPlaying) return;
            _noise.clip = clip;
            _noise.Play();
        }

        public void StopNoise()
        {
            if (_noise == null) return;
            _noise.Stop();
            _noise.clip = null;
        }

        public bool IsNoisePlaying => _noise != null && _noise.isPlaying;

        public string NoiseClipName => _noise != null && _noise.clip != null ? _noise.clip.name : null;

        private bool IsNoiseBus(AudioSource src) => _noise != null && src == _noise;

        public void PlayMusicImmediate(AudioClip clip, bool loop = true)
        {
            if (clip == null) return;
            // Same clip already looping on the bus — do not restart (avoids a loop-point click).
            if (_activeMusic != null &&
                _activeMusic.clip == clip &&
                _activeMusic.loop == loop &&
                (_activeMusic.isPlaying || _activeMusic.clip != null))
            {
                _activeMusic.loop = loop;
                _activeMusic.volume = AudioVolumeService.MusicVolume;
                if (!_activeMusic.isPlaying) _activeMusic.Play();
                ResilenceForeignAudio();
                return;
            }
            ResilenceForeignAudio();
            CancelCrossfade();
            StopOtherMusicBuses();
            if (_musicA != null) { _musicA.Stop(); _musicA.volume = 0f; }
            if (_musicB != null) { _musicB.Stop(); _musicB.volume = 0f; }
            _activeMusic.clip = clip;
            _activeMusic.loop = loop;
            _activeMusic.volume = AudioVolumeService.MusicVolume;
            _activeMusic.Play();
        }

        public IEnumerator CrossfadeTo(AudioClip clip, float duration = 0.6f, bool loop = true)
        {
            if (clip == null) yield break;
            ResilenceForeignAudio();

            // Invalidate any in-flight crossfade so A+B never both sit audible.
            int gen = ++_crossfadeGen;

            var next = _activeMusic == _musicA ? _musicB : _musicA;
            var prev = _activeMusic;

            // Snap previous fade partner quiet if a prior fade was interrupted mid-way.
            if (prev == _musicA && _musicB != null && _musicB != next && _musicB.isPlaying && _musicB.volume > 0.01f)
            {
                _musicB.Stop();
                _musicB.volume = 0f;
            }
            if (prev == _musicB && _musicA != null && _musicA != next && _musicA.isPlaying && _musicA.volume > 0.01f)
            {
                _musicA.Stop();
                _musicA.volume = 0f;
            }

            next.clip = clip;
            next.loop = loop;
            next.volume = 0f;
            next.Play();

            float t = 0f;
            float startVol = prev != null && prev.isPlaying ? prev.volume : 0f;
            float target = AudioVolumeService.MusicVolume;
            duration = Mathf.Max(0.05f, duration);
            while (t < duration)
            {
                if (gen != _crossfadeGen) yield break;
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                if (prev != null) prev.volume = Mathf.Lerp(startVol, 0f, u);
                next.volume = Mathf.Lerp(0f, target, u);
                yield return null;
            }

            if (gen != _crossfadeGen) yield break;
            if (prev != null)
            {
                prev.Stop();
                prev.volume = 0f;
                prev.clip = null;
            }
            next.volume = target;
            _activeMusic = next;
            // Hard guarantee: only one bus remains audible after a crossfade.
            if (_musicA != null && _musicA != _activeMusic)
            {
                _musicA.Stop();
                _musicA.volume = 0f;
            }
            if (_musicB != null && _musicB != _activeMusic)
            {
                _musicB.Stop();
                _musicB.volume = 0f;
            }
        }

        private void CancelCrossfade()
        {
            _crossfadeGen++;
        }

        /// <summary>Most recent clip passed to <see cref="PlaySfx"/> (for harness asserts).</summary>
        public string LastSfxClipName { get; private set; }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            PlaySfx(clip, volumeScale, null);
        }

        public void PlaySfx(AudioClip clip, float volumeScale, string debugName)
        {
            if (clip == null || _sfx == null) return;
            LastSfxClipName = !string.IsNullOrEmpty(debugName) ? debugName : clip.name;
            _sfx.PlayOneShot(clip, Mathf.Clamp01(volumeScale) * AudioVolumeService.SfxVolume);
        }

        /// <summary>
        /// Schedule a one-shot on the SFX bus. Hosted here so StoryboardPlayer
        /// StopTimelinesKeepFrame (StopAllCoroutines) cannot cancel delayed cue SFX.
        /// </summary>
        public void PlaySfxDelayed(AudioClip clip, float delaySec, float volumeScale = 1f, string debugName = null)
        {
            if (clip == null || _sfx == null) return;
            if (delaySec <= 0.001f)
            {
                PlaySfx(clip, volumeScale, debugName);
                return;
            }
            StartCoroutine(CoPlaySfxDelayed(clip, delaySec, volumeScale, debugName, _sfxScheduleGen));
        }

        private IEnumerator CoPlaySfxDelayed(
            AudioClip clip, float delaySec, float volumeScale, string debugName, int gen)
        {
            float until = Time.realtimeSinceStartup + Mathf.Max(0f, delaySec);
            while (Time.realtimeSinceStartup < until)
            {
                if (gen != _sfxScheduleGen) yield break;
                yield return null;
            }
            if (gen != _sfxScheduleGen) yield break;
            PlaySfx(clip, volumeScale, debugName);
        }

        /// <summary>
        /// Play a storyboard SFX cue, honoring delay, volume, source in/out, duration, and fades.
        /// Cue sources are children of this service so dismiss can stop or fade them cleanly.
        /// </summary>
        public void PlaySfxCue(
            AudioClip clip,
            float delaySec,
            float volumeScale,
            float sourceInSec,
            float durationSec,
            float sourceOutSec,
            float fadeInSec,
            float fadeOutSec,
            bool loop,
            string debugName = null)
        {
            if (clip == null || _sfx == null) return;
            bool needsWindow = sourceInSec > 0.001f
                               || durationSec > 0.001f
                               || sourceOutSec > 0.001f
                               || fadeInSec > 0.001f
                               || fadeOutSec > 0.001f
                               || loop;
            if (!needsWindow)
            {
                PlaySfxDelayed(clip, delaySec, volumeScale, debugName);
                return;
            }
            StartCoroutine(CoPlaySfxCue(
                clip, delaySec, volumeScale, sourceInSec, durationSec, sourceOutSec,
                fadeInSec, fadeOutSec, loop, debugName, _sfxScheduleGen));
        }

        private IEnumerator CoPlaySfxCue(
            AudioClip clip,
            float delaySec,
            float volumeScale,
            float sourceInSec,
            float durationSec,
            float sourceOutSec,
            float fadeInSec,
            float fadeOutSec,
            bool loop,
            string debugName,
            int gen)
        {
            float until = Time.realtimeSinceStartup + Mathf.Max(0f, delaySec);
            while (Time.realtimeSinceStartup < until)
            {
                if (gen != _sfxScheduleGen) yield break;
                yield return null;
            }
            if (gen != _sfxScheduleGen) yield break;

            float start = Mathf.Clamp(sourceInSec, 0f, Mathf.Max(0f, clip.length - 0.001f));
            float end = clip.length;
            if (sourceOutSec > start + 0.001f) end = Mathf.Min(sourceOutSec, clip.length);
            if (durationSec > 0.001f) end = Mathf.Min(start + durationSec, end);

            var src = CreateSource("SfxCue", loop);
            _cueSources.Add(src);
            float targetVol = Mathf.Clamp01(volumeScale) * AudioVolumeService.SfxVolume;
            src.clip = clip;
            src.time = start;
            src.volume = fadeInSec > 0.001f ? 0f : targetVol;
            src.Play();
            LastSfxClipName = !string.IsNullOrEmpty(debugName) ? debugName : clip.name;

            if (fadeInSec > 0.001f)
            {
                float t = 0f;
                while (t < fadeInSec && src != null && src.isPlaying)
                {
                    if (gen != _sfxScheduleGen) { StopCueSource(src); yield break; }
                    t += Time.unscaledDeltaTime;
                    src.volume = Mathf.Lerp(0f, targetVol, t / fadeInSec);
                    yield return null;
                }
                if (src != null) src.volume = targetVol;
            }

            float playEnd = Time.realtimeSinceStartup + Mathf.Max(0.001f, end - start);
            float fadeAt = fadeOutSec > 0.001f ? playEnd - fadeOutSec : playEnd;
            while (Time.realtimeSinceStartup < fadeAt)
            {
                if (gen != _sfxScheduleGen) { StopCueSource(src); yield break; }
                if (src == null || !src.isPlaying) break;
                yield return null;
            }

            if (fadeOutSec > 0.001f && src != null && src.isPlaying && gen == _sfxScheduleGen)
            {
                float from = src.volume;
                float t = 0f;
                while (t < fadeOutSec && src != null && src.isPlaying)
                {
                    if (gen != _sfxScheduleGen) { StopCueSource(src); yield break; }
                    t += Time.unscaledDeltaTime;
                    src.volume = Mathf.Lerp(from, 0f, t / fadeOutSec);
                    yield return null;
                }
            }

            StopCueSource(src);
        }

        private void StopCueSource(AudioSource src)
        {
            if (src == null) return;
            src.Stop();
            src.clip = null;
            _cueSources.Remove(src);
            if (src.gameObject != null) Destroy(src.gameObject);
        }

        private void StopAllCueSources(bool immediate, float fadeDuration)
        {
            for (int i = _cueSources.Count - 1; i >= 0; i--)
            {
                var src = _cueSources[i];
                if (src == null)
                {
                    _cueSources.RemoveAt(i);
                    continue;
                }
                if (immediate || fadeDuration <= 0.01f)
                {
                    StopCueSource(src);
                }
            }
        }

        public void ClearLastSfxClipName() => LastSfxClipName = null;

        /// <summary>Stop cue/stinger SFX immediately (or with a short volume fade).</summary>
        public IEnumerator StopSfxFade(float duration = 0.12f)
        {
            _sfxScheduleGen++;
            duration = Mathf.Max(0.01f, duration);
            var fading = new List<AudioSource>(_cueSources);
            _cueSources.Clear();
            if ((_sfx == null || !_sfx.isPlaying) && fading.Count == 0)
            {
                if (_sfx != null) { _sfx.Stop(); _sfx.clip = null; }
                yield break;
            }

            float start = _sfx != null ? _sfx.volume : 0f;
            var cueStarts = new float[fading.Count];
            for (int i = 0; i < fading.Count; i++) cueStarts[i] = fading[i] != null ? fading[i].volume : 0f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = t / duration;
                if (_sfx != null) _sfx.volume = Mathf.Lerp(start, 0f, k);
                for (int i = 0; i < fading.Count; i++)
                {
                    if (fading[i] != null) fading[i].volume = Mathf.Lerp(cueStarts[i], 0f, k);
                }
                yield return null;
            }
            if (_sfx != null)
            {
                _sfx.Stop();
                _sfx.clip = null;
                _sfx.volume = AudioVolumeService.SfxVolume;
            }
            for (int i = 0; i < fading.Count; i++)
            {
                var src = fading[i];
                if (src == null) continue;
                src.Stop();
                src.clip = null;
                if (src.gameObject != null) Destroy(src.gameObject);
            }
        }

        public void StopSfxImmediate()
        {
            _sfxScheduleGen++;
            if (_sfx != null)
            {
                _sfx.Stop();
                _sfx.clip = null;
                _sfx.volume = AudioVolumeService.SfxVolume;
            }
            StopAllCueSources(true, 0f);
        }

        /// <summary>Non-music AudioSources still playing outside the shell music/SFX bus.</summary>
        public int CountOrphanSfxPlaying()
        {
            int n = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (src == null || !src.isPlaying || src.clip == null) continue;
                if (src.transform.IsChildOf(transform)) continue;
                if (src.loop || src.clip.length > 5f) continue;
                n++;
            }
            return n;
        }

        public bool IsSfxPlaying => _sfx != null && _sfx.isPlaying;

        /// <summary>True if the active music bus has a clip assigned (pause-safe; isPlaying may be false in Editor Step).</summary>
        public bool HasMusicClipAssigned =>
            _activeMusic != null && _activeMusic.clip != null;

        public string ActiveMusicClipName =>
            _activeMusic != null && _activeMusic.clip != null ? _activeMusic.clip.name : null;

        /// <summary>Gate Drone battle bed: Neon_Circuitry_World_1_loop (Forge or Resources name).</summary>
        public bool IsBattleMusicPlaying
        {
            get
            {
                string n = ActiveMusicClipName;
                if (string.IsNullOrEmpty(n)) return false;
                return n.IndexOf("Neon_Circuitry", System.StringComparison.OrdinalIgnoreCase) >= 0
                       || n.IndexOf("Circuitry", System.StringComparison.OrdinalIgnoreCase) >= 0
                       || n.IndexOf("World_1", System.StringComparison.OrdinalIgnoreCase) >= 0
                       || n.IndexOf("bb983f0c", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public void StopMusic()
        {
            if (_musicA != null) _musicA.Stop();
            if (_musicB != null) _musicB.Stop();
        }

        public int CountPlayingMusicSources()
        {
            int count = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (src == null || !src.isPlaying || src.clip == null) continue;
                if (src.volume < 0.05f) continue;
                if (IsNoiseBus(src)) continue;
                // Music = looping bus or any long clip (including accidental SFX leaks).
                if (src.loop || src.clip.length > 5f)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Loud music bus sources only (A/B). During crossfade at most one is &gt; 0.5.</summary>
        public int CountLoudBusPlaying()
        {
            int n = 0;
            if (_musicA != null && _musicA.isPlaying && _musicA.volume > 0.5f) n++;
            if (_musicB != null && _musicB.isPlaying && _musicB.volume > 0.5f) n++;
            return n;
        }

        public string DescribePlayingMusic()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (src == null || !src.isPlaying || src.clip == null) continue;
                if (IsNoiseBus(src)) continue;
                if (src.loop || src.clip.length > 5f)
                {
                    parts.Add($"{src.clip.name}@{GetPath(src.transform)}");
                }
            }
            return parts.Count == 0 ? "(none)" : string.Join(" | ", parts);
        }

        private void StopOtherMusicBuses()
        {
            var am = AudioManager.Instance;
            if (am != null) am.StopBackgroundMusic();
        }

        private static string GetPath(Transform t)
        {
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
