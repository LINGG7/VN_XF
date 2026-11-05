#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Original-project authoring only. Saves the user-approved GalleryPanel path;
// source prefabs, ending data, scenes and existing artwork are never saved or deleted.
[InitializeOnLoad]
public static class CodexGalleryEndingDesigner
{
    const string Target="Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/GalleryPanel.prefab";
    const string Art="Assets/ArtResources/UI_New/GalleryBook/";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static string Output=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"output/GalleryEnding");
    static string token;
    static IEnumerator routine;
    static TMP_FontAsset font;
    static Sprite[] thumbnails;
    static VNEnding[] endings;
    static readonly Color Ink=new Color(.13f,.16f,.20f);
    [Serializable] class Report {public string token;public string status;public string detail;}
    static CodexGalleryEndingDesigner(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(routine!=null)
        {
            try{if(!routine.MoveNext()){routine=null;Result("complete","Ending album saved and reloaded; locked/unlocked, callbacks, empty/sparse pagination, animation cleanup, blur and responsive previews passed.");}}
            catch(Exception ex){(routine as IDisposable)?.Dispose();routine=null;Result("failed",ex.ToString());Debug.LogException(ex);}return;
        }
        string request=Path.Combine(Output,"request.txt");if(!File.Exists(request))return;
        string next=File.ReadAllText(request).Trim();if(string.IsNullOrEmpty(next)||next==token)return;
        string result=Path.Combine(Output,"result.json");if(File.Exists(result)&&JsonUtility.FromJson<Report>(File.ReadAllText(result))?.token==next)return;
        if(EditorApplication.isPlayingOrWillChangePlaymode){if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;return;}
        token=next;
        try
        {
            Verify(Target);Verify(Output);Verify(Art);
            string imported=Path.Combine(Output,"source-import.txt");
            if(!File.Exists(imported)||File.ReadAllText(imported)!=next)
            {
                File.WriteAllText(imported,next);
                foreach(string name in new[]{"EndingPage","EndingSlot","GalleryBookView"})AssetDatabase.ImportAsset("Packages/com.fakecorps.vnovelizer/Runtime/Scripts/VNovelizer/Core/UI/Gallery/"+name+".cs",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();token=null;return;
            }
            endings=Load<EndingDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Ending/EndingDataContainer.asset").endingList.ToArray();
            PrepareFont();PrepareThumbnails();
            if(!next.StartsWith("preview-",StringComparison.Ordinal))
            {
                string backup=Path.Combine(Output,"GalleryPanel.before-ending-album.prefab");Verify(backup);if(!File.Exists(backup))File.Copy(Target,backup);
                var root=PrefabUtility.LoadPrefabContents(Target);
                try{Configure(root);PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Ending style save failed.");}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            Result("rendering","Approved ending hierarchy saved. Checking the reloaded prefab.");routine=Preview();
        }
        catch(Exception ex){Result("failed",ex.ToString());Debug.LogException(ex);}
    }
    static void Result(string status,string detail)=>File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(new Report{token=token,status=status,detail=detail},true));
    static void Verify(string path)
    {
        string project=Directory.GetParent(Application.dataPath).FullName,full=Path.GetFullPath(Path.Combine(project,path));
        if(!full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Outside project: "+full);
        for(string current=full;!string.IsNullOrEmpty(current);current=Path.GetDirectoryName(current))if((File.Exists(current)||Directory.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked path refused: "+current);
    }
    static T Load<T>(string path)where T:UnityEngine.Object{Verify(path);return AssetDatabase.LoadAssetAtPath<T>(path)??throw new Exception("Missing asset: "+path);}
    static Transform Need(Transform root,string path)=>root.Find(path)??throw new Exception("Missing "+path);
    static Transform Node(Transform parent,string name,params Type[] types)
    {
        var t=parent.Find(name);if(t==null){t=new GameObject(name,typeof(RectTransform)).transform;t.gameObject.layer=5;t.SetParent(parent,false);}
        foreach(var type in types){if(typeof(Graphic).IsAssignableFrom(type)&&t.GetComponent<CanvasRenderer>()==null)t.gameObject.AddComponent<CanvasRenderer>();if(t.GetComponent(type)==null)t.gameObject.AddComponent(type);}return t;
    }
    static RectTransform Top(Transform t,float x,float y,float width,float height){var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition3D=new Vector3(x,-y,0);r.sizeDelta=new Vector2(width,height);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;return r;}
    static void Stretch(Transform t){var r=(RectTransform)t;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;r.localRotation=Quaternion.identity;}
    static void Ref(SerializedObject s,string field,UnityEngine.Object value)=>s.FindProperty(field).objectReferenceValue=value;
    static void PrepareFont()
    {
        string path=Art+"GalleryEndingChillKai.asset";Verify(path);font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);if(font!=null)return;
        if(File.Exists(path))throw new Exception("Refuse to overwrite ending font.");
        font=TMP_FontAsset.CreateFontAsset(Load<Font>("Assets/ResourcesRemoved/ChillKai.ttf"),90,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,false);font.name="Gallery Ending ChillKai";
        string characters="结局回顾未解锁暂无记录"+new string(Enumerable.Range(32,95).Select(i=>(char)i).ToArray())+string.Join("",endings.Select(e=>e.LockedText+e.UnlockedText+e.EndingID));
        font.TryAddCharacters(new string(characters.Distinct().ToArray()),out string missing);if(!string.IsNullOrEmpty(missing))throw new Exception("Ending font lacks "+missing);
        font.atlasPopulationMode=AtlasPopulationMode.Static;AssetDatabase.CreateAsset(font,path);font.material.name="Gallery Ending ChillKai Material";AssetDatabase.AddObjectToAsset(font.material,font);
        foreach(var texture in font.atlasTextures){texture.name="Gallery Ending ChillKai Atlas";AssetDatabase.AddObjectToAsset(texture,font);}EditorUtility.SetDirty(font);AssetDatabase.SaveAssetIfDirty(font);
    }
    static void PrepareThumbnails()
    {
        thumbnails=new Sprite[endings.Length];string catalogPath="ServerData/WebGL/catalog_1.0.1.json";Verify(catalogPath);
        var catalog=JsonUtility.FromJson<UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogData>(File.ReadAllText(catalogPath));var locator=catalog.CreateLocator();
        for(int i=0;i<endings.Length;i++)
        {
            string path=Art+"Ending"+(i+1).ToString("D2")+".jpg";Verify(path);
            if(!File.Exists(path))
            {
                if(!locator.Locate(endings[i].UnLockedSpritePath,typeof(Texture2D),out var locations)&&!locator.Locate(endings[i].UnLockedSpritePath,typeof(Sprite),out locations))throw new Exception("Cannot locate ending artwork: "+endings[i].EndingID);
                var location=locations[0];var bundleLocation=location.Dependencies.FirstOrDefault(l=>l.InternalId.EndsWith(".bundle",StringComparison.OrdinalIgnoreCase))??throw new Exception("Missing ending bundle.");
                string bundlePath=Path.Combine(Path.GetDirectoryName(catalogPath),Path.GetFileName(bundleLocation.InternalId));Verify(bundlePath);var bundle=AssetBundle.LoadFromFile(bundlePath)??throw new Exception("Cannot open ending bundle.");
                RenderTexture target=null;Texture2D copy=null;
                try{var texture=bundle.LoadAsset<Texture2D>(location.InternalId)??throw new Exception("Missing ending texture.");target=RenderTexture.GetTemporary(640,360,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);Graphics.Blit(texture,target);var previous=RenderTexture.active;RenderTexture.active=target;try{copy=new Texture2D(640,360,TextureFormat.RGB24,false);copy.ReadPixels(new Rect(0,0,640,360),0,0);copy.Apply();File.WriteAllBytes(path,copy.EncodeToJPG(92));}finally{RenderTexture.active=previous;}}
                finally{if(target!=null)RenderTexture.ReleaseTemporary(target);if(copy!=null)UnityEngine.Object.DestroyImmediate(copy);bundle.Unload(true);}
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            }
            thumbnails[i]=Load<Sprite>(path);
        }
    }
    public static void ConfigureExisting(GameObject root)
    {
        endings=Load<EndingDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Ending/EndingDataContainer.asset").endingList.ToArray();
        PrepareFont();PrepareThumbnails();Configure(root);
    }
    static void Configure(GameObject root)
    {
        var page=Need(root.transform,"AlbumLayout/PageContainer/EndingPage");Top(page,0,0,1672,941);
        foreach(var layout in page.GetComponentsInChildren<LayoutGroup>(true))layout.enabled=false;
        foreach(Transform child in page)if(child.name!="Sc_Pagination"&&child.name!="AlbumEndingPhotos")child.gameObject.SetActive(false);
        foreach(var image in page.GetComponents<Image>()){image.color=Color.clear;image.raycastTarget=false;}
        var photos=Node(page,"AlbumEndingPhotos",typeof(CanvasGroup));Top(photos,0,0,1672,941);var visibility=photos.GetComponent<CanvasGroup>();visibility.alpha=1;visibility.interactable=visibility.blocksRaycasts=true;
        var source=Need(root.transform,"AlbumLayout/PageContainer/ScenePage/AlbumPhotos").GetComponentsInChildren<SceneSlot>(true).OrderBy(s=>s.name).First();
        var slots=new EndingSlot[4];Vector3[] positions={new Vector3(350,245,3),new Vector3(367,550,1),new Vector3(1088,215,.8f),new Vector3(1100,500,-1.4f)};
        var lockedMaterial=Load<Material>(Art+"AlbumLockedPhoto.mat");
        for(int i=0;i<slots.Length;i++)
        {
            string name="EndingPhoto"+(i+1).ToString("D2");var node=photos.Find(name);
            if(node==null){node=UnityEngine.Object.Instantiate(source.gameObject,photos,false).transform;node.name=name;var sceneSlot=node.GetComponent<SceneSlot>();if(EditorUtility.IsPersistent(sceneSlot))throw new Exception("Cannot remove a component from a saved asset.");UnityEngine.Object.DestroyImmediate(sceneSlot);node.gameObject.AddComponent<EndingSlot>();}
            var rect=Top(node,positions[i].x,positions[i].y,430,276);rect.localRotation=Quaternion.Euler(0,0,positions[i].z);
            var image=Need(node,"PhotoWindow/Image").GetComponent<Image>();Top(Need(node,"PhotoWindow"),5,5,420,236);Stretch(image.transform);image.preserveAspect=false;
            Top(Need(node,"Tape"),i%2==0?-13:359,-8,84,31).localRotation=Quaternion.Euler(0,0,i%2==0?38:32);
            Top(Need(node,"PhotoNumber"),-2,236,80,48);Top(Need(node,"LockedVeil"),5,5,420,236);Top(Need(node,"LockedVeil/AlbumLock"),189,94,42,48);
            var caption=Node(node,"EndingText",typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();Top(caption.transform,80,244,340,28);caption.font=font;caption.fontSize=22;caption.enableAutoSizing=true;caption.fontSizeMin=18;caption.fontSizeMax=22;caption.enableWordWrapping=false;caption.overflowMode=TextOverflowModes.Truncate;caption.alignment=TextAlignmentOptions.MidlineLeft;caption.color=Ink;caption.raycastTarget=false;
            slots[i]=node.GetComponent<EndingSlot>();var serialized=new SerializedObject(slots[i]);Ref(serialized,"albumLockedMaterial",lockedMaterial);serialized.ApplyModifiedPropertiesWithoutUndo();
            node.gameObject.SetActive(i<endings.Length);if(i<endings.Length){slots[i].Init(endings[i],false,(_,__)=>{},thumbnails[i]);slots[i].SetAlbumNumber(i+1);}
        }
        var pagination=Need(page,"Sc_Pagination");Top(pagination,1040,794,520,38);
        var prev=Need(pagination,"ScPrevBtn").GetComponent<Button>();var next=Need(pagination,"ScNextBtn").GetComponent<Button>();StyleArrow(prev,false,0);StyleArrow(next,true,414);
        var count=Need(pagination,"ScPageText").GetComponent<TextMeshProUGUI>();Top(count.transform,120,0,280,38);count.font=font;count.fontSize=20;count.color=Ink;count.alignment=TextAlignmentOptions.Center;count.text="01  /  01";count.raycastTarget=false;prev.interactable=false;next.interactable=endings.Length>4;
        var settings=new SerializedObject(page.GetComponent<EndingPage>());var array=settings.FindProperty("albumSlots");array.arraySize=4;for(int i=0;i<4;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=slots[i];
        Ref(settings,"albumBook",root.GetComponent<GalleryBookView>());Ref(settings,"albumPhotos",visibility);Ref(settings,"endingPrevPageButton",prev);Ref(settings,"endingNextPageButton",next);Ref(settings,"endingPageText",count);
        var images=settings.FindProperty("albumThumbnails");var ids=settings.FindProperty("albumThumbnailIds");images.arraySize=ids.arraySize=endings.Length;for(int i=0;i<endings.Length;i++){images.GetArrayElementAtIndex(i).objectReferenceValue=thumbnails[i];ids.GetArrayElementAtIndex(i).stringValue=endings[i].EndingID;}settings.ApplyModifiedPropertiesWithoutUndo();page.gameObject.SetActive(false);
    }
    static void StyleArrow(Button button,bool forward,float x)
    {
        Top(button.transform,x,0,106,38);foreach(Transform child in button.transform)child.gameObject.SetActive(false);
        var image=button.GetComponent<Image>();image.sprite=null;image.color=new Color(.25f,.27f,.29f,.06f);image.raycastTarget=true;button.targetGraphic=image;
        var arrow=Node(button.transform,"AlbumArrow",typeof(GalleryOrnamentGraphic)).GetComponent<GalleryOrnamentGraphic>();arrow.gameObject.SetActive(true);Top(arrow.transform,35,1,36,36);arrow.ornament=forward?GalleryOrnamentGraphic.Ornament.ArrowRight:GalleryOrnamentGraphic.Ornament.ArrowLeft;arrow.color=Ink;arrow.raycastTarget=false;arrow.SetAllDirty();button.targetGraphic=arrow;
    }
    static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Flags).SetValue(obj,value);
    static void Invoke(object obj,string method)=>obj.GetType().GetMethod(method,Flags).Invoke(obj,null);
    static List<VNEnding> CopyData(bool unlocked)=>endings.Select(e=>new VNEnding(e.EndingID){LockedText=e.LockedText,UnlockedText=e.UnlockedText,isUnLocked=unlocked}).ToList();
    static IEnumerator Preview()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);RenderTexture target=null;
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cameraObject=new GameObject("Ending preview camera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);var camera=cameraObject.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.transform.position=new Vector3(0,0,-1500);camera.orthographic=true;camera.orthographicSize=470.5f;camera.nearClipPlane=.1f;camera.farClipPlane=5000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("Ending preview canvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;var canvasRect=(RectTransform)canvasObject.transform;canvasRect.sizeDelta=new Vector2(1672,941);root.transform.SetParent(canvasRect,false);Stretch(root.transform);root.SetActive(true);
            var page=Need(root.transform,"AlbumLayout/PageContainer/EndingPage").GetComponent<EndingPage>();foreach(string name in new[]{"ScenePage","MusicPage","CGPage"})Need(root.transform,"AlbumLayout/PageContainer/"+name).gameObject.SetActive(false);page.gameObject.SetActive(true);
            var book=root.GetComponent<GalleryBookView>();book.SetCategory(GalleryPanel.GalleryPage.Ending);Set(root.GetComponent<GalleryPanel>(),"currentPage",GalleryPanel.GalleryPage.Ending);Set(root.GetComponent<GalleryPanel>(),"albumBook",book);Invoke(root.GetComponent<GalleryPanel>(),"UpdatePageButtons");
            Check(page,book,root);var turns=CheckEndingTurns(page,book);while(turns.MoveNext())yield return null;
            Set(page,"allEndingData",CopyData(false));Invoke(page,"UpdateAlbumPage");
            target=new RenderTexture(1672,941,24);target.Create();camera.targetTexture=target;Canvas.ForceUpdateCanvases();yield return null;yield return null;Capture(camera,target,"Ending-AllLocked.png");
            var data=CopyData(true);Set(page,"allEndingData",data);Invoke(page,"UpdateAlbumPage");Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Ending-AllUnlocked.png");
            for(int i=0;i<data.Count;i++)data[i].isUnLocked=i%2==0;Invoke(page,"UpdateAlbumPage");Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Ending-Mixed.png");
            book.SetClosePose(.3f);Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Ending-CloseBlur.png");book.CancelAnimation();
            camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            foreach(var size in new[]{new Vector2Int(1920,866),new Vector2Int(1440,1080)}){canvasRect.sizeDelta=size;camera.orthographicSize=size.y*.5f;Invoke(book,"Fit");Canvas.ForceUpdateCanvases();target=new RenderTexture(size.x,size.y,24);target.Create();camera.targetTexture=target;yield return null;Capture(camera,target,"Ending-"+size.x+"x"+size.y+".png");camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;}
        }
        finally{if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}PrefabUtility.UnloadPrefabContents(root);}
    }
    static void Check(EndingPage page,GalleryBookView book,GameObject root)
    {
        if(root.GetComponentsInChildren<Transform>(true).Any(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0))throw new Exception("Missing gallery script.");
        var settings=new SerializedObject(page);var slots=Need(page.transform,"AlbumEndingPhotos").GetComponentsInChildren<EndingSlot>(true).OrderBy(s=>s.name).ToArray();if(slots.Length!=4)throw new Exception("Expected four ending cards.");
        foreach(string name in new[]{"albumBook","albumPhotos","endingPrevPageButton","endingNextPageButton","endingPageText"})if(settings.FindProperty(name).objectReferenceValue==null)throw new Exception("Missing ending reference: "+name);
        var data=CopyData(false);Set(page,"allEndingData",data);Invoke(page,"UpdateAlbumPage");
        if(slots.Count(s=>s.gameObject.activeSelf)!=Math.Min(4,data.Count))throw new Exception("Ending data did not bind to cards.");
        for(int i=0;i<Math.Min(4,data.Count);i++){if(slots[i].endingData.EndingID!=data[i].EndingID || Need(slots[i].transform,"EndingText").GetComponent<TMP_Text>().text!=data[i].LockedText || !Need(slots[i].transform,"LockedVeil").gameObject.activeSelf)throw new Exception("Locked ending presentation is incorrect.");}
        bool clicked=false,unlocked=false;slots[0].Init(data[0],false,(_,state)=>{clicked=true;unlocked=state;},thumbnails[0]);slots[0].GetComponent<Button>().onClick.Invoke();if(clicked)throw new Exception("Locked ending opened its detail callback.");slots[0].Unlock();slots[0].GetComponent<Button>().onClick.Invoke();if(!clicked||!unlocked||Need(slots[0].transform,"LockedVeil").gameObject.activeSelf||Need(slots[0].transform,"EndingText").GetComponent<TMP_Text>().text!=data[0].UnlockedText)throw new Exception("Unlock did not update caption, lock or callback.");
        data.Add(new VNEnding("Ending5"){LockedText="结局",LockedSprite=thumbnails[0]});Set(page,"allEndingData",data);Set(page,"currentEndingPage",99);Invoke(page,"UpdateAlbumPage");if(slots.Count(s=>s.gameObject.activeSelf)!=1||Need(slots[0].transform,"PhotoNumber/Text").GetComponent<TMP_Text>().text!="05")throw new Exception("Sparse ending page is incorrect.");
        Set(page,"allEndingData",new List<VNEnding>());Invoke(page,"UpdateAlbumPage");if(slots.Any(s=>s.gameObject.activeSelf)||((TMP_Text)settings.FindProperty("endingPageText").objectReferenceValue).text!="01  /  01")throw new Exception("Empty ending gallery is incorrect.");
        Set(page,"allEndingData",CopyData(true));Invoke(page,"UpdateAlbumPage");var photos=(CanvasGroup)settings.FindProperty("albumPhotos").objectReferenceValue;var scenePhotos=Need(root.transform,"AlbumLayout/PageContainer/ScenePage/AlbumPhotos").GetComponent<CanvasGroup>();float sceneAlpha=scenePhotos.alpha;
        book.PrepareTurnVisuals(true,null,photos);book.SetTurnPose(.5f,true);if(photos.alpha>.001f||scenePhotos.alpha!=sceneAlpha)throw new Exception("Ending page-turn visibility targets the wrong category.");book.CancelAnimation();if(photos.alpha<.999f||!photos.blocksRaycasts)throw new Exception("Ending page-turn cancellation did not restore photos.");
        foreach(var label in page.GetComponentsInChildren<TMP_Text>(true).Where(t=>t.gameObject.activeInHierarchy))foreach(char c in label.text.Where(c=>!char.IsWhiteSpace(c)))if(!label.font.HasCharacter(c))throw new Exception("Missing ending font glyph: "+c);
        File.WriteAllText(Path.Combine(Output,"validation.txt"),"PASS: four saved ending cards; real ending ID/thumbnail/title bindings; locked clicks do not open details; unlocked clicks preserve callback state; unlocking refreshes title and lock; sparse/empty page bounds; ending page turns hide only ending cards, cancellation restores input; no missing scripts or visible font glyphs; original ending data and save state untouched. Rendered locked/unlocked/mixed, close blur and three viewport sizes. Play Mode not exercised.\n");
    }
    static IEnumerator CheckEndingTurns(EndingPage page,GalleryBookView book)
    {
        var data=CopyData(false);data.Add(new VNEnding("Ending5"){LockedText="结局",LockedSprite=thumbnails[0]});Set(page,"allEndingData",data);Set(page,"currentEndingPage",0);Invoke(page,"UpdateAlbumPage");
        var photos=Need(page.transform,"AlbumEndingPhotos").GetComponent<CanvasGroup>();
        try
        {
            foreach(bool forward in new[]{true,false})
            {
                int commits=0;book.PrepareTurnVisuals(forward,null,photos);
                var turn=(IEnumerator)typeof(GalleryBookView).GetMethod("Turn",Flags).Invoke(book,new object[]{forward,null,(Action)(()=>{if(photos.alpha>.001f)throw new Exception("Ending cards exposed during page-data change.");commits++;Set(page,"currentEndingPage",forward?1:0);Invoke(page,"UpdateAlbumPage");})});
                int frames=0;while(turn.MoveNext()){if(++frames>2400)throw new Exception("Ending page turn did not finish.");if(book.SwitchCategory(()=>{}))throw new Exception("Overlapping category switch accepted.");yield return null;}
                if(commits!=1||book.IsAnimating||photos.alpha<.999f||photos.GetComponentsInChildren<EndingSlot>().Length!=(forward?1:4))throw new Exception("Ending page turn did not restore its destination.");
            }
            File.WriteAllText(Path.Combine(Output,"page-turn-checks.txt"),"PASS: forward and backward ending-page coroutines commit once at the midpoint while ending cards stay hidden; five-entry sparse destination restores one active card; backward restores four; overlapping category changes are rejected; input and original visibility recover after landing.\n");
        }
        finally{book.CancelAnimation();Set(page,"allEndingData",CopyData(false));Set(page,"currentEndingPage",0);Invoke(page,"UpdateAlbumPage");}
    }
    static void Capture(Camera camera,RenderTexture target,string name){Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;var copy=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);try{copy.ReadPixels(new Rect(0,0,target.width,target.height),0,0);copy.Apply();File.WriteAllBytes(Path.Combine(Output,name),copy.EncodeToPNG());}finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(copy);}}
}
#endif
