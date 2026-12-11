using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace VNStoryEditor
{
    internal sealed class StoryRemoteAssets : IVNPreviewResourceProvider, IDisposable
    {
        private sealed class Download
        {
            public Texture2D Texture;
            public Sprite Sprite;
            public AudioClip Audio;
        }

        private readonly Dictionary<string, StoryRemoteAssetManifest.Asset> byPath;
        private readonly Dictionary<StoryRemoteAssetManifest.Asset, Download> cache = new Dictionary<StoryRemoteAssetManifest.Asset, Download>();
        private readonly Dictionary<StoryRemoteAssetManifest.Asset, UnityWebRequest> inFlight = new Dictionary<StoryRemoteAssetManifest.Asset, UnityWebRequest>();
        private readonly Action<string> reportError;
        private bool disposed;

        internal StoryRemoteAssets(StoryRemoteAssetManifest manifest, Action<string> reportError)
        {
            this.reportError = reportError;
            byPath = manifest.Assets.ToDictionary(asset => ResourcePath(asset.Kind, asset.Name), StringComparer.Ordinal);
        }

        public bool Handles(string key, Type assetType) => !disposed && byPath.TryGetValue(key, out var source) &&
            (source.Kind == StoryMaterialKind.Background ? assetType == typeof(Sprite) || assetType == typeof(Texture2D) : assetType == typeof(AudioClip));

        public Object GetCached(string key, Type assetType)
        {
            if (!Handles(key, assetType) || !cache.TryGetValue(byPath[key], out Download value)) return null;
            if (assetType == typeof(Sprite)) return value.Sprite;
            if (assetType == typeof(Texture2D)) return value.Texture;
            return value.Audio;
        }

        public IEnumerator Load(string key, Type assetType, Action<Object> callback)
        {
            if (Handles(key, assetType)) yield return DownloadIfNeeded(byPath[key]);
            callback(GetCached(key, assetType));
        }

        internal IEnumerator Prepare(StoryDocument chapter, int selectedIndex, Action<string> completed)
        {
            var needed = new List<StoryRemoteAssetManifest.Asset>();
            var seen = new HashSet<StoryRemoteAssetManifest.Asset>();
            for (int index = selectedIndex; index < Math.Min(chapter.Rows.Count, selectedIndex + 6); index++)
            {
                foreach (var source in References(chapter.Rows[index]))
                    if (seen.Add(source)) needed.Add(source);
            }

            // Fast-forward reconstructs the preceding backdrop and music for previews started mid-chapter.
            var precedingKinds = new HashSet<StoryMaterialKind>();
            for (int index = selectedIndex - 1; index >= 0 && precedingKinds.Count < 2; index--)
            {
                foreach (var source in References(chapter.Rows[index]).Reverse())
                {
                    if (source.Kind != StoryMaterialKind.Sound && precedingKinds.Add(source.Kind) && seen.Add(source))
                        needed.Add(source);
                }
            }

            foreach (var source in needed)
            {
                yield return DownloadIfNeeded(source);
                if (!cache.ContainsKey(source))
                {
                    completed($"无法加载{StoryMaterials.KindName(source.Kind)}「{source.Name}」。请核对临时链接和 COS 跨域设置。");
                    yield break;
                }
            }
            completed(null);
        }

        private IEnumerable<StoryRemoteAssetManifest.Asset> References(StoryRow row)
        {
            if (TryReference(StoryMaterialKind.Background, row[StoryField.Background], out var backdrop)) yield return backdrop;
            if (TryReference(StoryMaterialKind.Music, StoryBgm.ResourceName(row[StoryField.BGM].Trim()), out var music)) yield return music;
            foreach (var reference in CommandReferences(row[StoryField.Command], '&', 0)) yield return reference;
        }

        private IEnumerable<StoryRemoteAssetManifest.Asset> CommandReferences(string commands, char separator, int depth)
        {
            if (depth > 16 || !StoryFlow.TrySplit(commands, separator, out var parts)) yield break;
            foreach (string part in parts)
            {
                string action = part.Trim();
                int left = action.IndexOf('(');
                if (left <= 0 || !action.EndsWith(")", StringComparison.Ordinal)) continue;
                string name = action.Substring(0, left).Trim().ToLowerInvariant();
                string args = action.Substring(left + 1, action.Length - left - 2);
                if (name == "parallel" || name == "choice")
                {
                    int pipe = name == "choice" ? args.IndexOf('|') : -1;
                    if (name == "parallel" || pipe >= 0)
                        foreach (var reference in CommandReferences(args.Substring(pipe + 1), name == "parallel" ? ';' : '&', depth + 1))
                            yield return reference;
                    continue;
                }
                if (!StoryFlow.TrySplit(args, ',', out var values)) continue;
                if ((name == "bgfade" || name == "blinkfocus" || name == "memoryblur" || name == "panorama" ||
                     name == "panoramachoice" || name == "blacktransition") &&
                    TryReference(StoryMaterialKind.Background, values[0], out var image)) yield return image;
                if (name == "playsfx" && TryReference(StoryMaterialKind.Sound, values[0], out var sound)) yield return sound;
                if (name == "sfx" && values.Count > 1 && !values[0].Trim().Equals("stop", StringComparison.OrdinalIgnoreCase) &&
                    TryReference(StoryMaterialKind.Sound, values[1], out var immediate)) yield return immediate;
            }
        }

        private bool TryReference(StoryMaterialKind kind, string name, out StoryRemoteAssetManifest.Asset asset) =>
            byPath.TryGetValue(ResourcePath(kind, name.Trim()), out asset);

        private IEnumerator DownloadIfNeeded(StoryRemoteAssetManifest.Asset source)
        {
            if (disposed || cache.ContainsKey(source)) yield break;
            if (inFlight.ContainsKey(source))
            {
                while (!disposed && inFlight.ContainsKey(source)) yield return null;
                yield break;
            }

            bool image = source.Kind == StoryMaterialKind.Background;
            using (var request = image ? UnityWebRequestTexture.GetTexture(source.Url.AbsoluteUri, true) :
                UnityWebRequestMultimedia.GetAudioClip(source.Url.AbsoluteUri, AudioFormat(source.Format)))
            {
                request.timeout = 30;
                request.redirectLimit = 0;
                inFlight.Add(source, request);
                try
                {
                    UnityWebRequestAsyncOperation operation = null;
                    try { operation = request.SendWebRequest(); }
                    catch (InvalidOperationException) { /* The Player may disallow HTTP in its network settings. */ }
                    if (operation != null) yield return operation;
                    if (disposed || !inFlight.TryGetValue(source, out var running) || running != request) yield break;
                    if (operation == null || request.result != UnityWebRequest.Result.Success)
                    {
                        reportError($"读取{StoryMaterials.KindName(source.Kind)}「{source.Name}」失败（HTTP {request.responseCode}）。");
                        yield break;
                    }

                    var result = new Download();
                    if (image)
                    {
                        result.Texture = DownloadHandlerTexture.GetContent(request);
                        if (result.Texture != null)
                        {
                            result.Texture.name = source.Name;
                            result.Sprite = Sprite.Create(result.Texture, new Rect(0, 0, result.Texture.width, result.Texture.height),
                                Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
                            result.Sprite.name = source.Name;
                        }
                    }
                    else
                    {
                        result.Audio = DownloadHandlerAudioClip.GetContent(request);
                        if (result.Audio != null)
                        {
                            if (result.Audio.loadState == AudioDataLoadState.Unloaded) result.Audio.LoadAudioData();
                            float deadline = Time.realtimeSinceStartup + 10f;
                            while (!disposed && result.Audio.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < deadline)
                                yield return null;
                            if (disposed || result.Audio.loadState != AudioDataLoadState.Loaded ||
                                !inFlight.TryGetValue(source, out var pending) || pending != request)
                            {
                                Object.Destroy(result.Audio);
                                reportError($"音频「{source.Name}」尚未完成解码。");
                                yield break;
                            }
                            result.Audio.name = source.Name;
                        }
                    }
                    if (result.Sprite != null || result.Audio != null) cache.Add(source, result);
                    else reportError($"无法解码{StoryMaterials.KindName(source.Kind)}「{source.Name}」。");
                }
                finally
                {
                    if (inFlight.TryGetValue(source, out var running) && running == request) inFlight.Remove(source);
                }
            }
        }

        private static string ResourcePath(StoryMaterialKind kind, string name)
        {
            VNProjectConfig config = VNProjectConfig.Instance;
            string folder = kind == StoryMaterialKind.Background ? config.BackgroundResPath :
                kind == StoryMaterialKind.Music ? config.BgmResPath : config.SFXResPath;
            return folder + "/" + name;
        }

        private static AudioType AudioFormat(string format) => format == "mp3" ? AudioType.MPEG :
            format == "ogg" ? AudioType.OGGVORBIS : AudioType.WAV;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CancelDownloads();
            foreach (var resource in cache.Values)
            {
                if (resource.Sprite != null) Object.Destroy(resource.Sprite);
                if (resource.Texture != null) Object.Destroy(resource.Texture);
                if (resource.Audio != null) Object.Destroy(resource.Audio);
            }
            cache.Clear();
        }

        internal void CancelDownloads()
        {
            foreach (var request in inFlight.Values)
            {
                request.Abort();
                request.Dispose();
            }
            inFlight.Clear();
        }
    }
}
