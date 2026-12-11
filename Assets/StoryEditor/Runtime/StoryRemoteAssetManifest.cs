using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace VNStoryEditor
{
    internal sealed class StoryRemoteAssetManifest
    {
        internal const string Schema = "vn-story-assets/v1";
        internal sealed class Asset
        {
            public StoryMaterialKind Kind { get; }
            public string Name { get; }
            public Uri Url { get; }
            public string Format { get; }

            public Asset(StoryMaterialKind kind, string name, Uri url, string format)
            {
                Kind = kind;
                Name = name;
                Url = url;
                Format = format;
            }
        }

        internal string ProjectId { get; }
        internal IReadOnlyList<Asset> Assets { get; }

        private StoryRemoteAssetManifest(string projectId, IReadOnlyList<Asset> assets)
        {
            ProjectId = projectId;
            Assets = assets;
        }

        internal static StoryRemoteAssetManifest Parse(string json)
            => Parse(JObject.Parse(json.TrimStart('\uFEFF')));

        internal static StoryRemoteAssetManifest Parse(JObject manifest)
        {
            if ((string)manifest["schema"] != Schema)
                throw new InvalidDataException("素材清单的 schema 应为 vn-story-assets/v1。");
            string project = ((string)manifest["projectId"] ?? "").Trim();
            if (project.Length == 0) throw new InvalidDataException("素材清单缺少 projectId。");
            if (!(manifest["assets"] is JArray entries)) throw new InvalidDataException("素材清单缺少 assets 数组。");

            var assets = new List<Asset>();
            var keys = new HashSet<(StoryMaterialKind, string)>();
            foreach (JToken entry in entries)
            {
                int line = assets.Count + 1;
                if (!(entry is JObject record)) throw new InvalidDataException($"素材第 {line} 项应为对象。");
                string kindText = ((string)record["kind"] ?? "").Trim().ToLowerInvariant();
                StoryMaterialKind kind;
                switch (kindText)
                {
                    case "background": kind = StoryMaterialKind.Background; break;
                    case "bgm": kind = StoryMaterialKind.Music; break;
                    case "sfx": kind = StoryMaterialKind.Sound; break;
                    default: throw new InvalidDataException($"素材第 {line} 项的类别应为 background、bgm 或 sfx。");
                }
                string name = ((string)record["name"] ?? "").Trim();
                if (name.Length == 0 || !StoryMaterials.ValidName(name)) throw new InvalidDataException($"素材第 {line} 项的资源名无效。");
                if (!keys.Add((kind, name))) throw new InvalidDataException($"素材清单存在重复资源名：{kindText}/{name}。");
                if (!Uri.TryCreate((string)record["url"], UriKind.Absolute, out Uri url) || !IsDownloadUrl(url))
                    throw new InvalidDataException($"素材第 {line} 项需要 HTTPS 下载地址。本机 HTTP 仅用于测试。");
                string format = ((string)record["format"] ?? Path.GetExtension(url.AbsolutePath)).Trim().TrimStart('.').ToLowerInvariant();
                string[] supported = kind == StoryMaterialKind.Background ? new[] { "png", "jpg", "jpeg" } : new[] { "mp3", "wav", "ogg" };
                if (!supported.Contains(format)) throw new InvalidDataException($"素材第 {line} 项格式无效，请核对 format。");
                assets.Add(new Asset(kind, name, url, format));
            }
            return new StoryRemoteAssetManifest(project, assets.AsReadOnly());
        }

        internal bool Matches(StoryRemoteAssetManifest other) => other != null && ProjectId == other.ProjectId &&
            Assets.Count == other.Assets.Count && Assets.Zip(other.Assets, (a, b) =>
                a.Kind == b.Kind && a.Name == b.Name && a.Format == b.Format && a.Url.AbsoluteUri == b.Url.AbsoluteUri).All(match => match);

        internal static bool IsDownloadUrl(Uri url) => url.UserInfo.Length == 0 && url.Fragment.Length == 0 &&
            (url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback));
    }

    internal sealed class StoryRemoteCatalogSource
    {
        internal const string Schema = "vn-story-catalog-source/v1";
        internal string ProjectId { get; }
        internal string CatalogUrl { get; }

        internal StoryRemoteCatalogSource(string projectId, string catalogUrl)
        {
            if (string.IsNullOrWhiteSpace(projectId) || !Uri.TryCreate(catalogUrl, UriKind.Absolute, out Uri uri) ||
                !StoryRemoteAssetManifest.IsDownloadUrl(uri) || uri.Query.Length > 0)
                throw new InvalidDataException("素材库配置需要 projectId 和不带查询参数的 HTTPS catalogUrl。本机 HTTP 仅用于测试。");
            ProjectId = projectId.Trim();
            CatalogUrl = uri.AbsoluteUri + "?projectId=" + Uri.EscapeDataString(ProjectId);
        }

        internal static StoryRemoteCatalogSource FromLaunchUrl(string launchUrl)
        {
            if (!Uri.TryCreate(launchUrl, UriKind.Absolute, out Uri uri)) return null;
            string projectId = null;
            string catalogUrl = null;
            foreach (string parameter in uri.Query.TrimStart('?').Split('&'))
            {
                string[] pair = parameter.Split(new[] { '=' }, 2);
                if (pair.Length != 2) continue;
                if (pair[0] == "projectId") projectId = Uri.UnescapeDataString(pair[1]);
                if (pair[0] == "catalogUrl") catalogUrl = Uri.UnescapeDataString(pair[1]);
            }
            return catalogUrl == null ? null : new StoryRemoteCatalogSource(projectId, catalogUrl);
        }
    }
}
