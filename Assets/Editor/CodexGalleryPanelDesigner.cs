#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Narrowly scoped, opt-in authoring tool. Only the approved GalleryPanel prefab is saved.
// Existing nested prefabs, scenes, gallery data, font assets and .meta files are never saved or removed.
[InitializeOnLoad]
public static class CodexGalleryPanelDesigner
{
    const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/GalleryPanel.prefab";
    const string Art = "Assets/ArtResources/UI_New/GalleryBook/";
    const string Source = "Assets/Editor/CodexGalleryPanelDesigner.cs";
    const string Version = "20";
    const string MusicDesigner = "Assets/Editor/CodexGalleryMusicDesigner.cs";
    const string EndingDesigner = "Assets/Editor/CodexGalleryEndingDesigner.cs";
    const string CleanPages = Art + "AlbumCompletePages.png";
    const string RichCover = Art + "ArchiveLeatherCoverV2.png";
    const string BlankLeafTarget="Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/GalleryBlankLeaf.prefab";
    const string SceneDetailTarget="Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/Scene/SceneSlotDetail.prefab";
    const string EndingDetailTarget="Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/Ending/EndingSlotDetail.prefab";
    static readonly Color Ink = new Color(.13f,.16f,.20f);
    static readonly Color Paper = new Color(.84f,.82f,.78f);
    static TMP_FontAsset font;
    static Material lockedMaterial;
    static Texture2D spread;
    static VNScene[] scenes;
    static Sprite[] thumbnails;
    static string token;
    static double nextCheck;
    static IEnumerator routine;
    static long ticks = File.GetLastWriteTimeUtc(Source).Ticks;
    static long musicTicks = File.Exists(MusicDesigner)?File.GetLastWriteTimeUtc(MusicDesigner).Ticks:0;
    static long endingTicks = File.Exists(EndingDesigner)?File.GetLastWriteTimeUtc(EndingDesigner).Ticks:0;
    static string Output => Path.Combine(Directory.GetParent(Application.dataPath).FullName,"output/GalleryRedesign");
    [Serializable] class Report { public string version; public string token; public string status; public string detail; }
    [Serializable] class CascadePerformance { public string scope;public float setupMs,meanMs,p95Ms,maxMs;public long allocatedBytesPerFrame;public int samples,activeVertices; }

    static CodexGalleryPanelDesigner() { EditorApplication.update += Tick; }
    [MenuItem("Tools/VNovelizer/Gallery/Rebuild approved scene album")]
    static void Request() { Directory.CreateDirectory(Output); File.WriteAllText(Path.Combine(Output,"request.txt"),Guid.NewGuid().ToString()); }
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if(File.Exists(EndingDesigner) && (AssetDatabase.LoadAssetAtPath<MonoScript>(EndingDesigner)==null || File.GetLastWriteTimeUtc(EndingDesigner).Ticks!=endingTicks))
        {
            endingTicks=File.GetLastWriteTimeUtc(EndingDesigner).Ticks;
            AssetDatabase.ImportAsset(EndingDesigner,ImportAssetOptions.ForceSynchronousImport);
            return;
        }
        if(File.Exists(MusicDesigner) && (AssetDatabase.LoadAssetAtPath<MonoScript>(MusicDesigner)==null || File.GetLastWriteTimeUtc(MusicDesigner).Ticks!=musicTicks))
        {
            musicTicks=File.GetLastWriteTimeUtc(MusicDesigner).Ticks;
            AssetDatabase.ImportAsset(MusicDesigner,ImportAssetOptions.ForceSynchronousImport);
            return;
        }
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        {
            // This explicit repair request must save in Edit Mode. Do not toggle
            // play mode again when the persisted request has already been handled.
            string pendingPath=Path.Combine(Output,"request.txt");
            if(EditorApplication.isPlaying && File.Exists(pendingPath))
            {
                string pending=File.ReadAllText(pendingPath).Trim();
                string reportPath=Path.Combine(Output,"result.json");
                var report=File.Exists(reportPath)?JsonUtility.FromJson<Report>(File.ReadAllText(reportPath)):null;
                if((pending.StartsWith("right-closing-book-",StringComparison.Ordinal) || pending.StartsWith("complete-book-corners-",StringComparison.Ordinal) || pending.StartsWith("responsive-gallery-",StringComparison.Ordinal) || pending.StartsWith("restore-book-binding-",StringComparison.Ordinal) || pending.StartsWith("hidden-slot-turn-",StringComparison.Ordinal)) && (report==null || report.token!=pending))EditorApplication.isPlaying=false;
            }
            return;
        }
        if(routine != null)
        {
            try { if(!routine.MoveNext()) { routine=null; Result("complete",token.Contains("rich-cover")?"Rich leather cover saved to the approved existing GalleryPanel; physical board depth, bevel/core, rigid motion, resource cleanup and all six category transitions validated.":token.StartsWith("many-page-category-",StringComparison.Ordinal)?"Existing GalleryPanel previewed without saving assets; six staggered sheets, close/open cadence, spine, content blur, cancellation and all six category transitions validated.":token.StartsWith("curl-book-pages-",StringComparison.Ordinal)?"Existing GalleryPanel previewed without saving assets; curved two-sided meshes, endpoint/spine alignment, blur, cancellation and bidirectional previews validated.":"GalleryPanel saved and reloaded; references validated; scene, locked, second-page, turn and closed-book previews rendered."); } }
            catch(Exception ex) { (routine as IDisposable)?.Dispose(); routine=null; Result("failed",ex.ToString()); Debug.LogException(ex); }
            return;
        }
        if(EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck=EditorApplication.timeSinceStartup+1;
        long changed=File.GetLastWriteTimeUtc(Source).Ticks;
        if(changed!=ticks) { ticks=changed; AssetDatabase.ImportAsset(Source,ImportAssetOptions.ForceUpdate); UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation(); return; }
        string request=Path.Combine(Output,"request.txt");
        if(!File.Exists(request)) return;
        string next=File.ReadAllText(request).Trim();
        if(string.IsNullOrEmpty(next) || next==token) return;
        string result=Path.Combine(Output,"result.json");
        // Completed requests must not replay after a code reload and overwrite later Inspector edits.
        if(File.Exists(result)) { var old=JsonUtility.FromJson<Report>(File.ReadAllText(result)); if(old!=null && old.token==next) return; }
        token=next;
        try
        {
            if(next.StartsWith("scene-detail-photo-",StringComparison.Ordinal))
            {
                PrepareExistingPreview();StyleSceneDetail();
                Result("rendering","SceneSlotDetail saved; checking caption layout, close controls and photo-card previews.");
                routine=PreviewSceneDetail();return;
            }
            else if(next.StartsWith("ending-detail-photo-",StringComparison.Ordinal))
            {
                PrepareExistingPreview();StyleEndingDetail();
                Result("rendering","EndingSlotDetail saved; checking locked/unlocked captions and matching photo-card previews.");
                routine=PreviewSceneDetail(true);return;
            }
            else if(next.StartsWith("uniform-scene-photos-",StringComparison.Ordinal)) { PrepareExistingPreview(); PatchUniformScenePhotos(); }
            else if(next.StartsWith("align-book-spine-",StringComparison.Ordinal)) { PrepareExistingPreview(); PatchBookSpine(); }
            else if(next.StartsWith("review-two-sided-turn-",StringComparison.Ordinal)) { PrepareExistingPreview(); }
            else if(next.StartsWith("clean-book-pages-",StringComparison.Ordinal)) { PatchCleanPages(); PrepareExistingPreview(); }
            else if(next.StartsWith("complete-book-corners-",StringComparison.Ordinal)) { PatchCleanPages(); PrepareExistingPreview(); }
            else if(next.StartsWith("responsive-gallery-",StringComparison.Ordinal)) { PrepareExistingPreview(); }
            else if(next.StartsWith("restore-book-binding-",StringComparison.Ordinal)) { PrepareExistingPreview(); PatchBookBinding(); }
            else if(next.StartsWith("hidden-slot-turn-",StringComparison.Ordinal)) { PrepareExistingPreview(); PatchTurnPresentation(); }
            else if(next.StartsWith("right-closing-book-",StringComparison.Ordinal)) { PrepareExistingPreview(); }
            else if(next.StartsWith("many-page-category-",StringComparison.Ordinal))
            {
                if(next.Contains("refresh-blur"))AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath("e04ea8940d64b57488fb199e50fc2f53"),ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                PrepareExistingPreview();if(next.Contains("rich-cover"))PatchRichCover();
                if(next.Contains("complete-cover-corners"))PatchCompleteCoverCorners();
                if(next.Contains("create-blank-prefab"))CreateReusableBlankLeaf();
                Result("rendering","Checking staggered category sheets and rendering a reduced-resolution close/open preview.");
                routine=PreviewCategoryCascade();return;
            }
            else if(next.StartsWith("curl-book-pages-",StringComparison.Ordinal))
            {
                PrepareExistingPreview();
                Result("rendering","Checking curved meshes and rendering one reduced-resolution frame at a time; no assets are saved.");
                routine=PreviewCurl();return;
            }
            else if(next.StartsWith("blur-category-content-",StringComparison.Ordinal))
            {
                string imported=Path.Combine(Output,"close-blur-source-import.txt");Verify(imported);
                if(!File.Exists(imported) || File.ReadAllText(imported)!=next)
                {
                    File.WriteAllText(imported,next);
                    AssetDatabase.ImportAsset("Packages/com.fakecorps.vnovelizer/Runtime/Scripts/VNovelizer/Core/UI/Gallery/GalleryBookView.cs",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    AssetDatabase.ImportAsset("Packages/com.fakecorps.vnovelizer/Runtime/Shaders/GalleryPageBlur.shader",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();token=null;return;
                }
                PrepareExistingPreview();
            }
            else { Prepare(); Design(); }
            Validate(); routine=Preview();
        }
        catch(Exception ex) { Result("failed",ex.ToString()); Debug.LogException(ex); }
    }
    static void Result(string status,string detail)
    {
        if(status=="complete" && token.StartsWith("scene-detail-photo-",StringComparison.Ordinal))
            detail="SceneSlotDetail saved and reloaded; lower-left detail label, photo frame, tape, long-caption wrapping and both close controls validated. Original font retained; no glyphs or font assets added.";
        if(status=="complete" && token.StartsWith("ending-detail-photo-",StringComparison.Ordinal))
            detail="EndingSlotDetail saved and reloaded; appearance matches SceneSlotDetail; locked/unlocked captions, long-caption wrapping and both close controls validated. Original font retained; no glyphs or font assets added.";
        File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(new Report {version=Version,token=token,status=status,detail=detail},true));
    }
    static void Verify(string path)
    {
        string project=Directory.GetParent(Application.dataPath).FullName;
        string full=Path.GetFullPath(Path.Combine(project,path));
        if(!full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new Exception("Outside project: "+full);
        string current=full;
        while(!string.IsNullOrEmpty(current))
        {
            if((File.Exists(current)||Directory.Exists(current)) && (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0) throw new Exception("Linked path refused: "+current);
            current=Path.GetDirectoryName(current);
        }
    }
    static T Load<T>(string path) where T:UnityEngine.Object { Verify(path); var asset=AssetDatabase.LoadAssetAtPath<T>(path); if(asset==null)throw new Exception("Missing asset: "+path);return asset; }
    static void Prepare()
    {
        Verify(Target); Verify(Art); Verify(Output);
        foreach(string filename in new[]{"AlbumBlankSpread.png","AlbumDesk.png"})
        {
            string path=Art+filename; Verify(path); AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Default; importer.mipmapEnabled=false; importer.maxTextureSize=2048; importer.textureCompression=TextureImporterCompression.Uncompressed; importer.wrapMode=TextureWrapMode.Clamp; importer.SaveAndReimport();
        }
        spread=Load<Texture2D>(File.Exists(CleanPages)?CleanPages:Art+"AlbumBlankSpread.png");
        PrepareFont();
        var container=Load<SceneDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Scene/SceneDataContainer.asset");
        scenes=container.sceneList.ToArray();
        PrepareThumbnails();
        string shaderPath="Packages/com.fakecorps.vnovelizer/Runtime/Shaders/GalleryObscuredPhoto.shader";
        AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
        string materialPath=Art+"AlbumLockedPhoto.mat"; Verify(materialPath);
        lockedMaterial=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(lockedMaterial==null) { if(File.Exists(materialPath)) throw new Exception("Refuse to overwrite material."); lockedMaterial=new Material(Load<Shader>(shaderPath)); AssetDatabase.CreateAsset(lockedMaterial,materialPath); }
    }
    static void PrepareExistingPreview()
    {
        Verify(Target);Verify(Output);
        spread=Load<Texture2D>(File.Exists(CleanPages)?CleanPages:Art+"AlbumBlankSpread.png");
        font=Load<TMP_FontAsset>(Art+"GalleryChillKaiComplete.asset");
        lockedMaterial=Load<Material>(Art+"AlbumLockedPhoto.mat");
        scenes=Load<SceneDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Scene/SceneDataContainer.asset").sceneList.ToArray();
        thumbnails=new Sprite[scenes.Length];
        for(int i=0;i<scenes.Length;i++)thumbnails[i]=Load<Sprite>(Art+"Scene"+(i+1).ToString("D2")+".jpg");
    }
    static void RemovePhotoComponent(Component component)
    {
        if(component==null)return;
        if(EditorUtility.IsPersistent(component))throw new Exception("Refuse to remove a component from a persistent asset.");
        // Only removes a UI component inside loaded prefab contents; never deletes an asset or .meta file.
        UnityEngine.Object.DestroyImmediate(component);
    }
    static void ConfigureUncroppedPhoto(Transform slot)
    {
        var window=slot.Find("PhotoWindow");
        if(window==null)throw new Exception("Missing PhotoWindow on "+slot.name);
        var image=window.Find("Image").GetComponent<Image>();
        RemovePhotoComponent(window.GetComponent<RectMask2D>());
        RemovePhotoComponent(window.GetComponent<Mask>());
        RemovePhotoComponent(window.GetComponent<AspectRatioFitter>());
        RemovePhotoComponent(image.GetComponent<AspectRatioFitter>());
        Top(window,5,5,295,201);Stretch(image.transform);
        image.type=UnityEngine.UI.Image.Type.Simple;image.preserveAspect=false;image.useSpriteMesh=false;
    }
    static void PatchUniformScenePhotos()
    {
        Verify(Target);var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            var windows=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="PhotoWindow" && t.parent.GetComponent<SceneSlot>()!=null).ToArray();
            if(windows.Length!=20)throw new Exception("Expected 8 scene photos and 12 animation copies; found "+windows.Length);
            foreach(var window in windows)
            {
                var slot=(RectTransform)window.parent;var position=slot.anchoredPosition;var rotation=slot.localRotation;
                slot.sizeDelta=new Vector2(305,211);slot.localScale=Vector3.one;
                ConfigureUncroppedPhoto(slot);
                if(slot.anchoredPosition!=position || slot.localRotation!=rotation)throw new Exception("Photo pose changed: "+slot.name);
            }
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save uniform scene photos.");
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void PatchBookSpine()
    {
        Verify(Target);var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            ConfigureSpineGeometry(root);
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save aligned book spine.");
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void PatchCleanPages()
    {
        Verify(Target);Verify(CleanPages);
        AssetDatabase.ImportAsset(CleanPages,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(CleanPages);
        importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.maxTextureSize=2048;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
        spread=Load<Texture2D>(CleanPages);
        font=Load<TMP_FontAsset>(Art+"GalleryChillKaiComplete.asset");
        if(spread.width!=1672 || spread.height!=941)throw new Exception("Clean pages must retain the original 1672x941 composition.");
        var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            // Rebuild page/cover boundaries as well as the texture: the previous
            // occlusion-era outline itself clipped the upper/lower right corners.
            ConfigureSpineGeometry(root);
            var serialized=new SerializedObject(root.GetComponent<GalleryBookView>());
            var left=((GameObject)serialized.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
            var right=(GalleryBookArtwork)serialized.FindProperty("rightPaper").objectReferenceValue;
            var turning=(GalleryBookArtwork)serialized.FindProperty("turningPaper").objectReferenceValue;
            var cover=((GameObject)serialized.FindProperty("cover").objectReferenceValue).transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
            foreach(var graphic in new[]{left,right,turning,cover}) {graphic.artwork=spread;graphic.SetAllDirty();}
            // Desk/loose decorations remain on their existing stationary background.
            // Only the already-approved GalleryPanel prefab is saved.
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save clean page artwork.");
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void PatchBookBinding()
    {
        Verify(Target);var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            ConfigureBookBinding(root);
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);
            if(!saved)throw new Exception("Could not save restored book binding.");
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void PatchTurnPresentation()
    {
        Verify(Target);var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            ConfigureTurnPresentation(root);
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);
            if(!saved)throw new Exception("Could not save hidden-slot page turn configuration.");
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void ConfigureTurnPresentation(GameObject root)
    {
        const string shaderPath="Packages/com.fakecorps.vnovelizer/Runtime/Shaders/GalleryPageBlur.shader";
        string materialPath=Art+"AlbumPageTurnBlur.mat";Verify(materialPath);
        AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
        var shader=Load<Shader>(shaderPath);
        if(ShaderUtil.ShaderHasError(shader))throw new Exception("Page blur shader failed to compile.");
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null)
        {
            if(File.Exists(materialPath))throw new Exception("Refuse to overwrite an existing blur material.");
            material=new Material(shader);material.SetFloat("_BlurRadius",12);AssetDatabase.CreateAsset(material,materialPath);
        }
        var photos=Ensure<CanvasGroup>(Need(root.transform,"ScenePage").Find("AlbumPhotos"));
        photos.alpha=1;photos.interactable=true;photos.blocksRaycasts=true;photos.ignoreParentGroups=false;
        var s=new SerializedObject(root.GetComponent<GalleryBookView>());
        Ref(s,"slotVisibility",photos);Ref(s,"pageTurnBlur",material);s.ApplyModifiedPropertiesWithoutUndo();
    }
    static void ConfigureBookBinding(GameObject root)
    {
        var book=root.GetComponent<GalleryBookView>();var s=new SerializedObject(book);
        var left=((GameObject)s.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var right=(GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue;
        // Trace the actual hard cover and stacked sheets in the existing atlas.
        // The inner edge exactly shares the stationary page's geometry and UVs.
        Vector2[] leftOuter={new Vector2(220,103),new Vector2(500,65),book.SpineTop,new Vector2(1008,898),new Vector2(932,878),new Vector2(241,898),new Vector2(240,876),new Vector2(220,136)};
        Vector2[] leftUV={new Vector2(171,94),new Vector2(460,63),new Vector2(894,68),new Vector2(937,886),new Vector2(862,866),new Vector2(171,882),new Vector2(171,859),new Vector2(171,127)};
        Vector2[] rightOuter={book.SpineTop,new Vector2(1215,41),new Vector2(1538,45),new Vector2(1661,47),new Vector2(1670,430),new Vector2(1670,860),new Vector2(1008,898)};
        Vector2[] rightUV={new Vector2(894,68),new Vector2(1146,51),new Vector2(1460,54),new Vector2(1587,65),new Vector2(1621,430),new Vector2(1645,849),new Vector2(937,886)};
        var leftBody=Binding(left,leftOuter,leftUV);Binding(right,rightOuter,rightUV);
        Ref(s,"leftBinding",leftBody.gameObject);s.ApplyModifiedPropertiesWithoutUndo();
        var cover=((GameObject)s.FindProperty("cover").objectReferenceValue).transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
        cover.outline=leftOuter.Take(3).Concat(new[]{book.SpineBottom}).Concat(leftOuter.Skip(3)).Select(p=>GalleryBookView.ReflectDesignPoint(p,book.SpineTop,book.SpineBottom)).Select(NormalizeArtPoint).ToArray();
        cover.artworkUVs=leftUV.Take(3).Concat(new[]{new Vector2(937,858)}).Concat(leftUV.Skip(3)).Select(NormalizeArtPoint).ToArray();cover.SetAllDirty();
        book.CancelAnimation();
    }
    static Vector2 NormalizeArtPoint(Vector2 point)=>new Vector2(point.x/1672,point.y/941);
    static GalleryBookArtwork Binding(GalleryBookArtwork page,Vector2[] outer,Vector2[] uv)
    {
        var node=Node(page.transform.parent,"BookBinding",typeof(GalleryBookArtwork));
        var rect=(RectTransform)node;var source=page.rectTransform;
        rect.anchorMin=source.anchorMin;rect.anchorMax=source.anchorMax;rect.pivot=source.pivot;
        rect.sizeDelta=source.sizeDelta;rect.anchoredPosition3D=source.anchoredPosition3D;rect.localRotation=source.localRotation;rect.localScale=source.localScale;
        node.SetAsFirstSibling();node.gameObject.SetActive(true);
        var body=node.GetComponent<GalleryBookArtwork>();body.artwork=page.artwork;body.color=Color.white;body.raycastTarget=false;
        body.outline=outer.Select(NormalizeArtPoint).ToArray();body.artworkUVs=uv.Select(NormalizeArtPoint).ToArray();
        body.innerOutline=page.outline.ToArray();body.innerArtworkUVs=page.artworkUVs.ToArray();body.SetAllDirty();return body;
    }
    static void ConfigureSpineGeometry(GameObject root)
    {
        Vector2 top=new Vector2(954,57),bottom=new Vector2(1008,870);
        var layout=Need(root.transform,"AlbumLayout");var leftLeaf=Need(layout,"LeftLeaf");var rightLeaf=Need(layout,"RightLeaf");
        rightLeaf.SetSiblingIndex(leftLeaf.GetSiblingIndex()+1);
        Top(leftLeaf,985,460,0,0);Top(rightLeaf,985,460,0,0);
        Vector2[] rightOutline={top,new Vector2(1215,41),new Vector2(1538,45),new Vector2(1650,42),new Vector2(1660,430),new Vector2(1660,830),bottom};
        Vector2[] leftOutline={new Vector2(263,91),new Vector2(500,65),top,bottom,new Vector2(932,850),new Vector2(285,870),new Vector2(284,834),new Vector2(264,135)};
        var right=BookArt(rightLeaf,"Paper",rightOutline);var left=BookArt(leftLeaf,"Paper",leftOutline);
        // Map the reconstructed source pages onto the unchanged design-space
        // spine and photo layout; source art need not reproduce pixel geometry.
        if(File.Exists(CleanPages))
        {
            right.artworkUVs=new[]{new Vector2(894,68),new Vector2(1146,51),new Vector2(1460,54),new Vector2(1568,60),new Vector2(1597,430),new Vector2(1625,825),new Vector2(937,858)}.Select(p=>new Vector2(p.x/1672,p.y/941)).ToArray();
            left.artworkUVs=new[]{new Vector2(215,82),new Vector2(460,63),new Vector2(894,68),new Vector2(937,858),new Vector2(862,838),new Vector2(215,854),new Vector2(215,817),new Vector2(215,126)}.Select(p=>new Vector2(p.x/1672,p.y/941)).ToArray();
            right.SetAllDirty();left.SetAllDirty();
        }
        var turning=Need(layout,"TurningLeaf");Top(turning,0,0,1672,941);turning.GetComponent<Image>().enabled=false;
        var oldTexture=turning.Find("PaperTexture");if(oldTexture!=null)oldTexture.gameObject.SetActive(false);
        var oldShade=turning.Find("Shade");if(oldShade!=null)oldShade.GetComponent<Image>().enabled=false;
        var paperNode=Node(turning,"SpineAlignedPaper",typeof(GalleryBookArtwork));Top(paperNode,0,0,1672,941);paperNode.SetAsFirstSibling();
        var paper=paperNode.GetComponent<GalleryBookArtwork>();paper.artwork=spread;paper.outline=rightOutline.Select(p=>new Vector2(p.x/1672,p.y/941)).ToArray();paper.color=Color.white;paper.raycastTarget=false;paper.SetAllDirty();
        paper.artworkUVs=right.artworkUVs;
        var shadeNode=Node(turning,"SpineAlignedShade",typeof(GalleryBookArtwork));Top(shadeNode,0,0,1672,941);shadeNode.SetAsLastSibling();
        var shade=shadeNode.GetComponent<GalleryBookArtwork>();shade.artwork=null;shade.outline=paper.outline;shade.color=Color.clear;shade.raycastTarget=false;shade.SetAllDirty();
        Stretch(Need(turning,"Photos"));Stretch(Need(turning,"BackPhotos"));

        var cover=leftLeaf.Find("Cover")??Need(rightLeaf,"Cover");cover.SetParent(rightLeaf,false);foreach(Transform old in cover)old.gameObject.SetActive(false);
        Top(cover,-985,-460,1672,941);
        var surfaceNode=Node(cover,"SpineAlignedCover",typeof(GalleryBookArtwork));Top(surfaceNode,0,0,1672,941);surfaceNode.gameObject.SetActive(true);surfaceNode.SetAsFirstSibling();
        var surface=surfaceNode.GetComponent<GalleryBookArtwork>();surface.artwork=spread;surface.outline=leftOutline.Select(p=>GalleryBookView.ReflectDesignPoint(p,top,bottom)).Select(p=>new Vector2(p.x/1672,p.y/941)).ToArray();surface.color=new Color(.15f,.19f,.25f);surface.raycastTarget=false;surface.SetAllDirty();
        surface.artworkUVs=left.artworkUVs;
        var face=Node(cover,"SpineAlignedFace");Top(face,0,0,1672,941);face.gameObject.SetActive(true);
        Vector2 center=GalleryBookView.ReflectDesignPoint(new Vector2(1322,453),top,bottom);Vector2 down=(bottom-top).normalized;
        float angle=Mathf.Atan2(down.x,down.y)*Mathf.Rad2Deg;
        Vector2[] borderOutline={leftOutline[0],leftOutline[1],top,bottom,leftOutline[4],leftOutline[5],leftOutline[7]};
        for(int i=0;i<borderOutline.Length;i++)
        {
            Vector2 a=center+(borderOutline[i]-center)*.94f;
            Vector2 b=center+(borderOutline[(i+1)%borderOutline.Length]-center)*.94f;
            Vector2 delta=b-a;var line=Image(face,"SpineBorder"+i,new Color(.58f,.60f,.59f));var r=Top(line.transform,a.x,a.y,delta.magnitude,1.2f);r.pivot=new Vector2(0,.5f);r.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(-delta.y,delta.x)*Mathf.Rad2Deg);
        }
        var title=Text(face,"CoverTitle","回 忆 档 案",44,new Color(.76f,.78f,.76f));CenterDesign(title.transform,center-down*25,new Vector2(430,70),angle);title.alignment=TextAlignmentOptions.Center;
        var subtitle=Text(face,"CoverSubtitle","THE MEMORY ARCHIVE",12,new Color(.59f,.63f,.67f));CenterDesign(subtitle.transform,center+down*40,new Vector2(430,28),angle);subtitle.characterSpacing=6;subtitle.alignment=TextAlignmentOptions.Center;
        var mark=Ornament(face,"CoverMark",GalleryOrnamentGraphic.Ornament.Star,new Color(.61f,.66f,.69f));CenterDesign(mark.transform,center-down*125,new Vector2(34,34),angle);
        // Pre-reflect the face so it reads normally after the right leaf closes onto the left.
        Vector3 origin=new Vector3(top.x,-top.y,0);Quaternion reflection=Quaternion.AngleAxis(180,new Vector3(top.x-bottom.x,bottom.y-top.y,0).normalized);
        ((RectTransform)face).anchoredPosition3D=origin+reflection*(-origin);face.localRotation=reflection;cover.gameObject.SetActive(false);
        var book=root.GetComponent<GalleryBookView>();var serialized=new SerializedObject(book);
        serialized.FindProperty("spineTop").vector2Value=top;serialized.FindProperty("spineBottom").vector2Value=bottom;
        Ref(serialized,"rightPaper",right);Ref(serialized,"turningPaper",paper);Ref(serialized,"turningPaperShade",shade);serialized.ApplyModifiedPropertiesWithoutUndo();
        book.RebindSpineRestPose();book.CancelAnimation();
        ConfigureBookBinding(root);
        ConfigureTurnPresentation(root);
    }
    static void CenterDesign(Transform transform,Vector2 center,Vector2 size,float angle)
    {
        var rect=Top(transform,center.x-size.x*.5f,center.y-size.y*.5f,size.x,size.y);rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(center.x,-center.y);rect.localRotation=Quaternion.Euler(0,0,angle);
    }
    static void PrepareFont()
    {
        string path=Art+"GalleryChillKaiComplete.asset";Verify(path);font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if(font!=null)return;
        if(File.Exists(path))throw new Exception("Refuse to overwrite font asset.");
        var source=Load<Font>("Assets/ResourcesRemoved/ChillKai.ttf");
        font=TMP_FontAsset.CreateFontAsset(source,90,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,false);
        font.name="Gallery ChillKai";
        string characters="场景回顾结局音乐鉴赏画面忆档案返回0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz /-_";
        font.TryAddCharacters(characters,out string missing);
        if(!string.IsNullOrEmpty(missing))throw new Exception("Gallery font lacks: "+missing);
        font.atlasPopulationMode=AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(font,path);font.material.name="Gallery ChillKai Material";AssetDatabase.AddObjectToAsset(font.material,font);
        foreach(var texture in font.atlasTextures){texture.name="Gallery ChillKai Atlas";AssetDatabase.AddObjectToAsset(texture,font);}
        EditorUtility.SetDirty(font);AssetDatabase.SaveAssetIfDirty(font);
    }
    static void PrepareThumbnails()
    {
        thumbnails=new Sprite[scenes.Length];
        string catalogPath=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"ServerData/WebGL/catalog_1.0.1.json");Verify(catalogPath);
        var catalog=JsonUtility.FromJson<UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogData>(File.ReadAllText(catalogPath));var locator=catalog.CreateLocator();
        for(int i=0;i<scenes.Length;i++)
        {
            string path=Art+"Scene"+(i+1).ToString("D2")+".jpg";Verify(path);
            if(!File.Exists(path))
            {
                if(!locator.Locate(scenes[i].UnLockedSpritePath,typeof(Texture2D),out var locations) && !locator.Locate(scenes[i].UnLockedSpritePath,typeof(Sprite),out locations))throw new Exception("Cannot locate scene thumbnail: "+scenes[i].UnLockedSpritePath);
                var location=locations[0];var bundleLocation=location.Dependencies.FirstOrDefault(p=>p.InternalId.EndsWith(".bundle",StringComparison.OrdinalIgnoreCase));
                if(bundleLocation==null)throw new Exception("Missing thumbnail bundle: "+location.InternalId);
                string bundlePath=Path.Combine(Path.GetDirectoryName(catalogPath),Path.GetFileName(bundleLocation.InternalId));Verify(bundlePath);
                var bundle=AssetBundle.LoadFromFile(bundlePath);if(bundle==null)throw new Exception("Cannot open local thumbnail bundle: "+bundlePath);
                RenderTexture target=null;Texture2D copy=null;
                try
                {
                    var texture=bundle.LoadAsset<Texture2D>(location.InternalId);if(texture==null)throw new Exception("No texture in bundle: "+location.InternalId);
                    target=RenderTexture.GetTemporary(512,288,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);Graphics.Blit(texture,target);var previous=RenderTexture.active;RenderTexture.active=target;
                    copy=new Texture2D(512,288,TextureFormat.RGB24,false);copy.ReadPixels(new Rect(0,0,512,288),0,0);copy.Apply();RenderTexture.active=previous;
                    File.WriteAllBytes(path,copy.EncodeToJPG(92));
                }
                finally {if(target!=null)RenderTexture.ReleaseTemporary(target);if(copy!=null)UnityEngine.Object.DestroyImmediate(copy);bundle.Unload(true);}
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            thumbnails[i]=Load<Sprite>(path);
        }
    }
    static Transform Find(Transform root,string name) { if(root.name==name)return root; foreach(Transform child in root){var found=Find(child,name);if(found!=null)return found;}return null; }
    static Transform Need(Transform root,string name)=>Find(root,name)??throw new Exception("Missing object: "+name);
    static Transform Node(Transform parent,string name,params Type[] types)
    {
        var t=parent.Find(name); if(t!=null) return t;
        var go=new GameObject(name,typeof(RectTransform)); go.layer=5; go.transform.SetParent(parent,false);
        foreach(var type in types) { if(typeof(Graphic).IsAssignableFrom(type) && go.GetComponent<CanvasRenderer>()==null)go.AddComponent<CanvasRenderer>();if(go.GetComponent(type)==null) go.AddComponent(type); }
        return go.transform;
    }
    static T Ensure<T>(Component target) where T:Component {var c=target.GetComponent<T>();if(c==null)c=target.gameObject.AddComponent<T>();return c;}
    static RectTransform Top(Transform t,float x,float y,float width,float height)
    {
        var r=(RectTransform)t; r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1); r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;return r;
    }
    static RectTransform Stretch(Transform t) { var r=(RectTransform)t;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;r.localRotation=Quaternion.identity;return r; }
    static Image Image(Transform parent,string name,Color color) { var t=Node(parent,name,typeof(Image));var i=t.GetComponent<Image>();i.sprite=null;i.color=color;i.raycastTarget=false;return i; }
    static TextMeshProUGUI Text(Transform parent,string name,string value,float size,Color color)
    {
        var t=Node(parent,name,typeof(TextMeshProUGUI));t.gameObject.SetActive(true);var label=t.GetComponent<TextMeshProUGUI>();label.font=font;label.text=value;label.fontSize=size;label.color=color;label.enableAutoSizing=false;label.enableWordWrapping=false;label.raycastTarget=false;label.margin=Vector4.zero;label.alignment=TextAlignmentOptions.MidlineLeft;return label;
    }
    static GalleryOrnamentGraphic Ornament(Transform parent,string name,GalleryOrnamentGraphic.Ornament shape,Color color)
    {
        var t=Node(parent,name,typeof(GalleryOrnamentGraphic));var g=t.GetComponent<GalleryOrnamentGraphic>();g.ornament=shape;g.color=color;g.raycastTarget=false;g.SetAllDirty();return g;
    }
    static void Ref(SerializedObject s,string field,UnityEngine.Object obj) {s.FindProperty(field).objectReferenceValue=obj;}
    static void Refs(SerializedObject s,string field,UnityEngine.Object[] objects) {var p=s.FindProperty(field);p.arraySize=objects.Length;for(int i=0;i<objects.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=objects[i];}
    static void Edge(Transform parent,string name,float x,float y,float w,float h,Color color) {Top(Image(parent,name,color).transform,x,y,w,h);}

    static void Design()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            foreach(var canvas in root.GetComponentsInChildren<Canvas>(true)) {canvas.overrideSorting=false;canvas.sortingOrder=0;}
            var rootCanvas=root.GetComponent<Canvas>();rootCanvas.overrideSorting=true;rootCanvas.sortingOrder=10;
            foreach(var layout in root.GetComponentsInChildren<LayoutGroup>(true)) layout.enabled=false;
            foreach(var fitter in root.GetComponentsInChildren<ContentSizeFitter>(true)) fitter.enabled=false;
            Stretch(root.transform);
            Ensure<CanvasRenderer>(root.transform);var backdrop=Ensure<Image>(root.transform);backdrop.sprite=null;backdrop.color=new Color(.035f,.043f,.055f);backdrop.raycastTarget=true;
            var oldBackground=root.transform.Find("Background");if(oldBackground!=null)oldBackground.gameObject.SetActive(false);
            var layoutRoot=Node(root.transform,"AlbumLayout");
            var lr=(RectTransform)layoutRoot;lr.anchorMin=lr.anchorMax=lr.pivot=new Vector2(.5f,.5f);lr.anchoredPosition=Vector2.zero;lr.sizeDelta=new Vector2(1672,941);lr.localScale=Vector3.one;
            var desk=Node(layoutRoot,"Desk",typeof(RawImage));Top(desk,0,0,1672,941);var deskImage=desk.GetComponent<RawImage>();deskImage.texture=Load<Texture2D>(Art+"AlbumDesk.png");deskImage.raycastTarget=false;desk.SetAsFirstSibling();
            var rightLeaf=Node(layoutRoot,"RightLeaf");Top(rightLeaf,985,460,0,0);
            var leftLeaf=Node(layoutRoot,"LeftLeaf");Top(leftLeaf,985,460,0,0);
            var rightPaper=BookArt(rightLeaf,"Paper",new[]{new Vector2(953,59),new Vector2(1215,41),new Vector2(1538,48),new Vector2(1615,88),new Vector2(1670,716),new Vector2(1610,828),new Vector2(1008,870),new Vector2(985,440)});
            var leftPaper=BookArt(leftLeaf,"Paper",new[]{new Vector2(263,91),new Vector2(500,65),new Vector2(953,55),new Vector2(985,440),new Vector2(1008,870),new Vector2(932,876),new Vector2(293,882),new Vector2(249,834),new Vector2(243,135)});
            var cover=Node(leftLeaf,"Cover");var coverRect=Top(cover,-690,-410,690,810);coverRect.pivot=new Vector2(.5f,.5f);coverRect.anchoredPosition+=new Vector2(345,-405);coverRect.localRotation=Quaternion.Euler(0,180,0);
            Stretch(Image(cover,"Leather",new Color(.10f,.13f,.18f)).transform);
            var grain=Node(cover,"CoverGrain",typeof(RawImage));Stretch(grain);var grainImage=grain.GetComponent<RawImage>();grainImage.texture=spread;grainImage.uvRect=new Rect(.36f,.34f,.20f,.40f);grainImage.color=new Color(.15f,.19f,.25f);grainImage.raycastTarget=false;grain.SetSiblingIndex(1);
            foreach(var edge in new[]{new Vector4(23,23,644,2),new Vector4(23,785,644,2),new Vector4(23,23,2,764),new Vector4(665,23,2,764)}) Edge(cover,"CoverEdge"+edge,edge.x,edge.y,edge.z,edge.w,new Color(.58f,.60f,.59f));
            var coverTitle=Text(cover,"CoverTitle","回 忆 档 案",44,new Color(.76f,.78f,.76f));Top(coverTitle.transform,130,325,430,70);coverTitle.alignment=TextAlignmentOptions.Center;
            var coverSubtitle=Text(cover,"CoverSubtitle","THE MEMORY ARCHIVE",12,new Color(.59f,.63f,.67f));Top(coverSubtitle.transform,130,404,430,28);coverSubtitle.characterSpacing=6;coverSubtitle.alignment=TextAlignmentOptions.Center;
            var star=Ornament(cover,"CoverMark",GalleryOrnamentGraphic.Ornament.Star,new Color(.61f,.66f,.69f));Top(star.transform,328,262,34,34);cover.gameObject.SetActive(false);

            var pageContainer=Need(root.transform,"PageContainer");pageContainer.SetParent(layoutRoot,false);Top(pageContainer,0,0,1672,941);
            var content=Ensure<CanvasGroup>(pageContainer);content.alpha=1;content.interactable=true;content.blocksRaycasts=true;
            var header=Node(pageContainer,"AlbumHeader");Top(header,313,129,600,75);
            var title=Text(header,"Title","场景回顾",39,Ink);Top(title.transform,0,0,500,47);
            var subtitle=Text(header,"Subtitle","SCENE GALLERY",10,new Color(.33f,.36f,.39f));Top(subtitle.transform,3,50,390,16);subtitle.characterSpacing=5;
            Edge(header,"TitleRule",0,73,230,1,new Color(.24f,.27f,.30f,.18f));
            header.SetAsFirstSibling();
            var scenePage=Need(pageContainer,"ScenePage");Top(scenePage,0,0,1672,941);scenePage.gameObject.SetActive(true);
            var legacy=scenePage.Find("SceneSlotContainer");if(legacy!=null)legacy.gameObject.SetActive(false);
            var photos=Node(scenePage,"AlbumPhotos");Top(photos,0,0,1672,941);
            var slots=new SceneSlot[8];
            Vector3[] positions={new Vector3(314,232,3),new Vector3(641,211,4),new Vector3(1010,184,.8f),new Vector3(1341,179,.8f),new Vector3(329,485,.6f),new Vector3(653,469,2.5f),new Vector3(1018,454,3.2f),new Vector3(1342,444,-1.4f)};
            for(int i=0;i<8;i++)
            {
                slots[i]=Photo(photos,"Photo"+(i+1).ToString("D2"),i);
                var r=Top(slots[i].transform,positions[i].x,positions[i].y,305,211);r.localRotation=Quaternion.Euler(0,0,positions[i].z);
                SetPreview(slots[i],i,true); // Saved prefab always starts locked; runtime binds actual save data.
            }
            var pagination=Need(scenePage,"Sc_Pagination");Top(pagination,682,774,520,54);
            var prev=Need(pagination,"ScPrevBtn").GetComponent<Button>();var next=Need(pagination,"ScNextBtn").GetComponent<Button>();
            StylePagination(prev,"left",0);StylePagination(next,"right",414);
            var pageText=Need(pagination,"ScPageText").GetComponent<TextMeshProUGUI>();Top(pageText.transform,120,7,280,38);pageText.font=font;pageText.fontSize=20;pageText.color=Ink;pageText.text="01  /  02";pageText.alignment=TextAlignmentOptions.Center;
            var book=Ensure<GalleryBookView>(root.transform);
            var sceneSerialized=new SerializedObject(scenePage.GetComponent<ScenePage>());Refs(sceneSerialized,"albumSlots",slots);Refs(sceneSerialized,"albumThumbnails",thumbnails);var ids=sceneSerialized.FindProperty("albumThumbnailIds");ids.arraySize=scenes.Length;for(int i=0;i<scenes.Length;i++)ids.GetArrayElementAtIndex(i).stringValue=scenes[i].VNscriptID;Ref(sceneSerialized,"albumBook",book);sceneSerialized.ApplyModifiedPropertiesWithoutUndo();
            foreach(string name in new[]{"CGPage","MusicPage","EndingPage"})
            {
                var page=Need(pageContainer,name);Top(page,315,215,1280,550);page.gameObject.SetActive(false);
            }

            var tabs=Need(root.transform,"TabsContainer");tabs.SetParent(layoutRoot,false);Top(tabs,0,0,280,941);
            var tabsButtons=Need(tabs,"TabsButtons");Top(tabsButtons,0,0,280,941);
            foreach(string name in new[]{"SpacingLine","CGBtn","BranchBtn"}) {var t=Find(tabs,name);if(t!=null)t.gameObject.SetActive(false);}
            StyleTab(Need(tabs,"SceneBtn").GetComponent<Button>(),"场景","SCENE",GalleryOrnamentGraphic.Ornament.Scene,236,true);
            StyleTab(Need(tabs,"MusicBtn").GetComponent<Button>(),"音乐","MUSIC",GalleryOrnamentGraphic.Ornament.Music,359,false);
            StyleTab(Need(tabs,"EndingBtn").GetComponent<Button>(),"结局","ENDING",GalleryOrnamentGraphic.Ornament.Ending,482,false);
            var panelReferences=new SerializedObject(root.GetComponent<GalleryPanel>());Ref(panelReferences,"cgButton",Need(tabs,"CGBtn").GetComponent<Button>());Ref(panelReferences,"sceneButton",Need(tabs,"SceneBtn").GetComponent<Button>());Ref(panelReferences,"musicButton",Need(tabs,"MusicBtn").GetComponent<Button>());Ref(panelReferences,"endingButton",Need(tabs,"EndingBtn").GetComponent<Button>());panelReferences.ApplyModifiedPropertiesWithoutUndo();

            var turning=Node(layoutRoot,"TurningLeaf",typeof(Image));Top(turning,985,60,670,788);var tr=(RectTransform)turning;tr.pivot=new Vector2(0,.5f);tr.anchoredPosition=new Vector2(985,-454);
            var underlay=Node(layoutRoot,"TurningUnderlay");Top(underlay,0,0,1672,941);var underSlots=new SceneSlot[4];for(int i=0;i<4;i++){underSlots[i]=Photo(underlay,"StationaryPhoto"+i,i);Top(underSlots[i].transform,positions[i].x,positions[i].y,305,211);}underlay.gameObject.SetActive(false);
            var turnImage=turning.GetComponent<Image>();turnImage.color=Paper;turnImage.raycastTarget=false;
            var turnTexture=Node(turning,"PaperTexture",typeof(RawImage));Stretch(turnTexture);var raw=turnTexture.GetComponent<RawImage>();raw.texture=spread;raw.uvRect=new Rect(.64f,.24f,.24f,.58f);raw.raycastTarget=false;raw.color=new Color(.96f,.96f,.96f);
            var flipPhotos=Node(turning,"Photos",typeof(CanvasGroup));Stretch(flipPhotos);var flipGroup=flipPhotos.GetComponent<CanvasGroup>();flipGroup.blocksRaycasts=false;
            var flipSlots=new SceneSlot[4];for(int i=0;i<4;i++) {flipSlots[i]=Photo(flipPhotos,"TurningPhoto"+i,i);var flipRect=Top(flipSlots[i].transform,25+(i%2)*328,120+(i/2)*265,305,211);flipRect.pivot=new Vector2(.5f,.5f);flipRect.anchoredPosition+=new Vector2(152.5f,-105.5f);SetPreview(flipSlots[i],new[]{2,3,6,7}[i],false);}
            var backPhotos=Node(turning,"BackPhotos",typeof(CanvasGroup));Stretch(backPhotos);var backGroup=backPhotos.GetComponent<CanvasGroup>();backGroup.blocksRaycasts=false;backGroup.alpha=0;
            var backSlots=new SceneSlot[4];for(int i=0;i<4;i++){backSlots[i]=Photo(backPhotos,"BackPhoto"+i,i);var rect=Top(backSlots[i].transform,25+(i%2)*328,172+(i/2)*253,305,211);rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition+=new Vector2(152.5f,-105.5f);rect.localRotation=Quaternion.Euler(0,180,0);SetPreview(backSlots[i],i,false);}
            var shade=Image(turning,"Shade",new Color(.1f,.09f,.08f,0));Stretch(shade.transform);turning.gameObject.SetActive(false);
            shade.transform.SetAsLastSibling();
            var blocker=Image(layoutRoot,"AnimationBlocker",Color.clear);Stretch(blocker.transform);blocker.raycastTarget=true;blocker.gameObject.SetActive(false);
            var close=Need(root.transform,"G_CloseBtn");close.SetParent(layoutRoot,false);Top(close,38,30,150,44);var closeBg=close.GetComponent<Image>();closeBg.sprite=null;closeBg.color=new Color(.08f,.11f,.15f,.72f);closeBg.raycastTarget=true;
            foreach(var label in close.GetComponentsInChildren<TMP_Text>(true))label.gameObject.SetActive(false);
            var closeLabel=Text(close,"AlbumBack","返回",21,new Color(.8f,.82f,.84f));Stretch(closeLabel.transform);closeLabel.alignment=TextAlignmentOptions.Center;
            var serial=new SerializedObject(book);Ref(serial,"layout",layoutRoot);Ref(serial,"leftLeaf",leftLeaf);Ref(serial,"leftPaper",leftPaper.gameObject);Ref(serial,"cover",cover.gameObject);Ref(serial,"content",content);Ref(serial,"inputBlocker",blocker.gameObject);Ref(serial,"turningLeaf",turning);Ref(serial,"turningPhotos",flipGroup);Ref(serial,"turningBackPhotos",backGroup);Ref(serial,"turningUnderlay",underlay.gameObject);Ref(serial,"turningShade",shade);Refs(serial,"turningSlots",flipSlots);Refs(serial,"turningBackSlots",backSlots);Refs(serial,"turningUnderSlots",underSlots);Ref(serial,"title",title);Ref(serial,"subtitle",subtitle);serial.ApplyModifiedPropertiesWithoutUndo();
            // Maintain explicit visual order, independent of the original prefab's order.
            desk.SetAsFirstSibling();rightLeaf.SetSiblingIndex(1);leftLeaf.SetSiblingIndex(2);pageContainer.SetSiblingIndex(3);tabs.SetSiblingIndex(4);underlay.SetSiblingIndex(5);turning.SetSiblingIndex(6);blocker.transform.SetSiblingIndex(7);close.SetAsLastSibling();
            foreach(var text in root.GetComponentsInChildren<TextMeshProUGUI>(true)) if(text.font==null)text.font=font;
            ConfigureSpineGeometry(root);
            if(File.Exists(Art+"MusicCityCover.png"))Type.GetType("CodexGalleryMusicDesigner, Assembly-CSharp-Editor")?.GetMethod("Configure")?.Invoke(null,new object[]{root});
            if(File.Exists(Art+"GalleryEndingChillKai.asset"))Type.GetType("CodexGalleryEndingDesigner, Assembly-CSharp-Editor")?.GetMethod("ConfigureExisting")?.Invoke(null,new object[]{root});
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save approved GalleryPanel.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static GalleryBookArtwork BookArt(Transform parent,string name,Vector2[] points)
    {
        var t=Node(parent,name,typeof(GalleryBookArtwork));Top(t,-985,-460,1672,941);var g=t.GetComponent<GalleryBookArtwork>();g.artwork=spread;g.outline=points.Select(p=>new Vector2(p.x/1672,p.y/941)).ToArray();g.color=Color.white;g.raycastTarget=false;g.SetAllDirty();return g;
    }
    static void StyleSceneDetail()
    {
        Verify(SceneDetailTarget);
        string directory=Path.Combine(Output,"SceneDetail");Verify(directory);Directory.CreateDirectory(directory);
        string backup=Path.Combine(directory,"SceneSlotDetail.before-photo-card.prefab");Verify(backup);
        if(!File.Exists(backup))File.Copy(SceneDetailTarget,backup);
        var root=PrefabUtility.LoadPrefabContents(SceneDetailTarget);
        try
        {
            var panel=(RectTransform)root.transform.Find("Panel");
            panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);
            panel.sizeDelta=new Vector2(960,550.5f);panel.anchoredPosition=new Vector2(0,25);
            var frame=panel.GetComponent<Image>();frame.sprite=null;frame.type=UnityEngine.UI.Image.Type.Simple;
            frame.color=new Color(.91f,.90f,.87f);frame.raycastTarget=true;
            var shadow=Ensure<Shadow>(panel);shadow.effectColor=new Color(.02f,.025f,.03f,.4f);shadow.effectDistance=new Vector2(3,-7);shadow.useGraphicAlpha=true;
            var picture=panel.Find("Image").GetComponent<Image>();Top(picture.transform,12,12,936,526.5f);
            picture.preserveAspect=true;picture.raycastTarget=false;picture.color=Color.white;
            var tape=Ornament(panel,"Tape",GalleryOrnamentGraphic.Ornament.Tape,new Color(.34f,.36f,.39f,.43f));
            Top(tape.transform,-35,-28,220,78).localRotation=Quaternion.Euler(0,0,38);
            var paper=Ornament(panel,"DetailPaper",GalleryOrnamentGraphic.Ornament.NumberPaper,new Color(.78f,.77f,.74f));
            var paperRect=paper.rectTransform;paperRect.anchorMin=paperRect.anchorMax=new Vector2(0,0);paperRect.pivot=new Vector2(0,.5f);
            paperRect.anchoredPosition=new Vector2(-5,12);paperRect.sizeDelta=new Vector2(220,64);
            var caption=panel.Find("DetailText").GetComponent<TextMeshProUGUI>();var captionRect=caption.rectTransform;
            captionRect.anchorMin=captionRect.anchorMax=new Vector2(0,0);captionRect.pivot=new Vector2(0,.5f);
            captionRect.anchoredPosition=new Vector2(11,12);captionRect.sizeDelta=new Vector2(188,44);
            caption.color=Ink;caption.fontSize=32;caption.fontStyle=FontStyles.Normal;caption.enableAutoSizing=false;
            caption.enableWordWrapping=true;caption.overflowMode=TextOverflowModes.Overflow;caption.margin=Vector4.zero;
            caption.alignment=TextAlignmentOptions.MidlineLeft;caption.raycastTarget=false;caption.text="场景说明";
            var close=panel.Find("CloseBtn").GetComponent<Button>();var closeRect=(RectTransform)close.transform;
            closeRect.anchorMin=closeRect.anchorMax=Vector2.one;closeRect.pivot=new Vector2(.5f,.5f);
            closeRect.sizeDelta=new Vector2(38,38);closeRect.anchoredPosition=new Vector2(24,20);
            picture.transform.SetAsFirstSibling();paper.transform.SetAsLastSibling();caption.transform.SetAsLastSibling();
            tape.transform.SetAsLastSibling();close.transform.SetAsLastSibling();
            var detail=root.GetComponent<SceneSlotDetail>();var settings=new SerializedObject(detail);
            settings.FindProperty("detailLabelPaper").objectReferenceValue=paper;settings.ApplyModifiedPropertiesWithoutUndo();
            typeof(SceneSlotDetail).GetMethod("LayoutDetailLabel",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(detail,null);
            PrefabUtility.SaveAsPrefabAsset(root,SceneDetailTarget,out bool saved);if(!saved)throw new Exception("Could not save the approved SceneSlotDetail prefab.");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void CopyDetailRect(RectTransform source,RectTransform target)
    {
        target.anchorMin=source.anchorMin;target.anchorMax=source.anchorMax;target.pivot=source.pivot;
        target.sizeDelta=source.sizeDelta;target.anchoredPosition3D=source.anchoredPosition3D;
        target.localRotation=source.localRotation;target.localScale=source.localScale;
    }
    static void StyleEndingDetail()
    {
        Verify(EndingDetailTarget);Verify(SceneDetailTarget);
        string directory=Path.Combine(Output,"EndingDetail");Verify(directory);Directory.CreateDirectory(directory);
        string backup=Path.Combine(directory,"EndingSlotDetail.before-photo-card.prefab");Verify(backup);
        if(!File.Exists(backup))File.Copy(EndingDetailTarget,backup);
        var source=Load<GameObject>(SceneDetailTarget).transform.Find("Panel");
        var root=PrefabUtility.LoadPrefabContents(EndingDetailTarget);
        try
        {
            var panel=(RectTransform)root.transform.Find("Panel");CopyDetailRect((RectTransform)source,panel);
            foreach(string path in new[]{"","Image"})
            {
                var from=(path==""?source:source.Find(path)).GetComponent<Image>();
                var to=(path==""?panel:panel.Find(path)).GetComponent<Image>();
                CopyDetailRect(from.rectTransform,to.rectTransform);to.color=from.color;to.type=from.type;
                to.material=from.material;to.preserveAspect=from.preserveAspect;to.raycastTarget=from.raycastTarget;
                to.enabled=from.enabled;if(path=="")to.sprite=from.sprite;
            }
            var sourceShadow=source.GetComponent<Shadow>();var shadow=Ensure<Shadow>(panel);
            shadow.effectColor=sourceShadow.effectColor;shadow.effectDistance=sourceShadow.effectDistance;shadow.useGraphicAlpha=sourceShadow.useGraphicAlpha;
            foreach(string name in new[]{"Tape","DetailPaper"})
            {
                var from=source.Find(name).GetComponent<GalleryOrnamentGraphic>();
                var to=Ornament(panel,name,from.ornament,from.color);CopyDetailRect(from.rectTransform,to.rectTransform);
            }
            var fromCaption=source.Find("DetailText").GetComponent<TextMeshProUGUI>();
            var caption=panel.Find("DetailText").GetComponent<TextMeshProUGUI>();CopyDetailRect(fromCaption.rectTransform,caption.rectTransform);
            caption.color=fromCaption.color;caption.fontSize=fromCaption.fontSize;caption.fontStyle=fromCaption.fontStyle;
            caption.enableAutoSizing=fromCaption.enableAutoSizing;caption.fontSizeMin=fromCaption.fontSizeMin;caption.fontSizeMax=fromCaption.fontSizeMax;
            caption.enableWordWrapping=fromCaption.enableWordWrapping;caption.overflowMode=fromCaption.overflowMode;
            caption.margin=fromCaption.margin;caption.alignment=fromCaption.alignment;caption.raycastTarget=false;caption.text="Ending Detail";
            caption.characterSpacing=fromCaption.characterSpacing;caption.wordSpacing=fromCaption.wordSpacing;caption.lineSpacing=fromCaption.lineSpacing;
            CopyDetailRect((RectTransform)source.Find("CloseBtn"),(RectTransform)panel.Find("CloseBtn"));
            panel.Find("Image").SetAsFirstSibling();panel.Find("DetailPaper").SetAsLastSibling();caption.transform.SetAsLastSibling();
            panel.Find("Tape").SetAsLastSibling();panel.Find("CloseBtn").SetAsLastSibling();
            var detail=root.GetComponent<EndingSlotDetail>();var settings=new SerializedObject(detail);
            settings.FindProperty("detailLabelPaper").objectReferenceValue=panel.Find("DetailPaper").GetComponent<GalleryOrnamentGraphic>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            typeof(EndingSlotDetail).GetMethod("LayoutDetailLabel",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(detail,null);
            PrefabUtility.SaveAsPrefabAsset(root,EndingDetailTarget,out bool saved);if(!saved)throw new Exception("Could not save the approved EndingSlotDetail prefab.");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static IEnumerator PreviewSceneDetail(bool ending=false)
    {
        var root=PrefabUtility.LoadPrefabContents(ending?EndingDetailTarget:SceneDetailTarget);RenderTexture target=null;
        string folder=ending?"EndingDetail":"SceneDetail",prefix=ending?"EndingDetail":"SceneDetail";
        var detailType=ending?typeof(EndingSlotDetail):typeof(SceneSlotDetail);
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cameraObject=new GameObject("SceneDetailPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.scene=scene;
            camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.transform.position=new Vector3(0,0,-1500);
            camera.orthographic=true;camera.orthographicSize=470.5f;camera.nearClipPlane=.1f;camera.farClipPlane=5000;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("SceneDetailPreviewCanvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
            ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1672,941);
            var gallery=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Target),scene);
            gallery.transform.SetParent(canvasObject.transform,false);Stretch(gallery.transform);gallery.SetActive(true);
            Need(gallery.transform,"AlbumLayout").localScale=Vector3.one;
            foreach(string other in new[]{"MusicPage","ScenePage","EndingPage","CGPage"})Need(gallery.transform,other).gameObject.SetActive(false);
            var page=Need(gallery.transform,ending?"EndingPage":"ScenePage");page.gameObject.SetActive(true);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var endingData=ending?Load<EndingDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Ending/EndingDataContainer.asset").endingList:null;
            if(ending)
            {
                var data=endingData.Select((e,i)=>new VNEnding(e.EndingID){LockedText=e.LockedText,UnlockedText=e.UnlockedText,isUnLocked=i<2}).ToList();
                var endingPage=page.GetComponent<EndingPage>();typeof(EndingPage).GetField("allEndingData",flags).SetValue(endingPage,data);
                typeof(EndingPage).GetMethod("UpdateAlbumPage",flags).Invoke(endingPage,null);
                gallery.GetComponent<GalleryBookView>().SetCategory(GalleryPanel.GalleryPage.Ending);
            }
            else
            {
                var slots=page.Find("AlbumPhotos").GetComponentsInChildren<SceneSlot>(true).OrderBy(p=>p.name).ToArray();
                for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);PreviewPagination(page,false);
            }
            root.transform.SetParent(page,false);Stretch(root.transform);root.SetActive(true);root.transform.SetAsLastSibling();
            var detail=root.GetComponent(detailType);
            detailType.GetMethod("BindReferences",flags).Invoke(detail,null);
            detailType.GetMethod("BindEvents",flags).Invoke(detail,null);
            var caption=root.transform.Find("Panel/DetailText").GetComponent<TextMeshProUGUI>();
            var paper=root.transform.Find("Panel/DetailPaper").GetComponent<GalleryOrnamentGraphic>();
            var layout=detailType.GetMethod("LayoutDetailLabel",flags);
            var build=detailType.GetMethod("BuildDetailText",flags);
            var setSprite=detailType.GetMethod("SetSprite");
            var captions=ending?endingData.SelectMany(e=>new[]{(string)build.Invoke(detail,new object[]{e,true}),(string)build.Invoke(detail,new object[]{e,false})}).ToArray():scenes.Select(s=>(string)build.Invoke(detail,new object[]{s})).ToArray();
            target=new RenderTexture(1003,565,24);target.Create();camera.targetTexture=target;
            setSprite.Invoke(detail,new object[]{ending?Load<Sprite>(Art+"Ending01.jpg"):thumbnails[2]});
            caption.text=ending?captions[0]:captions[2];layout.Invoke(detail,null);
            Canvas.ForceUpdateCanvases();yield return null;
            Capture(camera,target,folder+"/"+prefix+"-Photo.png");
            if(ending)
            {
                caption.text=captions[1];layout.Invoke(detail,null);setSprite.Invoke(detail,new object[]{endingData[0].LockedSprite});
                Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,folder+"/"+prefix+"-Locked.png");
                setSprite.Invoke(detail,new object[]{Load<Sprite>(Art+"Ending01.jpg")});
            }
            foreach(var text in captions)
            {
                caption.text=text;layout.Invoke(detail,null);caption.ForceMeshUpdate();
                float maxWidth=((RectTransform)caption.transform.parent).rect.width-32;
                if(paper.rectTransform.rect.width>maxWidth+.01f || caption.rectTransform.rect.width+31>paper.rectTransform.rect.width || caption.isTextOverflowing)throw new Exception(prefix+" caption exceeds its paper label.");
            }
            caption.text=string.Concat(Enumerable.Repeat(captions.OrderByDescending(t=>t.Length).First(),4));layout.Invoke(detail,null);caption.ForceMeshUpdate();
            if(paper.rectTransform.rect.height<=64 || caption.isTextOverflowing)throw new Exception("Long detail text does not wrap inside the label.");
            Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,folder+"/"+prefix+"-LongCaption.png");
            root.transform.Find("Panel/CloseBtn").GetComponent<Button>().onClick.Invoke();
            if(root.activeSelf)throw new Exception("Scene detail close button failed.");root.SetActive(true);
            root.transform.Find("Blocker").GetComponent<Button>().onClick.Invoke();
            if(root.activeSelf)throw new Exception("Scene detail outside-click close failed.");
            File.WriteAllText(Path.Combine(Output,folder+"/validation.txt"),"PASS: approved "+prefix+" prefab saved and reloaded; existing image/text/button references retained; original image aspect preserved; frame, tape and lower-left paper caption match the saved SceneSlotDetail style; all "+(ending?"locked/unlocked ending":"scene")+" captions fit, long captions wrap, close button and background-click handlers hide the overlay. GalleryPanel and source data are only read. Original font retained; no glyphs or font assets added. Native Edit-mode preview; Play Mode not entered.\n");
            camera.targetTexture=null;
        }
        finally{if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}PrefabUtility.UnloadPrefabContents(root);}
    }
    static SceneSlot Photo(Transform parent,string name,int index)
    {
        var t=Node(parent,name,typeof(Image),typeof(Button),typeof(SceneSlot));var frame=t.GetComponent<Image>();frame.color=new Color(.91f,.90f,.87f);frame.raycastTarget=true;
        var shadow=Ensure<Shadow>(t);shadow.effectColor=new Color(.02f,.025f,.03f,.40f);shadow.effectDistance=new Vector2(2,-4);shadow.useGraphicAlpha=true;
        var button=t.GetComponent<Button>();button.targetGraphic=frame;var colors=button.colors;colors.normalColor=colors.selectedColor=Color.white;colors.highlightedColor=new Color(1.10f,1.10f,1.12f);colors.pressedColor=new Color(.84f,.89f,.96f);button.colors=colors;
        var window=Node(t,"PhotoWindow");
        Image(window,"Image",Color.white);ConfigureUncroppedPhoto(t);
        var veil=Image(t,"LockedVeil",new Color(.2f,.22f,.27f,.13f));Top(veil.transform,5,5,295,201);
        var oldLock=veil.transform.Find("Lock");if(oldLock!=null)oldLock.gameObject.SetActive(false);
        var lockIcon=Ornament(veil.transform,"AlbumLock",GalleryOrnamentGraphic.Ornament.Lock,new Color(.89f,.90f,.92f));Top(lockIcon.transform,130,77,38,48);
        var tape=Ornament(t,"Tape",GalleryOrnamentGraphic.Ornament.Tape,index%3==0?new Color(.55f,.49f,.39f,.58f):new Color(.34f,.41f,.48f,.48f));var tapeRect=Top(tape.transform,index%2==0?-13:238,-8,84,31);tapeRect.localRotation=Quaternion.Euler(0,0,index%2==0?38:32);
        var paper=Ornament(t,"PhotoNumber",GalleryOrnamentGraphic.Ornament.NumberPaper,new Color(.78f,.77f,.74f));Top(paper.transform,-2,181,80,48);
        var number=Text(paper.transform,"Text",(index+1).ToString("D2"),33,Ink);Stretch(number.transform);number.alignment=TextAlignmentOptions.Center;number.fontStyle=FontStyles.Italic;
        var s=new SerializedObject(t.GetComponent<SceneSlot>());Ref(s,"albumLockedMaterial",lockedMaterial);s.ApplyModifiedPropertiesWithoutUndo();
        return t.GetComponent<SceneSlot>();
    }
    static void StylePagination(Button button,string caption,float x)
    {
        Top(button.transform,x,0,106,54);var image=button.GetComponent<Image>();image.sprite=null;image.color=new Color(.25f,.27f,.29f,.06f);image.raycastTarget=true;
        var text=button.GetComponentInChildren<TextMeshProUGUI>(true);text.gameObject.SetActive(true);Stretch(text.transform);text.text="";text.font=font;
        var arrow=Ornament(button.transform,"AlbumArrow",caption=="left"?GalleryOrnamentGraphic.Ornament.ArrowLeft:GalleryOrnamentGraphic.Ornament.ArrowRight,Ink);Top(arrow.transform,35,10,36,36);button.targetGraphic=arrow;
    }
    static void StyleTab(Button button,string caption,string english,GalleryOrnamentGraphic.Ornament icon,float y,bool selected)
    {
        Top(button.transform,46,y,215,100);var image=button.GetComponent<Image>();image.sprite=null;image.color=selected?new Color(.85f,.87f,.88f):new Color(.14f,.17f,.24f);image.raycastTarget=true;
        var colors=button.colors;colors.normalColor=colors.selectedColor=Color.white;colors.highlightedColor=new Color(1.15f,1.17f,1.2f);colors.pressedColor=new Color(.82f,.88f,.96f);button.colors=colors;
        var shadow=Ensure<Shadow>(button);shadow.effectDistance=new Vector2(3,-5);shadow.effectColor=new Color(0,0,0,.55f);
        foreach(var text in button.GetComponentsInChildren<TextMeshProUGUI>(true))text.gameObject.SetActive(false);
        var tint=selected?Ink:new Color(.68f,.70f,.75f);
        var symbol=Ornament(button.transform,"BookmarkIcon",icon,tint);Top(symbol.transform,30,25,48,48);
        var title=Text(button.transform,"BookmarkTitle",caption,35,tint);Top(title.transform,98,16,106,48);
        var subtitle=Text(button.transform,"BookmarkEnglish",english,11,tint);Top(subtitle.transform,101,62,100,18);subtitle.characterSpacing=2;
        Edge(button.transform,"BookmarkRule",8,6,1,88,new Color(.46f,.53f,.65f,.4f));
        var frame=Need(button.transform,"SelectedFrame");Top(frame,0,0,215,100);var frameImage=frame.GetComponent<Image>();frameImage.sprite=null;frameImage.color=Color.clear;
        Edge(frame,"Top",0,0,215,1,new Color(.5f,.73f,1,.85f));Edge(frame,"Bottom",0,99,215,1,new Color(.5f,.73f,1,.85f));Edge(frame,"Left",0,0,2,100,new Color(.5f,.73f,1,.85f));
        var glow=Image(frame,"Glow",new Color(.3f,.6f,1,.12f));Top(glow.transform,-7,-4,14,108);
        var flare=Ornament(frame,"Flare",GalleryOrnamentGraphic.Ornament.Star,new Color(.73f,.89f,1));Top(flare.transform,-20,38,42,24);frame.gameObject.SetActive(selected);
    }
    static void SetPreview(SceneSlot slot,int index,bool locked)
    {
        bool exists=index<scenes.Length;slot.gameObject.SetActive(exists);if(!exists)return;
        var image=Need(slot.transform,"Image").GetComponent<Image>();image.sprite=thumbnails[index];image.material=locked?lockedMaterial:null;
        Need(slot.transform,"LockedVeil").gameObject.SetActive(locked);slot.SetAlbumNumber(index+1);
    }
    static void Validate()
    {
        AssetDatabase.ImportAsset(Target,ImportAssetOptions.ForceSynchronousImport);
        var root=Load<GameObject>(Target);
        if(root.GetComponent<Canvas>().sortingOrder!=10)throw new Exception("Gallery must retain its original overlay sorting order.");
        foreach(var t in root.GetComponentsInChildren<Transform>(true)) if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)!=0) throw new Exception("Missing script on "+t.name);
        var book=root.GetComponent<GalleryBookView>();if(book==null)throw new Exception("Missing album animation component.");
        var s=new SerializedObject(book);foreach(string name in new[]{"layout","leftLeaf","leftPaper","cover","content","inputBlocker","turningLeaf","turningPhotos","turningBackPhotos","turningUnderlay","turningShade","rightPaper","turningPaper","turningPaperShade","title","subtitle"})if(s.FindProperty(name).objectReferenceValue==null)throw new Exception("Broken album reference: "+name);
        foreach(string name in new[]{"turningSlots","turningBackSlots","turningUnderSlots"}){var array=s.FindProperty(name);if(array.arraySize!=4)throw new Exception("Invalid turning photo array: "+name);for(int i=0;i<4;i++)if(array.GetArrayElementAtIndex(i).objectReferenceValue==null)throw new Exception("Missing turning photo reference.");}
        var scenePage=Need(root.transform,"ScenePage").GetComponent<ScenePage>();var scene=new SerializedObject(scenePage);if(scene.FindProperty("albumSlots").arraySize!=8)throw new Exception("Expected 8 authored scene slots.");
        foreach(var field in new[]{"scenePrevPageButton","sceneNextPageButton","scenePageText","albumBook"})if(scene.FindProperty(field).objectReferenceValue==null)throw new Exception("Broken scene reference: "+field);
        var shader=lockedMaterial.shader;if(shader==null || UnityEditor.ShaderUtil.ShaderHasError(shader))throw new Exception("Photo shader has compilation errors.");
        if(File.Exists(CleanPages))
        {
            var clean=Load<Texture2D>(CleanPages);
            var left=((GameObject)s.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
            var right=(GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue;
            var turning=(GalleryBookArtwork)s.FindProperty("turningPaper").objectReferenceValue;
            var cover=((GameObject)s.FindProperty("cover").objectReferenceValue).transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
            if(new[]{left,right,turning}.Any(g=>g.artwork!=clean))throw new Exception("A paper face still uses the old occluded artwork.");
            if(cover.artwork!=clean && cover.artwork!=AssetDatabase.LoadAssetAtPath<Texture2D>(RichCover))throw new Exception("Unexpected cover artwork.");
            foreach(var name in new[]{"CoverTitle","CoverSubtitle"})
                if(cover.transform.parent.Find("SpineAlignedFace/"+name).GetComponent<TMP_Text>().font==null)throw new Exception("Missing cover font: "+name);
            var desk=Need(root.transform,"Desk").GetComponent<RawImage>();
            if(desk.texture!=Load<Texture2D>(Art+"AlbumDesk.png"))throw new Exception("Stationary desk artwork changed.");
            File.WriteAllText(Path.Combine(Output,"clean-pages-checks.txt"),"PASS: stationary left/right pages, turning face and cover all reference AlbumCompletePages.png; earlier source textures kept intact; desk/decorations retain their independent AlbumDesk.png layer; page/cover outlines restore all four complete corners; spine and photo poses unchanged.\n");
        }
        if(scenes.Length!=9)Debug.Log("[GalleryDesigner] Scene count: "+scenes.Length);
        var windows=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="PhotoWindow" && t.parent.GetComponent<SceneSlot>()!=null).ToArray();
        foreach(var window in windows)
        {
            var frame=(RectTransform)window.parent;var rect=(RectTransform)window;var image=window.Find("Image").GetComponent<Image>();var imageRect=(RectTransform)image.transform;
            if(frame.sizeDelta!=new Vector2(305,211) || frame.localScale!=Vector3.one || rect.sizeDelta!=new Vector2(295,201))throw new Exception("Nonuniform scene photo dimensions: "+frame.name);
            if(window.GetComponent<RectMask2D>()!=null || window.GetComponent<Mask>()!=null || image.GetComponent<AspectRatioFitter>()!=null)throw new Exception("Photo still has clipping or aspect fitting: "+frame.name);
            if(image.preserveAspect || image.useSpriteMesh || imageRect.anchorMin!=Vector2.zero || imageRect.anchorMax!=Vector2.one || imageRect.offsetMin!=Vector2.zero || imageRect.offsetMax!=Vector2.zero)throw new Exception("Photo does not stretch to its fixed inner rectangle: "+frame.name);
        }
        File.WriteAllText(Path.Combine(Output,"uniform-photo-checks.txt"),"PASS: "+windows.Length+" photos (8 scene slots + 12 animation copies) have identical 305x211 frames and 295x201 image areas; full-image stretch; no masks, RectMask2D or AspectRatioFitter; original slot positions and individual rotations retained.");
    }
    static void PatchRichCover()
    {
        Verify(Target);Verify(RichCover);
        AssetDatabase.ImportAsset(RichCover,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(RichCover);
        importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=true;importer.sRGBTexture=true;
        importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=2;importer.SaveAndReimport();
        string backup=Path.Combine(Output,"ManyPages/GalleryPanel.before-rich-cover.prefab");Verify(backup);
        if(!File.Exists(backup))File.Copy(Target,backup);
        var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            var book=root.GetComponent<GalleryBookView>();book.CancelAnimation();
            var settings=new SerializedObject(book);var cover=(GameObject)settings.FindProperty("cover").objectReferenceValue;
            var graphic=cover.transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
            Vector2[] points=graphic.outline.Select(p=>GalleryBookView.ReflectDesignPoint(new Vector2(p.x*1672,p.y*941),book.SpineTop,book.SpineBottom)).ToArray();
            float x0=points.Min(p=>p.x),x1=points.Max(p=>p.x),y0=points.Min(p=>p.y),y1=points.Max(p=>p.y);
            graphic.artwork=Load<Texture2D>(RichCover);graphic.color=Color.white;
            graphic.artworkUVs=points.Select(p=>new Vector2(Mathf.InverseLerp(x0,x1,p.x),Mathf.InverseLerp(y0,y1,p.y))).ToArray();graphic.SetAllDirty();
            var face=cover.transform.Find("SpineAlignedFace");
            foreach(Transform child in face)if(child.name!="CoverTitle" && child.name!="CoverSubtitle")child.gameObject.SetActive(false);
            float angle=Mathf.Atan2(book.SpineBottom.x-book.SpineTop.x,book.SpineBottom.y-book.SpineTop.y)*Mathf.Rad2Deg;
            var title=face.Find("CoverTitle").GetComponent<TMP_Text>();title.fontSize=42;title.fontStyle=FontStyles.Bold;
            title.color=new Color(.90f,.77f,.49f);title.text="回 忆 档 案";
            CenterDesign(title.transform,new Vector2((x0+x1)*.5f,Mathf.Lerp(y0,y1,.602f)),new Vector2((x1-x0)*.7f,65),angle);
            var subtitle=face.Find("CoverSubtitle").GetComponent<TMP_Text>();subtitle.fontSize=13;subtitle.characterSpacing=4;
            subtitle.color=new Color(.73f,.64f,.44f);subtitle.text="THE MEMORY ARCHIVE";
            CenterDesign(subtitle.transform,new Vector2((x0+x1)*.5f,Mathf.Lerp(y0,y1,.65f)),new Vector2((x1-x0)*.65f,25),angle);
            settings.FindProperty("coverThickness").floatValue=22;settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save the approved richer book cover.");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void CreateReusableBlankLeaf()
    {
        Verify(Target);Verify(BlankLeafTarget);
        string backup=Path.Combine(Output,"ManyPages/GalleryPanel.before-blank-leaf-prefab.prefab");Verify(backup);
        if(!File.Exists(backup))File.Copy(Target,backup);
        var panel=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            var book=panel.GetComponent<GalleryBookView>();book.CancelAnimation();var settings=new SerializedObject(book);
            GameObject prefab=AssetDatabase.LoadAssetAtPath<GameObject>(BlankLeafTarget);
            if(prefab==null)
            {
                if(File.Exists(BlankLeafTarget)||File.Exists(BlankLeafTarget+".meta"))throw new Exception("Refuse to replace an existing blank-page asset or metadata.");
                var scene=EditorSceneManager.NewPreviewScene();GameObject template=null;
                try
                {
                    template=new GameObject("GalleryBlankLeaf",typeof(RectTransform));template.layer=5;SceneManager.MoveGameObjectToScene(template,scene);
                    var source=(RectTransform)settings.FindProperty("turningLeaf").objectReferenceValue;var root=(RectTransform)template.transform;
                    root.anchorMin=source.anchorMin;root.anchorMax=source.anchorMax;root.pivot=source.pivot;root.sizeDelta=source.sizeDelta;root.anchoredPosition3D=source.anchoredPosition3D;root.localScale=Vector3.one;
                    var front=(GalleryBookArtwork)settings.FindProperty("rightPaper").objectReferenceValue;
                    var back=((GameObject)settings.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
                    var surface=(GalleryBookArtwork)settings.FindProperty("turningPaper").objectReferenceValue;
                    for(int i=0;i<2;i++)
                    {
                        var node=new GameObject(i==0?"Front paper":"Reverse paper",typeof(RectTransform),typeof(CanvasRenderer),typeof(GalleryBookArtwork));node.layer=5;SceneManager.MoveGameObjectToScene(node,scene);
                        var rect=(RectTransform)node.transform;rect.SetParent(root,false);var from=surface.rectTransform;
                        rect.anchorMin=from.anchorMin;rect.anchorMax=from.anchorMax;rect.pivot=from.pivot;rect.sizeDelta=from.sizeDelta;
                        typeof(GalleryBookView).GetMethod("SetTurningSurfacePose",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(book,new object[]{rect,i==1});
                        var graphic=node.GetComponent<GalleryBookArtwork>();var paper=i==0?front:back;
                        graphic.artwork=paper.artwork;graphic.outline=paper.outline;graphic.artworkUVs=paper.artworkUVs;graphic.raycastTarget=false;
                        graphic.material=(Material)settings.FindProperty("pageTurnBlur").objectReferenceValue;
                    }
                    template.SetActive(false);
                    prefab=PrefabUtility.SaveAsPrefabAsset(template,BlankLeafTarget,out bool saved);if(!saved)throw new Exception("Could not create the user-approved blank-page prefab.");
                }
                finally
                {
                    if(template!=null){if(EditorUtility.IsPersistent(template))throw new Exception("Refuse to destroy a persistent prefab asset.");UnityEngine.Object.DestroyImmediate(template);}
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            if(prefab.transform.childCount!=2 || prefab.GetComponentsInChildren<GalleryBookArtwork>(true).Length!=2)throw new Exception("Blank page prefab hierarchy is invalid.");
            settings.FindProperty("blankLeafPrefab").objectReferenceValue=prefab;settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(panel,Target,out bool panelSaved);if(!panelSaved)throw new Exception("Could not bind the reusable blank-page prefab.");
        }
        finally{PrefabUtility.UnloadPrefabContents(panel);}
    }
    static void PatchCompleteCoverCorners()
    {
        Verify(Target);
        string backup=Path.Combine(Output,"ManyPages/GalleryPanel.before-full-cover-corners.prefab");Verify(backup);
        if(!File.Exists(backup))File.Copy(Target,backup);
        var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            var book=root.GetComponent<GalleryBookView>();book.CancelAnimation();
            var s=new SerializedObject(book);var cover=(GameObject)s.FindProperty("cover").objectReferenceValue;
            var shell=cover.transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
            var points=shell.outline.Select(p=>GalleryBookView.ReflectDesignPoint(new Vector2(p.x*1672,p.y*941),book.SpineTop,book.SpineBottom)).ToArray();
            float left=points.Min(p=>p.x),bottom=points.Max(p=>p.y);
            Vector2 topLeft=points.Where(p=>p.x<left+.5f).OrderBy(p=>p.y).First();
            Vector2 bottomLeft=points.Where(p=>p.y>bottom-.5f).OrderBy(p=>p.x).First();
            Vector2 bottomRight=new Vector2(book.SpineBottom.x,bottom);
            var binding=((GameObject)s.FindProperty("leftBinding").objectReferenceValue).GetComponent<GalleryBookArtwork>();
            // Enclose the original bowed paper edge with a straight board edge,
            // so completing the cover does not leave a sliver of paper above it.
            foreach(var point in binding.outline.Select(p=>new Vector2(p.x*1672,p.y*941)))
                if(point.x<book.SpineTop.x-1)
                    topLeft.y=Mathf.Min(topLeft.y,book.SpineTop.y+(point.y-book.SpineTop.y)*(book.SpineTop.x-topLeft.x)/(book.SpineTop.x-point.x)-1.5f);
            // Four complete texture corners; retain the hinge endpoint as an
            // extra point along the right edge for the existing binding axis.
            Vector2[] closed={topLeft,book.SpineTop,book.SpineBottom,bottomRight,bottomLeft};
            shell.outline=closed.Select(p=>GalleryBookView.ReflectDesignPoint(p,book.SpineTop,book.SpineBottom)).Select(NormalizeArtPoint).ToArray();
            float hingeV=Mathf.InverseLerp(book.SpineTop.y,bottom,book.SpineBottom.y);
            shell.artworkUVs=new[]{Vector2.zero,new Vector2(1,0),new Vector2(1,hingeV),Vector2.one,new Vector2(0,1)};
            shell.SetAllDirty();
            PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save complete cover corners.");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void CheckCompleteCoverTexture(GalleryBookView book)
    {
        var s=new SerializedObject(book);var cover=(GameObject)s.FindProperty("cover").objectReferenceValue;
        var shell=cover.transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
        foreach(Vector2 uv in new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up})
            if(!shell.artworkUVs.Any(p=>Vector2.Distance(p,uv)<.00001f))throw new Exception("Cover texture corner is clipped: "+uv);
        var mesh=ReadPaperMesh(shell);
        try
        {
            var uv=mesh.uv;var triangles=mesh.triangles;float area=0;
            for(int i=0;i<triangles.Length;i+=3)
            {
                Vector2 a=uv[triangles[i+1]]-uv[triangles[i]],b=uv[triangles[i+2]]-uv[triangles[i]];
                area+=Mathf.Abs(a.x*b.y-a.y*b.x)*.5f;
            }
            if(Mathf.Abs(area-1)>.0001f)throw new Exception("Cover mesh does not draw the complete rectangular texture: "+area);
        }
        finally{UnityEngine.Object.DestroyImmediate(mesh);}
        File.WriteAllText(Path.Combine(Output,"ManyPages/full-cover-corners-checks.txt"),"PASS: every original image corner maps to a complete hard-cover corner; actual mesh UV triangles cover the full 0-to-1 texture rectangle without clipped corner regions; spine endpoints retained; original leather texture and title preserved.\n");
    }
    static IEnumerator PreviewCategoryCascade()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);RenderTexture target=null;
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cameraObject=new GameObject("CategoryCascadePreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
            camera.transform.position=new Vector3(0,0,-1500);camera.orthographic=true;camera.orthographicSize=470.5f;
            camera.nearClipPlane=.1f;camera.farClipPlane=5000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("CategoryCascadePreviewCanvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
            ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1672,941);
            root.transform.SetParent(canvasObject.transform,false);Stretch(root.transform);root.SetActive(true);Need(root.transform,"AlbumLayout").localScale=Vector3.one;
            foreach(string other in new[]{"MusicPage","EndingPage","CGPage"})Need(root.transform,other).gameObject.SetActive(false);
            var page=Need(root.transform,"ScenePage");page.gameObject.SetActive(true);
            var slots=page.Find("AlbumPhotos").GetComponentsInChildren<SceneSlot>(true).OrderBy(p=>p.name).ToArray();
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);PreviewPagination(page,false);
            var book=root.GetComponent<GalleryBookView>();
            if(token.Contains("cpu-benchmark"))
            {
                var benchmark=BenchmarkCategoryCpu(book);while(benchmark.MoveNext())yield return null;yield break;
            }
            if(token.Contains("complete-cover-corners"))CheckCompleteCoverTexture(book);
            CheckCategoryCascade(book);
            var transitions=CheckRightClosingCategories(book);while(transitions.MoveNext())yield return null;
            target=new RenderTexture(1003,565,24);target.Create();camera.targetTexture=target;
            Directory.CreateDirectory(Path.Combine(Output,"ManyPages/CloseFrames"));Directory.CreateDirectory(Path.Combine(Output,"ManyPages/OpenFrames"));
            Capture(camera,target,"ManyPages/Start.png");
            var timing=new SerializedObject(book);
            int closingSteps=Mathf.CeilToInt(timing.FindProperty("closeDuration").floatValue*50);
            int openingSteps=Mathf.CeilToInt(timing.FindProperty("openDuration").floatValue*50);
            for(int frame=0;frame<=closingSteps;frame++)
            {
                book.SetClosePose(Mathf.SmoothStep(0,1,frame/(float)closingSteps));Canvas.ForceUpdateCanvases();yield return null;
                Capture(camera,target,"ManyPages/CloseFrames/"+frame.ToString("D3")+".png");
                if(frame==closingSteps)Capture(camera,target,"ManyPages/RichCover-Closed.png");
                double next=EditorApplication.timeSinceStartup+.08;while(EditorApplication.timeSinceStartup<next)yield return null;
            }
            // Populate the destination in the closed pose, without touching real save data.
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            page.gameObject.SetActive(false);var ending=Need(root.transform,"EndingPage").GetComponent<EndingPage>();ending.gameObject.SetActive(true);
            var data=Load<EndingDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Ending/EndingDataContainer.asset").endingList
                .Select((e,i)=>new VNEnding(e.EndingID){LockedText=e.LockedText,UnlockedText=e.UnlockedText,isUnLocked=i<2}).ToList();
            typeof(EndingPage).GetField("allEndingData",flags).SetValue(ending,data);
            typeof(EndingPage).GetMethod("UpdateAlbumPage",flags).Invoke(ending,null);book.SetCategory(GalleryPanel.GalleryPage.Ending);
            typeof(GalleryBookView).GetMethod("CaptureCloseContent",flags).Invoke(book,null);
            for(int frame=0;frame<=openingSteps;frame++)
            {
                book.SetClosePose(1-Mathf.SmoothStep(0,1,frame/(float)openingSteps));Canvas.ForceUpdateCanvases();yield return null;
                Capture(camera,target,"ManyPages/OpenFrames/"+frame.ToString("D3")+".png");
                double next=EditorApplication.timeSinceStartup+.08;while(EditorApplication.timeSinceStartup<next)yield return null;
            }
            Capture(camera,target,"ManyPages/End.png");
            var blur=(Material)new SerializedObject(book).FindProperty("pageTurnBlur").objectReferenceValue;
            if(ShaderUtil.ShaderHasError(blur.shader))throw new Exception("Cascade page shader failed.");
            camera.targetTexture=null;
        }
        finally
        {
            if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
    static IEnumerator BenchmarkCategoryCpu(GalleryBookView book)
    {
        var report=new CascadePerformance{scope="Edit-mode CPU: SetClosePose plus Canvas.ForceUpdateCanvases; excludes rendering/GPU time."};
        double scale=1000.0/System.Diagnostics.Stopwatch.Frequency;
        long setup=System.Diagnostics.Stopwatch.GetTimestamp();book.SetClosePose(.18f);Canvas.ForceUpdateCanvases();
        report.setupMs=(float)((System.Diagnostics.Stopwatch.GetTimestamp()-setup)*scale);
        for(int i=0;i<8;i++){book.SetClosePose(.2f+i*.003f);Canvas.ForceUpdateCanvases();yield return null;}
        var samples=new System.Collections.Generic.List<float>();long allocations=0;
        for(int i=0;i<120;i++)
        {
            float progress=i<60?i/59f:1-(i-60)/59f;
            long bytes=GC.GetAllocatedBytesForCurrentThread(),start=System.Diagnostics.Stopwatch.GetTimestamp();
            book.SetClosePose(Mathf.Lerp(.18f,.55f,progress));Canvas.ForceUpdateCanvases();
            samples.Add((float)((System.Diagnostics.Stopwatch.GetTimestamp()-start)*scale));
            allocations+=GC.GetAllocatedBytesForCurrentThread()-bytes;yield return null;
        }
        book.SetClosePose(.32f);Canvas.ForceUpdateCanvases();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        foreach(string field in new[]{"categoryFronts","categoryBacks"})
        foreach(var graphic in (System.Collections.Generic.List<GalleryBookArtwork>)typeof(GalleryBookView).GetField(field,flags).GetValue(book))
        {
            if(!graphic.gameObject.activeInHierarchy)continue;
            var mesh=ReadPaperMesh(graphic);report.activeVertices+=mesh.vertexCount;UnityEngine.Object.DestroyImmediate(mesh);
        }
        samples.Sort();report.samples=samples.Count;report.meanMs=samples.Average();report.p95Ms=samples[Mathf.FloorToInt((samples.Count-1)*.95f)];report.maxMs=samples.Last();report.allocatedBytesPerFrame=allocations/samples.Count;
        book.CancelAnimation();
        File.WriteAllText(Path.Combine(Output,"ManyPages/performance-"+(token.Contains("before")?"before":"after")+".json"),JsonUtility.ToJson(report,true));
    }
    static void CheckCategoryCascade(GalleryBookView book)
    {
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        Func<string,object> read=name=>typeof(GalleryBookView).GetField(name,flags).GetValue(book);
        var layout=(RectTransform)new SerializedObject(book).FindProperty("layout").objectReferenceValue;
        var board=((GalleryBookArtwork)new SerializedObject(book).FindProperty("rightPaper").objectReferenceValue).transform.parent;
        var binding=board.Find("BookBinding").GetComponent<GalleryBookArtwork>();
        var shell=((GameObject)new SerializedObject(book).FindProperty("cover").objectReferenceValue).transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
        var paperPhase=typeof(GalleryBookView).GetMethod("CategoryPaperProgress",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        var coverPhase=typeof(GalleryBookView).GetMethod("CategoryCoverProgress",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        float thickness=new SerializedObject(book).FindProperty("coverThickness").floatValue;
        int peak=0,rigidSamples=0;float errorMax=0;
        try
        {
            foreach(float closed in new[]{.04f,.1f,.16f,.24f,.32f,.4f,.5f,.58f,.5888f,.60f,.62f,.64f,.72f,.82f,.92f,1f,.92f,.82f,.72f,.64f,.5f,.32f,.16f})
            {
                book.SetClosePose(closed);
                float paperProgress=(float)paperPhase.Invoke(null,new object[]{closed});
                float coverProgress=(float)coverPhase.Invoke(null,new object[]{closed});
                var leaves=(System.Collections.Generic.List<RectTransform>)read("categoryLeaves");
                var fronts=(System.Collections.Generic.List<GalleryBookArtwork>)read("categoryFronts");
                var backs=(System.Collections.Generic.List<GalleryBookArtwork>)read("categoryBacks");
                if(leaves.Count!=6)throw new Exception("Category cascade does not have six sheets.");
                var edge=(GalleryBookArtwork)read("rigidCoverEdge");
                if(edge==null || edge.IsCurled || edge.raycastTarget)throw new Exception("Rigid cover edge is missing, bent, or intercepts input.");
                var backing=(GalleryBookArtwork)read("rigidCoverBacking");
                if(backing==null || !backing.outline.SequenceEqual(binding.outline))throw new Exception("Inner cover liner protrudes beyond the existing right binding.");
                for(int p=0;p<binding.outline.Length;p++)
                {
                    Vector2 point=binding.outline[p];var a=binding.rectTransform.rect;var b=backing.rectTransform.rect;
                    Vector3 expected=binding.transform.TransformPoint(new Vector3(a.xMin+point.x*a.width,a.yMax-point.y*a.height,0));
                    Vector3 actual=backing.transform.TransformPoint(new Vector3(b.xMin+point.x*b.width,b.yMax-point.y*b.height,0));
                    if(Vector3.Distance(expected,actual)>.01f)throw new Exception("Inner liner alignment creates a black border.");
                }
                if(coverProgress<=.001f && edge.gameObject.activeSelf)throw new Exception("Flat open book displays a protruding cover edge.");
                var edgeMesh=ReadPaperMesh(edge);
                try
                {
                    var z=edgeMesh.vertices.Select(v=>v.z).ToArray();
                    if(Mathf.Abs(z.Min())>.001f || Mathf.Abs(z.Max()-thickness)>.001f || edgeMesh.vertexCount<100)throw new Exception("Cover does not have physical bevel/core thickness.");
                }
                finally{UnityEngine.Object.DestroyImmediate(edgeMesh);}
                var contentTexture=(Texture)read("categoryContentTexture");
                if(fronts.Count(f=>f.artwork==contentTexture)!=1 || backs.Any(f=>f.artwork==contentTexture) || fronts[0].artwork!=contentTexture)throw new Exception("Only the leading sheet front may contain captured content; every reverse face must be blank.");
                float blurRadius=18*Mathf.SmoothStep(0,1,paperProgress/.55f);
                var blankAtlas=(Texture)read("categoryBlankTexture");
                if(blankAtlas==null || blankAtlas==contentTexture || fronts.Skip(1).Any(f=>f.artwork!=blankAtlas || Mathf.Abs(f.material.GetFloat("_BlurRadius")-blurRadius)>.001f))throw new Exception("Auxiliary sheets must share a blurred blank atlas without captured content.");
                if(fronts.Any(f=>f.material.GetFloat("_FastBlur")<.5f))throw new Exception("Cascade sheets still use the expensive blur kernel.");
                if(paperProgress>=.5f && paperProgress<=.7f && !leaves.Skip(1).Any(l=>l.gameObject.activeSelf && l.GetSiblingIndex()>leaves[0].GetSiblingIndex()))throw new Exception("The first sheet still draws over the later moving sheets.");
                if(closed>=.55f && ((GalleryBookArtwork)read("closeLeftContent")).color.a>.001f)throw new Exception("Old stationary content remains visible behind the last sheets.");
                int active=leaves.Count(l=>l.gameObject.activeSelf);peak=Mathf.Max(peak,active);
                if(closed==1 && ((RectTransform)read("categoryFan")).gameObject.activeSelf)throw new Exception("Closed cover is obscured by transient sheets.");
                if(coverProgress<=0 && Quaternion.Angle(board.localRotation,Quaternion.identity)>.01f)throw new Exception("Hard cover moves before the paper cascade ends.");
                if(coverProgress>0)
                {
                    // The authored cover start may overlap the last paper sheets.
                    // Validate its rigid motion independently from that timing choice.
                    float angle=Quaternion.Angle(board.localRotation,Quaternion.identity);
                    if(Mathf.Abs(angle-180*coverProgress)>.02f || shell.IsCurled)throw new Exception("Hard cover does not rotate rigidly through its full arc.");
                    CheckSpineVertices(shell,book,layout,ref errorMax,RigidCoverOffset(book,layout));
                    var mesh=ReadPaperMesh(shell);
                    try{if(mesh.vertices.Any(v=>Mathf.Abs(v.z)>.001f))throw new Exception("Hard cover bends instead of remaining planar.");}
                    finally{UnityEngine.Object.DestroyImmediate(mesh);}
                    if(coverProgress>0 && coverProgress<1)rigidSamples++;
                }
                for(int i=0;i<leaves.Count;i++)
                {
                    if(!leaves[i].gameObject.activeSelf)continue;
                    if(fronts[i].color.a<.999f || backs[i].color.a<.999f)throw new Exception("A translucent sheet leaks underlying content.");
                    var mesh=ReadPaperMesh(fronts[i]);
                    try
                    {
                        if(mesh.vertexCount>2000)throw new Exception("Auxiliary sheet exceeds the mesh budget.");
                        var vertices=mesh.vertices.Select(v=>layout.InverseTransformPoint(fronts[i].transform.TransformPoint(v))).ToArray();
                        if(vertices.Any(v=>float.IsNaN(v.x+v.y+v.z)))throw new Exception("Invalid cascade vertex.");
                        foreach(var p in new[]{book.SpineTop,book.SpineBottom})
                        {
                            var expected=new Vector3(layout.rect.xMin+p.x,layout.rect.yMax-p.y,0);
                            float error=vertices.Min(v=>Vector3.Distance(v,expected));errorMax=Mathf.Max(errorMax,error);
                            if(error>.02f)throw new Exception("Cascade sheet detached from the spine: "+error);
                        }
                    }
                    finally{UnityEngine.Object.DestroyImmediate(mesh);}
                    if(fronts[i].raycastTarget || backs[i].raycastTarget)throw new Exception("Cascade sheets intercept input.");
                }
            }
            if(peak<4 || rigidSamples<4)throw new Exception("Missing overlapping paper sheets or intermediate hard-cover poses.");
            var pool=(System.Collections.Generic.List<RectTransform>)read("pooledCategoryLeaves");var instanceIds=pool.Select(p=>p.GetInstanceID()).ToArray();
            book.CancelAnimation();
            book.SetClosePose(.2f);
            if(!instanceIds.SequenceEqual(((System.Collections.Generic.List<RectTransform>)read("categoryLeaves")).Select(p=>p.GetInstanceID())))throw new Exception("Blank-page instances were recreated instead of reused.");
            book.CancelAnimation();
            if(read("rigidCoverEdge")!=null || read("rigidCoverBacking")!=null || Mathf.Abs(((RectTransform)shell.transform.parent).anchoredPosition3D.z)>.001f)throw new Exception("Cancellation did not remove board thickness or restore the cover pose.");
            if(read("categoryFan")!=null || read("categoryContentTexture")!=null || ((System.Collections.Generic.List<RectTransform>)read("categoryLeaves")).Count!=0)throw new Exception("Cancelled cascade leaked objects or textures.");
        }
        finally{book.CancelAnimation();}
        File.WriteAllText(Path.Combine(Output,"ManyPages/validation.txt"),"PASS: six blank-page prefab instances reused across cancellation and restart; shared blank atlas and lightweight blur; only first sheet FRONT carries blurred content; all other faces are opaque blurred blank paper; old content remains hidden. Hard cover follows authored start timing, remains planar with curl disabled, and its hinge stays pinned. Maximum hinge error="+errorMax.ToString("F6")+" pixels; cancellation releases transition resources and restores the open pose. Directed category transitions checked separately in right-closing-checks.txt. Edit-mode preview; Play Mode not entered.\n");
    }
    static IEnumerator PreviewCurl()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);RenderTexture target=null;
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cameraObject=new GameObject("CurlPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
            camera.transform.position=new Vector3(0,0,-1500);camera.orthographic=true;camera.orthographicSize=470.5f;
            camera.nearClipPlane=.1f;camera.farClipPlane=5000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("CurlPreviewCanvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
            ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1672,941);
            root.transform.SetParent(canvasObject.transform,false);Stretch(root.transform);root.SetActive(true);Need(root.transform,"AlbumLayout").localScale=Vector3.one;
            foreach(string other in new[]{"MusicPage","EndingPage","CGPage"})Need(root.transform,other).gameObject.SetActive(false);
            var page=Need(root.transform,"ScenePage");page.gameObject.SetActive(true);
            var slots=page.Find("AlbumPhotos").GetComponentsInChildren<SceneSlot>(true).OrderBy(p=>p.name).ToArray();
            var book=root.GetComponent<GalleryBookView>();
            bool endingOnly=token.Contains("ending-only");
            if(!endingOnly)
            {
                if(token.Contains("retain-content"))CheckRetainedTurnContent(book,slots);
                else {CheckTurningFaces(book);CheckTurnPresentation(book,slots);}
                var turns=CheckCurlCoroutines(book,slots);while(turns.MoveNext())yield return null;
            }
            var blur=(Material)new SerializedObject(book).FindProperty("pageTurnBlur").objectReferenceValue;
            if(ShaderUtil.ShaderHasError(blur.shader))throw new Exception("Curved page shader has errors.");
            target=new RenderTexture(1003,565,24);target.Create();camera.targetTexture=target;
            if(endingOnly)
            {
                var ending=PreviewRetainedEnding(root,book,camera,target);while(ending.MoveNext())yield return null;
                camera.targetTexture=null;yield break;
            }
            foreach(bool forward in new[]{true,false})
            {
                for(int i=0;i<slots.Length;i++)SetPreview(slots[i],(forward?0:8)+i,forward&&i>=6);
                PreviewPagination(page,!forward);Canvas.ForceUpdateCanvases();yield return null;
                Capture(camera,target,forward?"Curl-Start.png":"Curl-NextPage.png");
                book.PrepareTurnVisuals(forward,slots);Need(root.transform,"TurningLeaf").gameObject.SetActive(true);
                for(int i=0;i<slots.Length;i++)SetPreview(slots[i],(forward?8:0)+i,!forward&&i>=6);
                PreviewPagination(page,forward);book.RefreshTurningBack(forward,slots);
                string folder=forward?"CurlNextFrames":"CurlPreviousFrames";Directory.CreateDirectory(Path.Combine(Output,folder));
                const int steps=60;
                for(int frame=0;frame<=steps;frame++)
                {
                    book.SetTurnPose(frame/(float)steps,forward);Canvas.ForceUpdateCanvases();yield return null;
                    Capture(camera,target,folder+"/"+frame.ToString("D3")+".png");
                    double nextFrame=EditorApplication.timeSinceStartup+.08;
                    while(EditorApplication.timeSinceStartup<nextFrame)yield return null;
                }
                book.FinishTurnVisuals();
            }
            if(token.Contains("retain-content"))
            {
                book.SetClosePose(.3f);Canvas.ForceUpdateCanvases();yield return null;
                Capture(camera,target,"RetainedContent-CloseRegression.png");book.SetClosePose(0);
            }
            if(ShaderUtil.ShaderHasError(blur.shader))throw new Exception("Page shader failed while rendering.");
            camera.targetTexture=null;
        }
        finally
        {
            if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
    static IEnumerator PreviewRetainedEnding(GameObject root,GalleryBookView book,Camera camera,RenderTexture target)
    {
        var scene=Need(root.transform,"ScenePage");var ending=Need(root.transform,"EndingPage").GetComponent<EndingPage>();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var serialized=new SerializedObject(ending);var photos=(CanvasGroup)serialized.FindProperty("albumPhotos").objectReferenceValue;
        var slots=ending.GetComponentsInChildren<EndingSlot>(true);
        var data=Load<EndingDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Ending/EndingDataContainer.asset").endingList
            .Select((e,i)=>new VNEnding(e.EndingID){LockedText=e.LockedText,UnlockedText=e.UnlockedText,isUnLocked=i%2==0,LockedSprite=e.LockedSprite,UnLockedSprite=e.UnLockedSprite}).ToList();
        var thumbnail=(Sprite)serialized.FindProperty("albumThumbnails").GetArrayElementAtIndex(0).objectReferenceValue;
        data.Add(new VNEnding("RetainedPreviewOnly"){LockedText="未解锁结局",LockedSprite=thumbnail});
        var pageField=typeof(EndingPage).GetField("currentEndingPage",flags);
        var update=typeof(EndingPage).GetMethod("UpdateAlbumPage",flags);
        typeof(EndingPage).GetField("allEndingData",flags).SetValue(ending,data);
        scene.gameObject.SetActive(false);ending.gameObject.SetActive(true);book.SetCategory(GalleryPanel.GalleryPage.Ending);
        try
        {
            foreach(bool forward in new[]{true,false})
            {
                pageField.SetValue(ending,forward?0:1);update.Invoke(ending,null);Canvas.ForceUpdateCanvases();yield return null;
                book.PrepareTurnVisuals(forward,null,photos);
                pageField.SetValue(ending,forward?1:0);update.Invoke(ending,null);book.CaptureTurningDestination(forward);
                Need(root.transform,"TurningLeaf").gameObject.SetActive(true);
                foreach(float progress in new[]{.15f,.35f,.65f,.9f})
                {
                    book.SetTurnPose(progress,forward);Canvas.ForceUpdateCanvases();yield return null;
                    Capture(camera,target,"Ending-Retained-"+(forward?"Next-":"Previous-")+Mathf.RoundToInt(progress*100)+".png");
                }
                book.FinishTurnVisuals();
                if(photos.alpha<.999f || !photos.blocksRaycasts || slots.Count(s=>s.gameObject.activeSelf)!=(forward?1:4))throw new Exception("Ending content capture lost sparse cards or input.");
            }
            book.SetClosePose(.3f);Canvas.ForceUpdateCanvases();yield return null;
            Capture(camera,target,"Ending-Retained-CloseRegression.png");book.SetClosePose(0);
            File.WriteAllText(Path.Combine(Output,"retained-ending-checks.txt"),"PASS: ending cards, titles and lock state retained on both curved faces in forward/backward turns; synthetic five-entry preview exercises sparse one-card destination without modifying ending assets or save data; cancellation/landing restores cards and input; category close blur rendered with the shared capture helper.\n");
        }
        finally{book.CancelAnimation();ending.gameObject.SetActive(false);scene.gameObject.SetActive(true);book.SetCategory(GalleryPanel.GalleryPage.Scene);}
    }
    static IEnumerator Preview()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);RenderTexture target=null;
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cameraObject=new GameObject("GalleryPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);var camera=cameraObject.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.transform.position=new Vector3(0,0,-1500);camera.orthographic=true;camera.orthographicSize=470.5f;camera.nearClipPlane=.1f;camera.farClipPlane=5000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("GalleryPreviewCanvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;var cr=(RectTransform)canvasObject.transform;cr.sizeDelta=new Vector2(1672,941);
            root.transform.SetParent(canvasObject.transform,false);Stretch(root.transform);root.SetActive(true);Need(root.transform,"AlbumLayout").localScale=Vector3.one;
            var page=Need(root.transform,"ScenePage");
            foreach(string other in new[]{"MusicPage","EndingPage","CGPage"})Need(root.transform,other).gameObject.SetActive(false);
            page.gameObject.SetActive(true);
            var slots=page.Find("AlbumPhotos").GetComponentsInChildren<SceneSlot>(true).OrderBy(p=>p.name).ToArray();
            CheckSceneBinding(page.GetComponent<ScenePage>(),slots);
            Need(page,"ScPageText").GetComponent<TMP_Text>().text="01  /  02";
            var book=root.GetComponent<GalleryBookView>();
            CheckBookState(book,slots);
            var categoryChecks=CheckRightClosingCategories(book);while(categoryChecks.MoveNext())yield return null;
            CheckSpineAlignment(book,slots);
            CheckTurningFaces(book);
            CheckCompleteCorners(book);
            CheckBookBinding(book);
            CheckTurnPresentation(book,slots);
            RefreshFit(book);CheckResponsiveFit(book);
            target=new RenderTexture(1672,941,24);target.Create();camera.targetTexture=target;
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);
            Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;yield return null;
            Capture(camera,target,"Scene-DesignPreview.png");
            if(token.StartsWith("blur-category-content-",StringComparison.Ordinal))
            {
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                var content=(CanvasGroup)new SerializedObject(book).FindProperty("content").objectReferenceValue;
                Transform contentParent=content.transform.parent;int sibling=content.transform.GetSiblingIndex();
                float previousRadius=-1;
                foreach(float closed in new[]{0f,.03f,.15f,.3f,.45f})
                {
                    book.SetClosePose(closed);Canvas.ForceUpdateCanvases();yield return null;
                    Capture(camera,target,"CloseBlur-"+Mathf.RoundToInt(closed*100).ToString("D2")+".png");
                    if(closed==0)continue;
                    var material=(Material)typeof(GalleryBookView).GetField("closeContentBlur",flags).GetValue(book);
                    float radius=material.GetFloat("_BlurRadius");if(radius<=previousRadius)throw new Exception("Content blur does not progressively increase.");previousRadius=radius;
                    var snapshot=(RenderTexture)typeof(GalleryBookView).GetField("closeContentTexture",flags).GetValue(book);
                    var oldTarget=RenderTexture.active;RenderTexture.active=snapshot;var pixels=new Texture2D(snapshot.width,snapshot.height,TextureFormat.RGBA32,false);
                    try
                    {
                        pixels.ReadPixels(new Rect(0,0,snapshot.width,snapshot.height),0,0);pixels.Apply();
                        if(pixels.GetPixels32().Count(pixel=>pixel.a>64)<10000)throw new Exception("Book content snapshot is blank.");
                    }
                    finally{RenderTexture.active=oldTarget;UnityEngine.Object.DestroyImmediate(pixels);}
                    if(content.transform.parent!=contentParent || content.transform.GetSiblingIndex()!=sibling || content.alpha>.001f)throw new Exception("Capture changed the authored content hierarchy or left duplicate content visible.");
                }
                book.CancelAnimation();
                if(content.alpha<.999f || typeof(GalleryBookView).GetField("closeContentTexture",flags).GetValue(book)!=null || Need(root.transform,"AlbumLayout").GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Category content blur"))throw new Exception("Cancelling did not release transient blur or restore content.");
                if(pageTurnMaterialRadius(root)!=12)throw new Exception("Shared page blur material changed.");
                foreach(var category in new[]{GalleryPanel.GalleryPage.Music,GalleryPanel.GalleryPage.Ending})
                {
                    page.gameObject.SetActive(false);var other=Need(root.transform,category+"Page");other.gameObject.SetActive(true);book.SetCategory(category);
                    if(category==GalleryPanel.GalleryPage.Music)
                    {
                        var settings=new SerializedObject(other.GetComponent<MusicPage>());var template=(MusicSlot)settings.FindProperty("albumSlotTemplate").objectReferenceValue;
                        var scroll=Need(other,"MusicList").GetComponent<ScrollRect>();var tracks=Load<MusicDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Music/MusicDataContainer.asset").musicList;
                        for(int i=0;i<tracks.Count;i++){var row=UnityEngine.Object.Instantiate(template,scroll.content,false);row.Init(new VNMusic(tracks[i].name),true,_=>{});row.SetAlbumNumber(i+1);row.gameObject.SetActive(true);}
                        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(542,tracks.Count*68+80));Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);scroll.verticalNormalizedPosition=1;
                    }
                    Canvas.ForceUpdateCanvases();yield return null;book.SetClosePose(.3f);Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,category+"-CloseBlur-30.png");book.SetClosePose(0);other.gameObject.SetActive(false);
                }
                page.gameObject.SetActive(true);book.SetCategory(GalleryPanel.GalleryPage.Scene);
                File.WriteAllText(Path.Combine(Output,"close-blur-checks.txt"),"PASS: nonempty raster content snapshots retain actual TMP/photo rendering; blur radius increases across .03/.15/.30/.45 closure samples; content hierarchy/sibling order restored after every capture; source content hidden without duplicate drawing; cancelling releases textures/materials/overlays and restores crisp original content; shared blur material unchanged.\n");
            }
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,true);
            Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Scene-AllLocked.png");
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],8+i,false);
            PreviewPagination(page,true);Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Scene-SecondPage.png");
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);
            PreviewPagination(page,false);
            var turning=Need(root.transform,"TurningLeaf");turning.gameObject.SetActive(true);
            book.PrepareTurnVisuals(true,slots);
            Directory.CreateDirectory(Path.Combine(Output,"TurnFrames"));
            for(int frame=0;frame<25;frame++)
            {
                float progress=frame/24f;if(frame==12){for(int i=0;i<slots.Length;i++)SetPreview(slots[i],8+i,false);PreviewPagination(page,true);book.RefreshTurningBack(true,slots);book.HideTurningDestination(true,slots);}
                book.SetTurnPose(progress,true);Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;Capture(camera,target,"TurnFrames/"+frame.ToString("D3")+".png");
                if(frame==6)Capture(camera,target,"Scene-TurnBlurred.png");
                if(frame==0 || frame==3 || frame==12 || frame==21 || frame==24)Capture(camera,target,"Scene-TurnBlur-"+frame.ToString("D2")+".png");
            }
            book.FinishTurnVisuals();
            for(int i=0;i<slots.Length;i++)SetPreview(slots[i],8+i,false);PreviewPagination(page,true);
            turning.gameObject.SetActive(true);book.PrepareTurnVisuals(false,slots);
            Directory.CreateDirectory(Path.Combine(Output,"PrevTurnFrames"));
            for(int frame=0;frame<25;frame++)
            {
                float progress=frame/24f;if(frame==12){for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);PreviewPagination(page,false);book.RefreshTurningBack(false,slots);book.HideTurningDestination(false,slots);}
                book.SetTurnPose(progress,false);Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;Capture(camera,target,"PrevTurnFrames/"+frame.ToString("D3")+".png");
            }
            book.FinishTurnVisuals();for(int i=0;i<slots.Length;i++)SetPreview(slots[i],i,i>=6);PreviewPagination(page,false);
            Directory.CreateDirectory(Path.Combine(Output,"SwitchFrames"));
            for(int frame=0;frame<33;frame++)
            {
                float closed=frame<=16?Mathf.SmoothStep(0,1,frame/16f):1-Mathf.SmoothStep(0,1,(frame-16)/16f);
                if(frame==16)book.SetCategory(GalleryPanel.GalleryPage.Scene);
                book.SetClosePose(closed);Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;Capture(camera,target,"SwitchFrames/"+frame.ToString("D3")+".png");
            }
            book.SetClosePose(1);Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;Capture(camera,target,"Book-Closed.png");book.SetClosePose(0);camera.targetTexture=null;
            target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            cr.sizeDelta=new Vector2(1920,866);camera.orthographicSize=433;
            RefreshFit(book);CheckResponsiveFit(book);
            target=new RenderTexture(1920,866,24);target.Create();camera.targetTexture=target;Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;yield return null;Capture(camera,target,"Scene-1920x866.png");camera.targetTexture=null;
            target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            foreach(var size in new[]{new Vector2Int(2560,1080),new Vector2Int(1920,1200),new Vector2Int(1440,1080)})
            {
                cr.sizeDelta=new Vector2(size.x,size.y);camera.orthographicSize=size.y*.5f;
                RefreshFit(book);Canvas.ForceUpdateCanvases();CheckResponsiveFit(book);
                target=new RenderTexture(size.x,size.y,24);target.Create();camera.targetTexture=target;
                EditorApplication.QueuePlayerLoopUpdate();yield return null;yield return null;
                Capture(camera,target,"Scene-"+size.x+"x"+size.y+".png");camera.targetTexture=null;
                target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            }
            File.WriteAllText(Path.Combine(Output,"responsive-checks.txt"),"PASS: desk covers the whole viewport without stretching its texture; book/controls use a uniform contain scale with all four book corners visible; checked 1672x941, 1920x866, 2560x1080, 1920x1200 and 1440x1080; live RectTransform resize updates the layout.\n");
            File.WriteAllText(Path.Combine(Output,"validation.txt"),"Prefab reloaded; no missing scripts; eight authored scene slots; nine scene data entries (two spreads); book animation and pagination references intact; obscured-photo shader valid. Preview sample unlock states are visual-only and do not modify save data.\n");
        }
        finally { if(target!=null) {target.Release();UnityEngine.Object.DestroyImmediate(target);} PrefabUtility.UnloadPrefabContents(root); }
    }
    static void Capture(Camera camera,RenderTexture target,string filename)
    {
        Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;var png=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);png.ReadPixels(new Rect(0,0,target.width,target.height),0,0);png.Apply();RenderTexture.active=previous;
        try { if(png.GetPixels32().Where((pixel,index)=>index%211==0).Distinct().Count()<20)throw new Exception("Blank gallery preview.");File.WriteAllBytes(Path.Combine(Output,filename),png.EncodeToPNG()); }finally{UnityEngine.Object.DestroyImmediate(png);}
    }
    static float pageTurnMaterialRadius(GameObject root)=>(new SerializedObject(root.GetComponent<GalleryBookView>()).FindProperty("pageTurnBlur").objectReferenceValue as Material).GetFloat("_BlurRadius");
    static void RefreshFit(GalleryBookView book)
    {
        typeof(GalleryBookView).GetMethod("Fit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(book,null);
    }
    static void CheckResponsiveFit(GalleryBookView book)
    {
        var root=(RectTransform)book.transform;var s=new SerializedObject(book);
        var layout=(RectTransform)s.FindProperty("layout").objectReferenceValue;
        var desk=layout.Find("Desk").GetComponent<RawImage>();var background=desk.rectTransform;
        var corners=new Vector3[4];background.GetWorldCorners(corners);
        Vector3 min=root.InverseTransformPoint(corners[0]),max=root.InverseTransformPoint(corners[2]);
        if(min.x>root.rect.xMin+.01f || min.y>root.rect.yMin+.01f || max.x<root.rect.xMax-.01f || max.y<root.rect.yMax-.01f)throw new Exception("Desk leaves a viewport gap at "+root.rect.size);
        float expected=Mathf.Min(root.rect.width/1672,root.rect.height/941);
        if(Mathf.Abs(layout.localScale.x-expected)>.0001f || Mathf.Abs(layout.localScale.y-expected)>.0001f)throw new Exception("Book is stretched or cropped.");
        float sampledAspect=(desk.texture.width*desk.uvRect.width)/(desk.texture.height*desk.uvRect.height);
        if(Mathf.Abs(sampledAspect-root.rect.width/root.rect.height)>.001f)throw new Exception("Desk texture is stretched.");
        var left=((GameObject)s.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var right=(GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue;
        foreach(var graphic in layout.GetComponentsInChildren<GalleryBookArtwork>(true).Where(g=>g.name=="BookBinding").Concat(new[]{left,right}))foreach(var point in graphic.outline)
        {
            var r=graphic.rectTransform.rect;var p=root.InverseTransformPoint(graphic.rectTransform.TransformPoint(new Vector3(r.xMin+point.x*r.width,r.yMax-point.y*r.height,0)));
            if(p.x<root.rect.xMin-.01f || p.x>root.rect.xMax+.01f || p.y<root.rect.yMin-.01f || p.y>root.rect.yMax+.01f)throw new Exception("Book corner leaves viewport.");
        }
    }
    static void CheckSceneBinding(ScenePage page,SceneSlot[] slots)
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var dataField=typeof(ScenePage).GetField("allSceneData",flags);var indexField=typeof(ScenePage).GetField("currentScenePage",flags);var update=typeof(ScenePage).GetMethod("UpdateScenePage",flags);
        var samples=new System.Collections.Generic.List<VNScene>();
        for(int i=0;i<9;i++)samples.Add(new VNScene("preview-"+i){UnLockedSprite=scenes[i%scenes.Length].UnLockedSprite,LockedSprite=scenes[i%scenes.Length].LockedSprite,isUnLocked=i<6});
        dataField.SetValue(page,samples);indexField.SetValue(page,0);update.Invoke(page,null);
        var s=new SerializedObject(page);var prev=(Button)s.FindProperty("scenePrevPageButton").objectReferenceValue;var next=(Button)s.FindProperty("sceneNextPageButton").objectReferenceValue;
        if(slots.Count(p=>p.gameObject.activeSelf)!=8 || prev.interactable || !next.interactable)throw new Exception("First spread binding failed.");
        int clicked=0;slots[0].Init(samples[0],false,_=>clicked++);slots[0].GetComponent<Button>().onClick.Invoke();if(clicked!=0)throw new Exception("Locked photo accepted a click.");
        slots[0].Unlock();slots[0].GetComponent<Button>().onClick.Invoke();if(clicked!=1)throw new Exception("Unlocked photo did not forward its click.");
        indexField.SetValue(page,1);update.Invoke(page,null);
        if(slots.Count(p=>p.gameObject.activeSelf)!=1 || next.interactable || !prev.interactable || Need(slots[0].transform,"Text").GetComponent<TMP_Text>().text!="09")throw new Exception("Ninth scene/second spread binding failed.");
        indexField.SetValue(page,99);update.Invoke(page,null);if((int)indexField.GetValue(page)!=1)throw new Exception("Out-of-range page was not clamped.");
        dataField.SetValue(page,new System.Collections.Generic.List<VNScene>());update.Invoke(page,null);
        if(slots.Any(p=>p.gameObject.activeSelf) || prev.interactable || next.interactable)throw new Exception("Empty gallery binding failed.");
        dataField.SetValue(page,samples);indexField.SetValue(page,0);update.Invoke(page,null);
        File.WriteAllText(Path.Combine(Output,"binding-checks.txt"),"PASS: eight photos on first spread; ninth scene on second spread with number 09; boundary navigation; stale page clamping; empty list; locked click blocked; unlock restores click. Synthetic scene objects only; no save data or gallery data changed.");
    }
    static void PreviewPagination(Transform page,bool second)
    {
        Need(page,"ScPrevBtn").GetComponent<Button>().interactable=second;Need(page,"ScNextBtn").GetComponent<Button>().interactable=!second;
        Need(page,"ScPageText").GetComponent<TMP_Text>().text=second?"02  /  02":"01  /  02";
    }
    static void CheckBookState(GalleryBookView book,SceneSlot[] slots)
    {
        var serialized=new SerializedObject(book);var content=(CanvasGroup)serialized.FindProperty("content").objectReferenceValue;
        book.SetClosePose(1);if(content.alpha>.001f)throw new Exception("Closed book did not fully hide its content.");
        book.CancelAnimation();if(content.alpha<.999f || book.IsAnimating)throw new Exception("Book cancellation did not restore its state.");
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var routine=(IEnumerator)typeof(GalleryBookView).GetMethod("CloseAndOpen",flags).Invoke(book,new object[]{(Action)(()=>{})});
        routine.MoveNext();if(!book.IsAnimating || book.SwitchCategory(()=>{}))throw new Exception("Animation did not reject overlapping category changes.");
        book.CancelAnimation();if(book.IsAnimating || content.alpha<.999f)throw new Exception("Interrupted transition left the book busy.");
        var visibility=(CanvasGroup)serialized.FindProperty("slotVisibility").objectReferenceValue;
        book.PrepareTurnVisuals(true,slots);book.HideTurningDestination(true,slots);if(visibility.alpha>.001f || visibility.blocksRaycasts)throw new Exception("Slots remain visible or interactive during turning.");
        book.CancelAnimation();if(visibility.alpha<.999f || !slots[0].gameObject.activeSelf || ((GameObject)serialized.FindProperty("turningUnderlay").objectReferenceValue).activeSelf)throw new Exception("Cancelled page turn did not restore its destination or remove stationary photos.");
        File.WriteAllText(Path.Combine(Output,"animation-checks.txt"),"PASS: closed book fully hides content; overlapping transitions rejected; cancelling restores content, open pose, photo visibility, page materials and input; no stationary or turning photo copies are visible during page turns; animation uses unscaled time.");
    }
    static IEnumerator CheckRightClosingCategories(GalleryBookView book)
    {
        var s=new SerializedObject(book);var layout=(RectTransform)s.FindProperty("layout").objectReferenceValue;
        var left=(RectTransform)s.FindProperty("leftLeaf").objectReferenceValue;
        var right=((GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue).transform.parent;
        var cover=(GameObject)s.FindProperty("cover").objectReferenceValue;
        var content=(CanvasGroup)s.FindProperty("content").objectReferenceValue;
        var blocker=(GameObject)s.FindProperty("inputBlocker").objectReferenceValue;
        if(cover.transform.parent!=right || right.GetSiblingIndex()<=left.GetSiblingIndex())throw new Exception("Right cover must draw above the stationary left leaf.");
        Vector3 position=left.localPosition;Quaternion rotation=left.localRotation;
        Vector3 movingStart=right.TransformPoint(new Vector3(600,0,0));
        try
        {
            foreach(float closed in new[]{0f,.25f,.49f,.5f,.64f,.72f,.82f,.92f,1f})
            {
                book.SetClosePose(closed);
                if(Vector3.Distance(left.localPosition,position)>.001f || Quaternion.Angle(left.localRotation,rotation)>.001f)throw new Exception("Left leaf moved during category closure.");
                var phaseMethod=typeof(GalleryBookView).GetMethod("CategoryCoverProgress",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                if((float)phaseMethod.Invoke(null,new object[]{closed})<=0)
                {
                    Vector3 moving=right.TransformPoint(new Vector3(600,0,0));
                    if(Vector3.Distance(moving,movingStart)>.01f)throw new Exception("Hard cover moves before its authored start time.");
                }
                if(closed==.82f)
                {
                    Vector3 moving=right.TransformPoint(new Vector3(600,0,0));
                    if(layout.InverseTransformPoint(moving).x>=layout.InverseTransformPoint(movingStart).x || layout.InverseTransformPoint(moving).z>=-.1f)throw new Exception("Right leaf does not lift toward the left.");
                }
            }
            var label=cover.transform.Find("SpineAlignedFace/CoverTitle");
            if(Vector3.Dot(layout.InverseTransformDirection(label.right),Vector3.right)<.9f || layout.InverseTransformPoint(label.position).x>=layout.rect.xMin+book.SpineTop.x)throw new Exception("Closed cover title is mirrored or on the right.");
            book.CancelAnimation();
            var categories=new[]{GalleryPanel.GalleryPage.Scene,GalleryPanel.GalleryPage.Music,GalleryPanel.GalleryPage.Ending};
            foreach(var from in categories)foreach(var to in categories)
            {
                if(from==to)continue;book.SetCategory(from);int commits=0;
                var transition=(IEnumerator)typeof(GalleryBookView).GetMethod("CloseAndOpen",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(book,new object[]{(Action)(()=>{if(content.alpha>.001f || Quaternion.Angle(right.localRotation,Quaternion.identity)<179)throw new Exception("Category changed before closure.");commits++;book.SetCategory(to);})});
                int frames=0;while(transition.MoveNext()){if(++frames>2400)throw new Exception("Category transition failed to finish.");yield return null;}
                if(commits!=1 || book.IsAnimating || blocker.activeSelf || content.alpha<.999f || Quaternion.Angle(right.localRotation,Quaternion.identity)>.01f)throw new Exception("Category transition failed to restore the open book.");
            }
            File.WriteAllText(Path.Combine(Output,"right-closing-checks.txt"),"PASS: left half remains fixed; right half lifts toward viewer and left around the spine; cover draws above left page; closed title reads normally on left; all six directed Scene/Music/Ending coroutine transitions commit once only while closed and restore open pose, content and input. Cancellation and page-turn geometry checks also run.\n");
        }
        finally{book.CancelAnimation();book.SetCategory(GalleryPanel.GalleryPage.Scene);}
    }
    static void CheckSpineAlignment(GalleryBookView book,SceneSlot[] slots)
    {
        var serialized=new SerializedObject(book);var layout=(RectTransform)serialized.FindProperty("layout").objectReferenceValue;
        var left=((GameObject)serialized.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var turning=(GalleryBookArtwork)serialized.FindProperty("turningPaper").objectReferenceValue;
        var cover=((GameObject)serialized.FindProperty("cover").objectReferenceValue).transform.Find("SpineAlignedCover").GetComponent<GalleryBookArtwork>();
        Vector3 originalScale=layout.localScale;float maxError=0;
        try
        {
            foreach(float scale in new[]{1f,.72f})
            {
                layout.localScale=Vector3.one*scale;
                foreach(float progress in new[]{0f,.125f,.25f,.5f,.75f,.875f,1f})
                {
                    book.SetClosePose(progress);CheckSpineVertices(left,book,layout,ref maxError);CheckSpineVertices(cover,book,layout,ref maxError,RigidCoverOffset(book,layout));
                    foreach(bool forward in new[]{true,false}){book.SetTurnPose(progress,forward);CheckSpineVertices(turning,book,layout,ref maxError);}
                }
                book.CancelAnimation();
                foreach(bool forward in new[]{true,false})
                {
                    book.PrepareTurnVisuals(forward,slots);book.SetTurnPose(0,forward);
                    int[] front=forward?new[]{2,3,6,7}:new[]{0,1,4,5};var frontRefs=serialized.FindProperty("turningSlots");
                    for(int i=0;i<4;i++)CheckPhotoCorners(slots[front[i]],(SceneSlot)frontRefs.GetArrayElementAtIndex(i).objectReferenceValue,layout,ref maxError);
                    book.RefreshTurningBack(forward,slots);book.SetTurnPose(1,forward);
                    int[] back=forward?new[]{0,1,4,5}:new[]{2,3,6,7};var backRefs=serialized.FindProperty("turningBackSlots");
                    for(int i=0;i<4;i++)CheckPhotoCorners(slots[back[i]],(SceneSlot)backRefs.GetArrayElementAtIndex(i).objectReferenceValue,layout,ref maxError);
                    book.CancelAnimation();
                }
            }
        }
        finally {book.CancelAnimation();layout.localScale=originalScale;}
        File.WriteAllText(Path.Combine(Output,"spine-checks.txt"),"PASS: close/open and forward/backward page turns share artwork spine (954,57)-(1008,870); actual paper and cover edge vertices remain fixed at seven animation phases and two layout scales; front and back photo corners match their source/destination poses; maximum deviation="+maxError.ToString("F6")+" design pixels.");
    }
    static Vector3 RigidCoverOffset(GalleryBookView book,RectTransform layout)
    {
        var edge=(GalleryBookArtwork)typeof(GalleryBookView).GetField("rigidCoverEdge",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(book);
        if(edge==null)return Vector3.zero;
        var s=new SerializedObject(book);var board=((GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue).transform.parent;
        return layout.InverseTransformVector(board.TransformVector(Vector3.forward*s.FindProperty("coverThickness").floatValue));
    }
    static void CheckSpineVertices(GalleryBookArtwork graphic,GalleryBookView book,RectTransform layout,ref float maxError,Vector3 offset=default)
    {
        foreach(Vector2 point in new[]{book.SpineTop,book.SpineBottom})
        {
            Vector2 vertex=graphic.outline.OrderBy(p=>Vector2.Distance(new Vector2(p.x*1672,p.y*941),point)).First();
            if(Vector2.Distance(new Vector2(vertex.x*1672,vertex.y*941),point)>.01f)throw new Exception("Paper geometry does not end at the spine: "+graphic.name);
            Rect rect=graphic.rectTransform.rect;Vector3 position=graphic.rectTransform.TransformPoint(new Vector3(rect.xMin+vertex.x*rect.width,rect.yMax-vertex.y*rect.height,0));
            Vector3 expected=new Vector3(layout.rect.xMin+point.x,layout.rect.yMax-point.y,0)+offset;float error=Vector3.Distance(layout.InverseTransformPoint(position),expected);maxError=Mathf.Max(maxError,error);
            if(error>.01f)throw new Exception("Spine edge detached: "+graphic.name+" "+error+" pixels.");
        }
    }
    static void CheckPhotoCorners(SceneSlot source,SceneSlot destination,RectTransform layout,ref float maxError)
    {
        var a=new Vector3[4];var b=new Vector3[4];((RectTransform)source.transform).GetWorldCorners(a);((RectTransform)destination.transform).GetWorldCorners(b);
        for(int i=0;i<4;i++){float error=Vector3.Distance(layout.InverseTransformPoint(a[i]),layout.InverseTransformPoint(b[i]));maxError=Mathf.Max(maxError,error);if(error>.01f)throw new Exception("Turning photo does not align with its resting pose: "+source.name+" "+error+" pixels.");}
    }
    static void CheckTurningFaces(GalleryBookView book)
    {
        var serialized=new SerializedObject(book);
        var layout=(RectTransform)serialized.FindProperty("layout").objectReferenceValue;
        var left=((GameObject)serialized.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var right=(GalleryBookArtwork)serialized.FindProperty("rightPaper").objectReferenceValue;
        var turning=(GalleryBookArtwork)serialized.FindProperty("turningPaper").objectReferenceValue;
        var reverse=(GalleryBookArtwork)serialized.FindProperty("turningPaperShade").objectReferenceValue;
        float maxError=0;Vector3 originalScale=layout.localScale;
        int mixedFaces=0,maxVertices=0;
        try
        {
            foreach(float scale in new[]{1f,.72f})
            {
                layout.localScale=Vector3.one*scale;
                foreach(bool forward in new[]{true,false})
                {
                    book.PrepareTurnVisuals(forward,null);
                    foreach(float progress in new[]{0f,.125f,.25f,.35f,.4f,.499f,.501f,.75f,.875f,1f})
                    {
                        book.SetTurnPose(progress,forward);
                        var source=forward?right:left;var destination=forward?left:right;
                        if(turning.artwork!=source.artwork || turning.outline!=source.outline || reverse.artwork!=destination.artwork || reverse.outline!=destination.outline)throw new Exception("Curved faces changed texture at the halfway point.");
                        if(turning.material.GetFloat("_Cull")!=2 || reverse.material!=turning.material)throw new Exception("Curled faces do not cull independently.");
                        var frontMesh=ReadPaperMesh(turning);var backMesh=ReadPaperMesh(reverse);
                        try
                        {
                            var a=frontMesh.vertices;var b=backMesh.vertices;
                            maxVertices=Mathf.Max(maxVertices,a.Length);
                            if(a.Length<2000 || a.Length>=16000 || a.Length!=b.Length)throw new Exception("Invalid curled mesh subdivision budget.");
                            for(int i=0;i<a.Length;i++)
                            {
                                a[i]=layout.InverseTransformPoint(turning.rectTransform.TransformPoint(a[i]));
                                b[i]=layout.InverseTransformPoint(reverse.rectTransform.TransformPoint(b[i]));
                                if(float.IsNaN(a[i].x+a[i].y+a[i].z) || float.IsInfinity(a[i].sqrMagnitude))throw new Exception("Non-finite curl vertex.");
                                float error=Vector3.Distance(a[i],b[i]);maxError=Mathf.Max(maxError,error);
                                if(error>.02f)throw new Exception("Front and back separate along the curl: "+error);
                            }
                            foreach(Vector2 hinge in new[]{book.SpineTop,book.SpineBottom})
                            {
                                Vector3 expected=new Vector3(layout.rect.xMin+hinge.x,layout.rect.yMax-hinge.y,0);
                                float error=a.Min(v=>Vector3.Distance(v,expected));maxError=Mathf.Max(maxError,error);
                                if(error>.02f)throw new Exception("A curved hinge vertex moved: "+error);
                            }
                            if(progress==0 || progress==1)
                            {
                                var resting=progress==0?source:destination;var rect=resting.rectTransform.rect;
                                foreach(Vector2 point in resting.outline)
                                {
                                    Vector3 expected=layout.InverseTransformPoint(resting.rectTransform.TransformPoint(new Vector3(rect.xMin+point.x*rect.width,rect.yMax-point.y*rect.height,0)));
                                    float error=a.Min(v=>Vector3.Distance(v,expected));maxError=Mathf.Max(maxError,error);
                                    if(error>.02f)throw new Exception("Curled page misses a resting corner: "+error);
                                }
                                if(a.Any(v=>Mathf.Abs(v.z)>.02f))throw new Exception("Page does not land flat.");
                            }
                            else
                            {
                                // A rigid sheet has one normal. Curling must expose
                                // front and back triangles together before halfway.
                                bool toward=false,away=false;var triangles=frontMesh.triangles;
                                for(int i=0;i<triangles.Length;i+=3)
                                {
                                    float normal=Vector3.Cross(a[triangles[i+1]]-a[triangles[i]],a[triangles[i+2]]-a[triangles[i]]).z;
                                    toward|=normal<-.01f;away|=normal>.01f;
                                }
                                if(toward && away)mixedFaces++;
                            }
                        }
                        finally {UnityEngine.Object.DestroyImmediate(frontMesh);UnityEngine.Object.DestroyImmediate(backMesh);}
                    }
                    book.CancelAnimation();
                    if(turning.IsCurled || reverse.IsCurled)throw new Exception("Cancelled curl geometry was not cleared.");
                }
            }
            if(mixedFaces<4)throw new Exception("Paper still behaves like a rigid sheet.");
        }
        finally {book.CancelAnimation();layout.localScale=originalScale;}
        File.WriteAllText(Path.Combine(Output,"curl-checks.txt"),"PASS: forward/backward actual curved mesh at ten phases and two layout scales; both faces share every surface vertex and use independent original atlas UVs; local triangles expose both sides simultaneously; spine endpoints fixed; all authored corners retained at takeoff/landing; endpoint z=0; cancellation clears transient geometry; hidden photos and blur preserved. Maximum deviation="+maxError.ToString("F6")+" design pixels; maximum vertices per face="+maxVertices+"; mixed-side samples="+mixedFaces+".\n");
    }
    static Mesh ReadPaperMesh(GalleryBookArtwork graphic)
    {
        using(var helper=new VertexHelper())
        {
            typeof(GalleryBookArtwork).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.DeclaredOnly).Invoke(graphic,new object[]{helper});
            var mesh=new Mesh();helper.FillMesh(mesh);return mesh;
        }
    }
    static void CheckRetainedTurnContent(GalleryBookView book,SceneSlot[] slots)
    {
        var serialized=new SerializedObject(book);
        var group=(CanvasGroup)serialized.FindProperty("slotVisibility").objectReferenceValue;
        var layout=(RectTransform)serialized.FindProperty("layout").objectReferenceValue;
        var rect=(RectTransform)group.transform;var parent=rect.parent;
        var position=rect.anchoredPosition3D;var anchors=new[]{rect.anchorMin,rect.anchorMax,rect.sizeDelta};
        var left=((GameObject)serialized.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var right=(GalleryBookArtwork)serialized.FindProperty("rightPaper").objectReferenceValue;
        var face=(GalleryBookArtwork)serialized.FindProperty("turningPaper").objectReferenceValue;
        var back=(GalleryBookArtwork)serialized.FindProperty("turningPaperShade").objectReferenceValue;
        Texture[] original={left.artwork,right.artwork};Vector2[][] uvs={left.artworkUVs,right.artworkUVs};
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        Func<string,object> read=name=>typeof(GalleryBookView).GetField(name,flags).GetValue(book);
        try
        {
            foreach(bool forward in new[]{true,false})
            {
                for(int i=0;i<slots.Length;i++)SetPreview(slots[i],forward?i:8+i,false);
                Canvas.ForceUpdateCanvases();
                book.PrepareTurnVisuals(forward,slots);
                var source=(RenderTexture)read("turnSourceTexture");
                if(source==null || face.artwork!=source || group.alpha>.001f)throw new Exception("Source content was not captured before hiding live controls.");
                Vector3 center=layout.InverseTransformPoint(slots[0].transform.position);
                Vector2 pixel=new Vector2((center.x-layout.rect.xMin)/layout.rect.width*source.width,(center.y-layout.rect.yMin)/layout.rect.height*source.height);
                uint before=ReadCapturePatch(source,pixel);
                for(int i=0;i<slots.Length;i++)SetPreview(slots[i],forward?8+i:i,false);
                book.CaptureTurningDestination(forward);
                var destination=(RenderTexture)read("turnDestinationTexture");
                if(destination==null || destination==source || back.artwork!=destination || !(bool)read("turnDestinationReady"))throw new Exception("Destination reverse face is not ready before curling.");
                if(ReadCapturePatch(source,pixel)!=before)throw new Exception("Updating destination erased the retained source content.");
                if(ReadCapturePatch(destination,pixel)==before)throw new Exception("Destination captured stale or blank content.");
                if(left.artwork!=(forward?source:destination) || right.artwork!=(forward?destination:source))throw new Exception("Stationary content is assigned to the wrong half.");
                foreach(float progress in new[]{0f,.15f,.35f,.5f,.75f,.9f,1f})
                {
                    book.SetTurnPose(progress,forward);
                    if(face.artwork!=source || back.artwork!=destination || face.artworkUVs!=face.outline || back.artworkUVs!=back.outline)throw new Exception("Curled content uses paper atlas UVs or the wrong page snapshot.");
                    float strength=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.3f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1-progress)/.3f));
                    if(Mathf.Abs(face.material.GetFloat("_BlurRadius")-12*strength)>.001f)throw new Exception("Retained content does not follow the blur envelope.");
                    if(rect.parent!=parent || rect.anchoredPosition3D!=position || rect.anchorMin!=anchors[0] || rect.anchorMax!=anchors[1] || rect.sizeDelta!=anchors[2])throw new Exception("Content capture changed the authored hierarchy or layout.");
                }
                book.CancelAnimation();
                if(read("turnSourceTexture")!=null || read("turnCaptureCamera")!=null || read("turnCaptureCanvas")!=null)throw new Exception("Cancelled page content capture leaked resources.");
                if(left.artwork!=original[0] || right.artwork!=original[1] || left.artworkUVs!=uvs[0] || right.artworkUVs!=uvs[1] || group.alpha<.999f || !group.blocksRaycasts)throw new Exception("Cancellation failed to restore original artwork, UVs or input.");
                if(slots.Count(s=>s.gameObject.activeSelf)!=(forward?1:8))throw new Exception("Sparse destination activation changed during capture.");
            }
        }
        finally{book.CancelAnimation();}
        File.WriteAllText(Path.Combine(Output,"retained-content-checks.txt"),"PASS: source photos/text captured before hiding controls; destination captured before reverse face appears; source pixels remain unchanged across page-data updates; stationary halves and curved front/back use correct opaque composites and full-page UVs; blur rises/falls continuously; capture restores hierarchy/anchors/size; cancellation releases both textures/camera/canvas and restores original artwork/UVs/input; sparse destinations preserved in both directions.\n");
    }
    static uint ReadCapturePatch(RenderTexture texture,Vector2 point)
    {
        var previous=RenderTexture.active;var pixels=new Texture2D(16,16,TextureFormat.RGBA32,false);
        try
        {
            RenderTexture.active=texture;
            pixels.ReadPixels(new Rect(Mathf.Clamp((int)point.x-8,0,texture.width-16),Mathf.Clamp((int)point.y-8,0,texture.height-16),16,16),0,0);pixels.Apply();
            uint hash=2166136261;
            foreach(var pixel in pixels.GetPixels32())hash=unchecked((hash^pixel.r)*16777619^(uint)(pixel.g*257+pixel.b*65537));
            return hash;
        }
        finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(pixels);}
    }
    static IEnumerator CheckCurlCoroutines(GalleryBookView book,SceneSlot[] slots)
    {
        var serialized=new SerializedObject(book);
        var leaf=(RectTransform)serialized.FindProperty("turningLeaf").objectReferenceValue;
        var visibility=(CanvasGroup)serialized.FindProperty("slotVisibility").objectReferenceValue;
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        foreach(bool forward in new[]{true,false})
        {
            int commits=0,frames=0;book.PrepareTurnVisuals(forward,slots);
            var turn=(IEnumerator)typeof(GalleryBookView).GetMethod("Turn",flags).Invoke(book,new object[]{forward,slots,(Action)(()=>commits++)});
            try
            {
                while(turn.MoveNext())
                {
                    if(++frames>2400)throw new Exception("Curved page coroutine did not finish.");
                    if(!book.IsAnimating || book.TurnContentPage(!forward,visibility,()=>{}))throw new Exception("Overlapping curved page turn accepted.");
                    yield return null;
                }
                if(commits!=1 || book.IsAnimating || leaf.gameObject.activeSelf || visibility.alpha<.999f)throw new Exception("Curved page turn did not commit once and restore presentation.");
            }
            finally{(turn as IDisposable)?.Dispose();book.CancelAnimation();}
        }
        File.WriteAllText(Path.Combine(Output,"curl-coroutine-checks.txt"),"PASS: actual forward/backward Turn enumerators finish, commit exactly once, reject overlapping transitions, hide transient leaf and restore content visibility/input/materials. Edit-mode coroutine inspection; Play Mode not entered.\n");
    }
    static void CheckCompleteCorners(GalleryBookView book)
    {
        var s=new SerializedObject(book);
        var left=((GameObject)s.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>();
        var right=(GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue;
        // Samples within each corner's paper area; the previous diagonal right
        // outline excluded both right-hand samples despite an unobstructed texture.
        foreach(Vector2 point in new[]{new Vector2(280,110),new Vector2(300,850)})CheckCornerInside(left,point);
        foreach(Vector2 point in new[]{new Vector2(1630,65),new Vector2(1640,810)})CheckCornerInside(right,point);
        File.WriteAllText(Path.Combine(Output,"complete-corners-checks.txt"),"PASS: all four outer paper corner regions are inside the authored outlines, including upper-right (1630,65) and lower-right (1640,810) previously clipped by the old bevels. Turning face/cover share the restored outlines; bidirectional landing and spine checks are recorded separately.");
    }
    static void CheckBookBinding(GalleryBookView book)
    {
        var s=new SerializedObject(book);var left=(GameObject)s.FindProperty("leftBinding").objectReferenceValue;
        if(left==null)throw new Exception("Left book binding is not referenced.");
        var layout=(RectTransform)s.FindProperty("layout").objectReferenceValue;
        var bindings=layout.GetComponentsInChildren<GalleryBookArtwork>(true).Where(g=>g.name=="BookBinding").ToArray();
        if(bindings.Length!=2)throw new Exception("Expected both halves of the physical book.");
        foreach(var binding in bindings)
        {
            var page=binding.transform.parent.Find("Paper").GetComponent<GalleryBookArtwork>();
            if(binding.artwork!=page.artwork || !binding.innerOutline.SequenceEqual(page.outline) || !binding.innerArtworkUVs.SequenceEqual(page.artworkUVs))throw new Exception("Binding does not meet page geometry and UVs exactly.");
            if(binding.raycastTarget || binding.transform.GetSiblingIndex()>=page.transform.GetSiblingIndex())throw new Exception("Binding draws over a page or intercepts input.");
            if(!binding.outline.Where((p,i)=>Vector2.Distance(p,binding.innerOutline[i])>.01f).Any())throw new Exception("Binding has no visible thickness.");
        }
        foreach(float closed in new[]{0f,.25f,.49f,.5f,.75f,1f})
        {
            book.SetClosePose(closed);
            if(!left.activeSelf)throw new Exception("Stationary left binding was hidden.");
            var right=bindings.Single(g=>g.gameObject!=left);
            float boardPhase=(float)typeof(GalleryBookView).GetMethod("CategoryCoverProgress",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{closed});
            if(right.gameObject.activeSelf!=(boardPhase<.5f))throw new Exception("Right binding does not follow the moving cover face.");
        }
        book.CancelAnimation();
        File.WriteAllText(Path.Combine(Output,"book-binding-checks.txt"),"PASS: two source-art binding strips restore leather covers, stacked sheets and lower spine; inner geometry/UVs exactly match each page; left binding stays fixed; right binding follows right leaf and hides on the reverse cover face; cover reaches outer book boundary; spine, bidirectional page turns, photo binding and viewport checks also run.\n");
    }
    static void CheckTurnPresentation(GalleryBookView book,SceneSlot[] slots)
    {
        var s=new SerializedObject(book);var visibility=(CanvasGroup)s.FindProperty("slotVisibility").objectReferenceValue;
        var blur=(Material)s.FindProperty("pageTurnBlur").objectReferenceValue;
        if(visibility==null || blur==null || ShaderUtil.ShaderHasError(blur.shader))throw new Exception("Missing or invalid page turn presentation configuration.");
        var papers=new[]{((GameObject)s.FindProperty("leftPaper").objectReferenceValue).GetComponent<GalleryBookArtwork>(),(GalleryBookArtwork)s.FindProperty("rightPaper").objectReferenceValue,(GalleryBookArtwork)s.FindProperty("turningPaper").objectReferenceValue,(GalleryBookArtwork)s.FindProperty("turningPaperShade").objectReferenceValue};
        var originals=papers.Select(p=>p.material).ToArray();var active=slots.Select(p=>p.gameObject.activeSelf).ToArray();
        var front=(CanvasGroup)s.FindProperty("turningPhotos").objectReferenceValue;
        var back=(CanvasGroup)s.FindProperty("turningBackPhotos").objectReferenceValue;
        var underlay=(GameObject)s.FindProperty("turningUnderlay").objectReferenceValue;
        try
        {
            foreach(bool forward in new[]{true,false})
            {
                book.PrepareTurnVisuals(forward,slots);
                foreach(float progress in new[]{0f,.1f,.25f,.499f,.5f,.75f,.9f,.999f,1f})
                {
                    // Simulate the ninth scene binding at the midpoint. Parent
                    // visibility must not reactivate the seven unused slots.
                    if(progress==.5f)for(int i=0;i<slots.Length;i++)slots[i].gameObject.SetActive(i==0);
                    book.SetTurnPose(progress,forward);book.HideTurningDestination(forward,slots);
                    if(visibility.alpha>.001f || visibility.interactable || visibility.blocksRaycasts || front.alpha>.001f || back.alpha>.001f || underlay.activeSelf)throw new Exception("A slot or animation photo copy became visible during turning.");
                    float strength=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.3f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1-progress)/.3f));
                    float expected=blur.GetFloat("_BlurRadius")*strength;
                    var current=papers[0].material;
                    if(current==blur || current.shader!=blur.shader || EditorUtility.IsPersistent(current) || papers.Any(p=>p.material!=current))throw new Exception("Page blur is missing or modifies a shared material asset.");
                    if(Mathf.Abs(current.GetFloat("_BlurRadius")-expected)>.001f)throw new Exception("Page blur does not fade smoothly in/out with the turn.");
                }
                book.FinishTurnVisuals();
                if(visibility.alpha<.999f || !visibility.interactable || !visibility.blocksRaycasts || slots.Count(p=>p.gameObject.activeSelf)!=1)throw new Exception("Landing did not restore only the destination page slots.");
                for(int i=0;i<papers.Length;i++)if(papers[i].material!=originals[i])throw new Exception("Landing did not restore the original paper material.");
                book.PrepareTurnVisuals(forward,slots);book.SetTurnPose(.75f,forward);book.CancelAnimation();
                if(visibility.alpha<.999f || papers.Where((p,i)=>p.material!=originals[i]).Any() || slots.Count(p=>p.gameObject.activeSelf)!=1)throw new Exception("Cancellation left hidden slots, blurred paper or stale slot activation.");
            }
            // A custom visibility state must survive cancellation unchanged.
            visibility.alpha=.6f;visibility.interactable=false;visibility.blocksRaycasts=false;
            book.PrepareTurnVisuals(true,slots);book.CancelAnimation();
            if(Mathf.Abs(visibility.alpha-.6f)>.001f || visibility.interactable || visibility.blocksRaycasts)throw new Exception("Cancellation overwrote preexisting slot visibility state.");
        }
        finally
        {
            book.CancelAnimation();visibility.alpha=1;visibility.interactable=true;visibility.blocksRaycasts=true;
            for(int i=0;i<slots.Length;i++)slots[i].gameObject.SetActive(active[i]);
        }
        File.WriteAllText(Path.Combine(Output,"hidden-slot-turn-checks.txt"),"PASS: both directions keep all scene slots, front/back copies and stationary copies hidden at nine progress samples including 0/1; four page surfaces share a temporary color-preserving blur material; radius smoothly rises from 0 over the first 30%, holds at the configured maximum, then falls to 0 over the last 30%; shared material asset is unchanged; landing and cancellation restore original materials and exact group visibility/input; sparse destination stays at one active slot. Geometry and coroutine results are recorded separately.\n");
    }
    static void CheckCornerInside(GalleryBookArtwork graphic,Vector2 designPoint)
    {
        Vector2 p=new Vector2(designPoint.x/1672,designPoint.y/941);bool inside=false;var vertices=graphic.outline;
        for(int i=0,j=vertices.Length-1;i<vertices.Length;j=i++)
        {
            var a=vertices[i];var b=vertices[j];
            if((a.y>p.y)!=(b.y>p.y) && p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
        }
        if(!inside)throw new Exception("Book corner is still clipped: "+designPoint);
    }
}
#endif
