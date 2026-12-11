using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Events;

public class MusicManager : BaseManager<MusicManager>
{
    // BGM 组件（BGM 全局唯一，不需要池子）
    private AudioSource BGM = null;
    private float BGMVolume = 1f;
    private string currentPlayingBGM = null; // 【新增】记录当前正在播放的 BGM 名称
    private string pendingBGM = null;
    private BgmPlaybackOptions pendingBgmOptions;
    private int bgmRangeStart;
    private int bgmRangeEnd;
    private bool bgmRangeLoops;
    public bool HasBgmRangeFinished { get; private set; }
    private bool mainMenuBgmActive;
    private const string MainMenuBgmName = "N1~IceCream";
    private Coroutine fadeCoroutine = null;
    private int bgmRequestVersion = 0;
    private bool bgmPaused = false;
    private float fadeVolumeFactor = 1f;
    private const float BGMFadeDuration = 0.6f;

    // SFX 列表（用于在 Update 里检测播放是否结束）
    private List<AudioSource> SFXList = new List<AudioSource>();
    private float SFXVolume = 1f;
    private const string SoundPoolKey = "VNovelizerRes/VNPrefabs/Gameplay/SoundObj";
    private readonly Dictionary<string, AudioClip> sfxClips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, List<UnityAction<AudioClip>>> pendingSfx = new Dictionary<string, List<UnityAction<AudioClip>>>();
    private readonly Dictionary<AudioSource, float> sfxStartDeadlines = new Dictionary<AudioSource, float>();
    private readonly HashSet<AudioSource> startedSfx = new HashSet<AudioSource>();
    public sealed class SFXPlayback
    {
        public bool IsDone { get; internal set; }
        public bool Succeeded { get; internal set; }
        public bool HasStarted { get; internal set; }
        public float ExpectedDuration { get; internal set; }
        internal AudioSource Source;
        internal string ScriptName;
    }
    private readonly Dictionary<AudioSource, SFXPlayback> sfxPlaybacks = new Dictionary<AudioSource, SFXPlayback>();
    private readonly HashSet<SFXPlayback> pendingPlaybacks = new HashSet<SFXPlayback>();
    private readonly Dictionary<string, SFXPlayback> scriptSfx = new Dictionary<string, SFXPlayback>();
    private int sfxGeneration;
    private bool warmingSfxPool;

    public MusicManager()
    {
        MonoManager.GetInstance().AddUpdateListener(Update);
    }

    private void Update()
    {
        // 每帧检测音效是否播放完毕
        UpdateBgmRange();
        CheckSFXEnd();
    }

    #region 背景音乐 BGM 
    public void ChangeBGMVolume(float volume)
    {
        BGMVolume = volume;
        if (BGM == null) return;
        BGM.volume = BGMVolume * fadeVolumeFactor;
    }

    public void PlayMainMenuBGM()
    {
        if (mainMenuBgmActive && pendingBGM == MainMenuBgmName)
        {
            bgmPaused = false;
            if (BGM != null) BGM.UnPause();
            return;
        }
        PlayBGM(MainMenuBgmName);
        mainMenuBgmActive = true;
    }

    public void StopMainMenuBGM()
    {
        if (!mainMenuBgmActive) return;
        // StopBGM also invalidates an in-flight load, so it cannot start during gameplay.
        StopBGM();
    }
    // Return an ownership token so a gallery cannot resume a different BGM later.
    public int PauseMainMenuBGMForPreview()
    {
        if (!mainMenuBgmActive || bgmPaused) return -1;
        PauseBGM();
        return bgmRequestVersion;
    }

    public void ResumeMainMenuBGMAfterPreview(int requestVersion)
    {
        if (requestVersion < 0 || requestVersion != bgmRequestVersion || !mainMenuBgmActive) return;
        bgmPaused = false;
        if (BGM != null) BGM.UnPause();
    }
    // A timed cue is stored in the script and save data exactly as written.
    public struct BgmPlaybackOptions
    {
        public float? From { get; internal set; }
        public float? End { get; internal set; }
        public bool? Loop { get; internal set; }
        internal float Start => From ?? 0f;
    }

    private static readonly Regex BgmOptionsPrefix = new Regex(@"\(\s*(?:from|to|loop)\s*=", RegexOptions.IgnoreCase);

    public static bool HasPlaybackOptions(string cue) =>
        !string.IsNullOrEmpty(cue) && BgmOptionsPrefix.IsMatch(cue);

    public static bool TryParseBgmCue(string cue, out string name, out BgmPlaybackOptions options)
    {
        name = cue?.Trim();
        options = default;
        if (string.IsNullOrEmpty(name)) return false;

        Match match = BgmOptionsPrefix.Match(name);
        if (!match.Success) return true;
        if (match.Index == 0 || !name.EndsWith(")", StringComparison.Ordinal)) return false;

        string[] arguments = name.Substring(match.Index + 1, name.Length - match.Index - 2).Split(',');
        name = name.Substring(0, match.Index).TrimEnd();
        if (name.Length == 0) return false;

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string argument in arguments)
        {
            int separator = argument.IndexOf('=');
            if (separator < 0) return false;
            string key = argument.Substring(0, separator).Trim();
            string value = argument.Substring(separator + 1).Trim();
            if (!keys.Add(key)) return false;

            switch (key.ToLowerInvariant())
            {
                case "from":
                    if (!TryParseBgmSeconds(value, out float start)) return false;
                    options.From = start;
                    break;
                case "to":
                    if (!TryParseBgmSeconds(value, out float end)) return false;
                    options.End = end;
                    break;
                case "loop":
                    if (!bool.TryParse(value, out bool loop)) return false;
                    options.Loop = loop;
                    break;
                default:
                    return false;
            }
        }

        return !options.End.HasValue || options.End.Value > options.Start;
    }

    public static bool TryParseBgmSeconds(string value, out float seconds)
    {
        value = value?.Trim() ?? "";
        if (value.EndsWith("s", StringComparison.OrdinalIgnoreCase))
            value = value.Substring(0, value.Length - 1).TrimEnd();
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
            && !float.IsNaN(seconds) && !float.IsInfinity(seconds) && seconds >= 0f;
    }

    public void PlayBGM(string name)
    {
        mainMenuBgmActive = false;
        if (!TryParseBgmCue(name, out string track, out BgmPlaybackOptions options))
        {
            Debug.LogWarning($"[MusicManager] 无效的 BGM 播放配置：'{name}'");
            return;
        }

        HasBgmRangeFinished = false;
        if (pendingBGM == track)
        {
            pendingBgmOptions = options;
            return;
        }

        // Cancel a different outstanding load or fade-out before reusing the current clip.
        if (pendingBGM != null)
        {
            ++bgmRequestVersion;
            pendingBGM = null;
            CancelFadeAndRestoreVolume();
        }

        if (track == currentPlayingBGM && BGM != null && BGM.clip != null)
        {
            bool seek = HasPlaybackOptions(name);
            if (!TryGetBgmSamples(BGM.clip, options, out int start, out int end)) return;
            if (bgmPaused)
            {
                bgmPaused = false;
                BGM.UnPause();
            }
            ConfigureBgmRange(options, start, end);
            if (seek)
                BGM.timeSamples = start;
            if (!BGM.isPlaying)
            {
                CancelFadeAndRestoreVolume();
                BGM.Play();
            }
            return;
        }

        bgmPaused = false;
        CancelFadeAndRestoreVolume();
        int requestVersion = ++bgmRequestVersion;
        pendingBGM = track;
        pendingBgmOptions = options;
        if (BGM == null)
        {
            GameObject obj = new GameObject("BGM_Player");
            BGM = obj.AddComponent<AudioSource>();
        }

        string loadPath = VNProjectConfig.Instance.BgmResPath;
        Debug.Log($"[MusicManager][BGM] Loading AudioClip. path='{loadPath}/{track}'");
        ResourcesManager.GetInstance().LoadAsync<AudioClip>(loadPath + "/" + track, clip =>
        {
            if (requestVersion != bgmRequestVersion || pendingBGM != track) return;

            if (clip == null || !TryGetBgmSamples(clip, pendingBgmOptions, out _, out _))
            {
                Debug.LogError($"[MusicManager][BGM] 无法播放 '{name}'，音频未找到或播放区间超出曲长。");
                pendingBGM = null;
                mainMenuBgmActive = false;
                return;
            }

            StartBGMTransition(clip, requestVersion);
        });
    }

    public void ResumeBGM(string cue)
    {
        if (bgmPaused)
        {
            bgmPaused = false;
            if (BGM != null) BGM.UnPause();
        }
        else if (!HasPlaybackOptions(cue))
        {
            PlayBGM(cue);
        }
    }

    private static bool TryGetBgmSamples(AudioClip clip, BgmPlaybackOptions options, out int start, out int end)
    {
        start = (int)Math.Min(clip.samples, (double)options.Start * clip.frequency);
        end = options.End.HasValue
            ? (int)Math.Min(clip.samples, (double)options.End.Value * clip.frequency)
            : clip.samples;
        return start < end;
    }

    private void ConfigureBgmRange(BgmPlaybackOptions options, int start, int end)
    {
        bool bounded = options.End.HasValue || options.Loop.HasValue;
        bgmRangeStart = start;
        bgmRangeEnd = bounded ? end : 0;
        bgmRangeLoops = options.Loop == true;
        BGM.loop = !bounded;
    }

    private void UpdateBgmRange()
    {
        if (BGM == null || BGM.clip == null || bgmPaused || AudioListener.pause || bgmRangeEnd == 0) return;

        bool playing = BGM.isPlaying;
        int sample = BGM.timeSamples;
        if (playing && sample < bgmRangeEnd) return;

        if (bgmRangeLoops)
        {
            int overshoot = playing ? (sample - bgmRangeEnd) % (bgmRangeEnd - bgmRangeStart) : 0;
            BGM.timeSamples = bgmRangeStart + overshoot;
            if (!playing) BGM.Play();
        }
        else
        {
            bgmRangeEnd = 0;
            HasBgmRangeFinished = true;
            BGM.Stop();
            currentPlayingBGM = null;
        }
    }

    public void PauseBGM()
    {
        bgmPaused = true;
        if (BGM != null) BGM.Pause();
        // 注意：暂停时不清空 currentPlayingBGM，因为 resume 时需要知道播放什么
    }

    public void StopBGM()
    {
        mainMenuBgmActive = false;
        ++bgmRequestVersion;
        pendingBGM = null;
        currentPlayingBGM = null; // 【新增】停止时清空当前播放的 BGM
        bgmRangeEnd = 0;
        HasBgmRangeFinished = false;
        bgmPaused = false;

        if (BGM == null || BGM.clip == null)
        {
            if (BGM != null) BGM.Stop();
            fadeVolumeFactor = 1f;
            return;
        }

        StartFadeOutAndStop(bgmRequestVersion);
    }

    public string GetCurrentBGMName()
    {
        return currentPlayingBGM;
    }

    private void CancelFadeAndRestoreVolume()
    {
        if (fadeCoroutine != null)
        {
            MonoManager.GetInstance().StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        if (BGM != null && BGM.clip != null)
        {
            fadeVolumeFactor = 1f;
            BGM.volume = BGMVolume;
        }
    }

    private void StartBGMTransition(AudioClip clip, int requestVersion)
    {
        if (fadeCoroutine != null)
        {
            MonoManager.GetInstance().StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        if (BGM.clip != null && BGM.isPlaying)
        {
            fadeCoroutine = MonoManager.GetInstance().StartCoroutine(FadeOutReplaceAndFadeIn(clip, requestVersion));
        }
        else if (StartBgmClip(clip))
        {
            fadeCoroutine = MonoManager.GetInstance().StartCoroutine(FadeIn(requestVersion));
        }
    }

    private bool StartBgmClip(AudioClip clip)
    {
        // An updated seek may arrive while the original clip is fading out.
        BgmPlaybackOptions options = pendingBgmOptions;
        string track = pendingBGM;
        pendingBGM = null;
        if (!TryGetBgmSamples(clip, options, out int start, out int end))
        {
            fadeVolumeFactor = 1f;
            BGM.volume = BGMVolume;
            Debug.LogWarning($"[MusicManager][BGM] 播放区间超出曲长：'{track}'");
            return false;
        }

        BGM.Stop();
        BGM.clip = clip;
        ConfigureBgmRange(options, start, end);
        if (start > 0)
            BGM.timeSamples = start;
        BGM.volume = 0f;
        fadeVolumeFactor = 0f;
        currentPlayingBGM = track;
        BGM.Play();
        if (bgmPaused) BGM.Pause();
        return true;
    }

    private IEnumerator FadeOutReplaceAndFadeIn(AudioClip nextClip, int requestVersion)
    {
        float startFactor = BGMVolume > 0.0001f ? Mathf.Clamp01(BGM.volume / BGMVolume) : 0f;
        yield return FadeVolume(startFactor, 0f, requestVersion);
        if (requestVersion == bgmRequestVersion && BGM != null && StartBgmClip(nextClip))
            yield return FadeIn(requestVersion);
    }

    private IEnumerator FadeIn(int requestVersion)
    {
        yield return FadeVolume(0f, 1f, requestVersion);
        if (requestVersion == bgmRequestVersion)
        {
            fadeVolumeFactor = 1f;
        }
    }

    private IEnumerator FadeVolume(float from, float to, int requestVersion)
    {
        float elapsed = 0f;
        while (elapsed < BGMFadeDuration)
        {
            if (requestVersion != bgmRequestVersion)
            {
                yield break;
            }

            if (BGM == null)
            {
                yield break;
            }

            if (!bgmPaused)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / BGMFadeDuration);
                fadeVolumeFactor = Mathf.Lerp(from, to, t);
                BGM.volume = BGMVolume * fadeVolumeFactor;
            }
            yield return null;
        }

        if (BGM == null)
        {
            yield break;
        }

        fadeVolumeFactor = to;
        BGM.volume = BGMVolume * fadeVolumeFactor;
    }

    private void StartFadeOutAndStop(int requestVersion)
    {
        MonoManager monoManager = MonoManager.GetInstance();
        if (fadeCoroutine != null)
        {
            monoManager.StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }
        // OnDisable can run after the coroutine host quits or is destroyed.
        // Stop synchronously during teardown instead of starting another fade.
        if (!monoManager.CanRunCoroutines)
        {
            if (BGM != null)
            {
                BGM.Stop();
                BGM.clip = null;
            }
            fadeVolumeFactor = 1f;
            return;
        }
        fadeCoroutine = monoManager.StartCoroutine(FadeOutAndStop(requestVersion));
    }

    private IEnumerator FadeOutAndStop(int requestVersion)
    {
        float startFactor = BGMVolume > 0.0001f ? Mathf.Clamp01(BGM.volume / BGMVolume) : 0f;
        yield return FadeVolume(startFactor, 0f, requestVersion);
        if (requestVersion == bgmRequestVersion && BGM != null)
        {
            BGM.Stop();
            BGM.clip = null;
            fadeVolumeFactor = 1f;
        }
    }
    #endregion

    #region 音效 SFX 

    public void ChangeSFXVolume(float volume)
    {
        SFXVolume = volume;
        for (int i = 0; i < SFXList.Count; ++i)
        {
            SFXList[i].volume = SFXVolume;
        }
    }

    // Warm the existing runtime audio pool without playing an audible cue.
    public void PreloadSFX(string name)
    {
        LoadSFXClip(name, null);
        if (warmingSfxPool) return;
        warmingSfxPool = true;
        PoolManager.GetInstance().GetObj(SoundPoolKey, obj =>
        {
            warmingSfxPool = false;
            if (obj == null) return;
            AudioSource source = obj.GetComponent<AudioSource>();
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
            PoolManager.GetInstance().PushObj(SoundPoolKey, obj);
        });
    }

    private void LoadSFXClip(string name, UnityAction<AudioClip> callback)
    {
        string path = VNProjectConfig.Instance.SFXResPath + "/" + name;
        ResourcesManager resources = ResourcesManager.GetInstance();
        if (resources.PreviewResourceProvider?.Handles(path, typeof(AudioClip)) == true)
        {
            resources.LoadAsync(path, callback);
            return;
        }
        if (sfxClips.TryGetValue(path, out AudioClip cached) && cached != null &&
            cached.loadState == AudioDataLoadState.Loaded)
        {
            callback?.Invoke(cached);
            return;
        }
        if (pendingSfx.TryGetValue(path, out List<UnityAction<AudioClip>> waiting))
        {
            if (callback != null) waiting.Add(callback);
            return;
        }
        waiting = new List<UnityAction<AudioClip>>();
        if (callback != null) waiting.Add(callback);
        pendingSfx.Add(path, waiting);
        resources.LoadAsync<AudioClip>(path, clip =>
            MonoManager.GetInstance().StartCoroutine(PrepareSFXClip(path, clip)));
    }

    private IEnumerator PrepareSFXClip(string path, AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
        float deadline = Time.realtimeSinceStartup + 10f;
        while (clip != null && clip.loadState == AudioDataLoadState.Loading &&
               Time.realtimeSinceStartup < deadline)
            yield return null;
        if (clip == null || clip.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning($"[MusicManager] SFX audio data unavailable: {path}");
            clip = null;
        }
        else sfxClips[path] = clip;

        List<UnityAction<AudioClip>> waiting = pendingSfx[path];
        pendingSfx.Remove(path);
        foreach (UnityAction<AudioClip> callback in waiting) callback(clip);
    }

    public void PlaySFX(string name, bool isLoop, UnityAction<AudioSource> callBack = null)
    {
        PlaySFXTracked(name, isLoop, callBack);
    }

    public SFXPlayback PlaySFXTracked(string name, bool isLoop, UnityAction<AudioSource> callBack = null)
    {
        return PlaySFXTracked(name, isLoop, callBack, null);
    }

    internal void PlayScriptSFX(string name, bool isLoop)
    {
        StopScriptSFX(name);
        PlaySFXTracked(name, isLoop, null, name);
    }

    internal void StopScriptSFX(string name)
    {
        if (scriptSfx.TryGetValue(name, out SFXPlayback playback))
            CancelSFX(playback);
    }

    private SFXPlayback PlaySFXTracked(string name, bool isLoop, UnityAction<AudioSource> callBack,
        string scriptName)
    {
        var playback = new SFXPlayback { ScriptName = scriptName };
        if (scriptName != null) scriptSfx.Add(scriptName, playback);
        pendingPlaybacks.Add(playback);
        int generation = sfxGeneration;
        LoadSFXClip(name, clip =>
        {
            if (playback.IsDone || clip == null || generation != sfxGeneration)
            {
                CompleteSFXPlayback(playback, false);
                pendingPlaybacks.Remove(playback);
                callBack?.Invoke(null);
                return;
            }
            PoolManager.GetInstance().GetObj(SoundPoolKey, obj =>
            {
                pendingPlaybacks.Remove(playback);
                if (playback.IsDone || obj == null || generation != sfxGeneration)
                {
                    CompleteSFXPlayback(playback, false);
                    if (obj != null) PoolManager.GetInstance().PushObj(SoundPoolKey, obj);
                    callBack?.Invoke(null);
                    return;
                }
                AudioSource source = obj.GetComponent<AudioSource>();
                if (source == null) source = obj.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = SFXVolume;
                source.loop = isLoop;
                playback.Source = source;
                playback.ExpectedDuration = clip.length / Mathf.Max(0.01f, Mathf.Abs(source.pitch));
                sfxPlaybacks[source] = playback;
                startedSfx.Remove(source);
                sfxStartDeadlines[source] = Time.realtimeSinceStartup + 3f;
                source.Play();
                if (source.isPlaying)
                {
                    startedSfx.Add(source);
                    playback.HasStarted = true;
                }
                SFXList.Add(source);
                callBack?.Invoke(source);
            });
        });
        return playback;
    }

    public void CancelSFX(SFXPlayback playback)
    {
        if (playback == null || playback.IsDone) return;
        CompleteSFXPlayback(playback, false);
        pendingPlaybacks.Remove(playback);
        AudioSource source = playback.Source;
        // Match the request, not just the pooled source: it may already have been reused.
        if (source != null && sfxPlaybacks.TryGetValue(source, out SFXPlayback owner) && owner == playback)
            StopSFX(source);
        playback.Source = null;
    }

    private void FinishSFXPlayback(AudioSource source, bool succeeded)
    {
        if (ReferenceEquals(source, null)) return;
        if (!sfxPlaybacks.TryGetValue(source, out SFXPlayback playback)) return;
        CompleteSFXPlayback(playback, succeeded);
        playback.Source = null;
        sfxPlaybacks.Remove(source);
    }

    private void CompleteSFXPlayback(SFXPlayback playback, bool succeeded)
    {
        if (playback.IsDone) return;
        playback.Succeeded = succeeded;
        playback.IsDone = true;
        if (playback.ScriptName != null &&
            scriptSfx.TryGetValue(playback.ScriptName, out SFXPlayback current) && current == playback)
            scriptSfx.Remove(playback.ScriptName);
    }
    // 停止并回收音效
    public void StopSFX(AudioSource source)
    {
        if (source == null)
        {
            Debug.LogWarning("[MusicManager] StopSFX: source 为 null");
            return;
        }

        if (SFXList.Contains(source))
        {
            FinishSFXPlayback(source, false);
            SFXList.Remove(source);
            startedSfx.Remove(source);
            sfxStartDeadlines.Remove(source);
            try
            {
                source.Stop();
                source.clip = null;

               
                GameObject sourceObj = null;
                try
                {
                    sourceObj = source.gameObject;
                }
                catch (MissingReferenceException)
                {
                    Debug.LogWarning("[MusicManager] StopSFX: 音效对象已被销毁");
                    return;
                }

                if (sourceObj != null)
                {
                    PoolManager.GetInstance().PushObj(SoundPoolKey, sourceObj);
                }
            }
            catch (MissingReferenceException)
            {
                Debug.LogWarning("[MusicManager] StopSFX: 音效对象在操作过程中被销毁");
            }
        }
    }

    // 检测音效是否结束
    private void CheckSFXEnd()
    {
        for (int i = SFXList.Count - 1; i >= 0; --i)
        {
            AudioSource source = SFXList[i];
            
            //检查 AudioSource 和 GameObject 是否已被销毁
            if (source == null)
            {
                startedSfx.Remove(source);
                sfxStartDeadlines.Remove(source);
                FinishSFXPlayback(source, false);
                SFXList.RemoveAt(i);
                continue;
            }

            //使用 try-catch 来安全地检查 GameObject 是否有效
            GameObject sourceObj = null;
            try
            {
                sourceObj = source.gameObject;
                if (sourceObj == null)
                {
                    startedSfx.Remove(source);
                    sfxStartDeadlines.Remove(source);
                    FinishSFXPlayback(source, false);
                    SFXList.RemoveAt(i);
                    continue;
                }
            }
            catch (MissingReferenceException)
            {
                // 对象已被销毁
                startedSfx.Remove(source);
                sfxStartDeadlines.Remove(source);
                FinishSFXPlayback(source, false);
                SFXList.RemoveAt(i);
                continue;
            }

            //检查 AudioSource 是否仍在播放
            bool isPlaying = false;
            try
            {
                isPlaying = source.isPlaying;
            }
            catch (MissingReferenceException)
            {
                // 对象已被销毁
                startedSfx.Remove(source);
                sfxStartDeadlines.Remove(source);
                FinishSFXPlayback(source, false);
                SFXList.RemoveAt(i);
                continue;
            }

            // A backend may report false while Play is still starting. Do not cancel it.
            if (isPlaying)
            {
                startedSfx.Add(source);
                if (sfxPlaybacks.TryGetValue(source, out SFXPlayback playback)) playback.HasStarted = true;
            }
            if (AudioListener.pause || !Application.isFocused) continue;
            if (!isPlaying && !startedSfx.Contains(source) &&
                sfxStartDeadlines.TryGetValue(source, out float deadline) &&
                Time.realtimeSinceStartup < deadline) continue;

            if (!isPlaying)
            {
                FinishSFXPlayback(source, startedSfx.Contains(source));
                // 停止并回收
                try
                {
                    source.Stop();
                    source.clip = null; // 清理引用，防止内存泄漏

                    // 再次验证对象是否有效，防止已销毁的对象被推回对象池
                    if (source != null && sourceObj != null)
                    {
                        // 还给对象池（PushObj 内部会进行安全检查）
                        PoolManager.GetInstance().PushObj(SoundPoolKey, sourceObj);
                    }
                }
                catch (MissingReferenceException)
                {
                    // 对象在操作过程中被销毁，直接移除即可
                    Debug.LogWarning("[MusicManager] 音效对象在回收过程中被销毁");
                }

                // 从列表中移除
                startedSfx.Remove(source);
                sfxStartDeadlines.Remove(source);
                FinishSFXPlayback(source, false);
                SFXList.RemoveAt(i);
            }
        }
    }
    
    /// <summary>
    /// 清理所有音效（用于场景切换时）
    /// </summary>
    public void ClearAllSFX()
    {
        ++sfxGeneration;
        foreach (SFXPlayback playback in pendingPlaybacks) CompleteSFXPlayback(playback, false);
        pendingPlaybacks.Clear();
        foreach (AudioSource source in SFXList) FinishSFXPlayback(source, false);
        startedSfx.Clear();
        sfxStartDeadlines.Clear();
        for (int i = SFXList.Count - 1; i >= 0; --i)
        {
            if (SFXList[i] != null && SFXList[i].gameObject != null)
            {
                SFXList[i].Stop();
                SFXList[i].clip = null;
                // 不推回对象池，因为场景切换时对象可能已被销毁
            }
        }
        SFXList.Clear();
    }
    #endregion
}
