using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace VNStoryEditor
{
    [Serializable]
    public sealed class StoryAssetCatalog
    {
        public string[] backgrounds = Array.Empty<string>();
        public string[] portraits = Array.Empty<string>();
        public string[] heads = Array.Empty<string>();
        public string[] music = Array.Empty<string>();
        public string[] sfx = Array.Empty<string>();
        public string[] voice = Array.Empty<string>();
        private readonly Dictionary<string, string> musicGallery = new Dictionary<string, string>(StringComparer.Ordinal);
        private StoryRemoteAssetManifest remoteManifest;

        internal void UseRemoteManifest(StoryRemoteAssetManifest manifest) => remoteManifest = manifest;

        internal IEnumerable<KeyValuePair<string, string>> MusicGallery => musicGallery;

        internal string GalleryIdFor(string track) => track.Length == 0 ? "" :
            musicGallery.FirstOrDefault(entry => entry.Value == track).Key ?? "";

        internal void ReadMusicGallery()
        {
            musicGallery.Clear();
            VNProjectConfig config = VNProjectConfig.Instance;
            if (config == null) return;
            var gallery = Resources.Load<MusicDataContainer>(config.Music_DataPath + "/MusicDataContainer");
            if (gallery?.musicList == null) return;
            foreach (VNMusic entry in gallery.musicList)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                string track = MusicName(entry.musicPath, config.BgmResPath);
                if (track.Length == 0 && entry.music != null && music.Contains(entry.music.name)) track = entry.music.name;
                if (!musicGallery.ContainsKey(entry.name)) musicGallery.Add(entry.name, track);
            }
            music = Order(music.Concat(musicGallery.Values.Where(track => track.Length > 0)));
        }

        internal void AddMusicAddresses(IEnumerable<string> addresses)
        {
            VNProjectConfig config = VNProjectConfig.Instance;
            if (config == null) return;
            music = Order(music.Concat(addresses.Select(address => MusicName(address, config.BgmResPath)).Where(track => track.Length > 0)));
        }

        private static string MusicName(string address, string folder)
        {
            if (string.IsNullOrEmpty(address)) return "";
            string prefix = folder.TrimEnd('/') + "/";
            return address.StartsWith(prefix, StringComparison.Ordinal) ? address.Substring(prefix.Length) : "";
        }

        private static string[] Order(IEnumerable<string> names) => names.Distinct().OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        public string[] ResourcesFor(StoryMaterialKind kind)
        {
            string[] local = kind == StoryMaterialKind.Background ? backgrounds : kind == StoryMaterialKind.Music ? music : sfx;
            return remoteManifest == null ? local : Order(local.Concat(remoteManifest.Assets.Where(asset => asset.Kind == kind).Select(asset => asset.Name)));
        }

        public bool Contains(StoryMaterialKind kind, string name) => ResourcesFor(kind).Contains(name, StringComparer.Ordinal);

#if UNITY_EDITOR
        internal void ReadProjectMusic()
        {
            VNProjectConfig config = VNProjectConfig.Instance;
            if (config != null) music = Names(config.BgmResPath, "t:AudioClip");
        }

        public static StoryAssetCatalog Read()
        {
            VNProjectConfig config = VNProjectConfig.Instance;
            string[] portraitFiles = Find(config.CharacterResPath, "t:CharacterProfile");
            var profiles = portraitFiles.Select(AssetDatabase.LoadAssetAtPath<CharacterProfile>).Where(profile => profile != null).ToArray();
            return new StoryAssetCatalog
            {
                backgrounds = Names(config.BackgroundResPath, "t:Texture2D"),
                music = Names(config.BgmResPath, "t:AudioClip"),
                sfx = Names(config.SFXResPath, "t:AudioClip"),
                voice = Names(config.VoiceResPath, "t:AudioClip"),
                portraits = Order(profiles.SelectMany(profile => profile.ElementSprites
                    .Select(sprite => $"{profile.CharacterID}_{sprite.Element}")).Prepend("hide")),
                heads = Order(profiles.SelectMany(profile => profile.HeadSprites
                    .Select(sprite => $"{profile.CharacterID}_{sprite.Element}")).Prepend("hide"))
            };
        }

        public static string ImportFile(StoryMaterialKind kind, string source, StoryAssetCatalog current)
        {
            bool background = kind == StoryMaterialKind.Background;
            string extension = Path.GetExtension(source).ToLowerInvariant();
            string[] allowed = background ? new[] { ".png", ".jpg", ".jpeg" } : new[] { ".wav", ".ogg", ".mp3", ".aif", ".aiff" };
            if (!allowed.Contains(extension)) throw new IOException("此文件格式不适用于所选资源类别。");
            string name = Path.GetFileNameWithoutExtension(source);
            if (string.IsNullOrWhiteSpace(name) || !StoryMaterials.ValidName(name) || name != name.Trim())
                throw new IOException("文件名不能包含命令分隔符或首尾空格。");
            if (current.ResourcesFor(kind).Contains(name, StringComparer.OrdinalIgnoreCase))
                throw new IOException($"已存在同名素材 {name}。可以从素材列表选择它，或为新文件改名后导入。");

            VNProjectConfig config = VNProjectConfig.Instance;
            string subfolder = background ? config.BackgroundResPath : kind == StoryMaterialKind.Music ? config.BgmResPath : config.SFXResPath;
            string resourceRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources"));
            string target = Path.GetFullPath(Path.Combine(resourceRoot, subfolder, name + extension));
            if (!target.StartsWith(resourceRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("素材导入路径必须位于当前项目的 Resources 下。");
            for (string candidate = target; candidate != null; candidate = Path.GetDirectoryName(candidate))
            {
                if ((File.Exists(candidate) || Directory.Exists(candidate)) && (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException($"素材导入路径包含链接：{candidate}");
            }
            if (File.Exists(target) || Directory.Exists(target) || File.Exists(target + ".meta"))
                throw new IOException($"素材目标已存在：{target}");

            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(source, target, false);
            string assetPath = "Assets" + target.Substring(Application.dataPath.Length).Replace('\\', '/');
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (background && AssetImporter.GetAtPath(assetPath) is TextureImporter texture)
            {
                texture.textureType = TextureImporterType.Sprite;
                texture.spriteImportMode = SpriteImportMode.Single;
                texture.SaveAndReimport();
            }
            if ((background && AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null) ||
                (!background && AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath) == null))
                throw new IOException($"Unity 没有将该文件识别为可播放的素材：{assetPath}");
            return name;
        }

        private static string[] Find(string path, string filter)
        {
            string[] roots = new[] { $"Assets/Resources/{path}", $"Assets/RemoteContent/{path}" }
                .Where(AssetDatabase.IsValidFolder).ToArray();
            return roots.Length == 0 ? Array.Empty<string>() : AssetDatabase.FindAssets(filter, roots)
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        }

        private static string[] Names(string path, string filter) => Order(Find(path, filter).Select(Path.GetFileNameWithoutExtension));
#endif
    }
}
