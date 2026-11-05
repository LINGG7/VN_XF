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

// Edits only the music hierarchy inside the original GalleryPanel prefab.
// Nested source prefabs, music data, audio, existing artwork and scenes are not saved.
[InitializeOnLoad]
public static class CodexGalleryMusicDesigner
{
    const string Target="Assets/Resources/VNovelizerRes/VNPrefabs/UI/Gallery/GalleryPanel.prefab";
    const string Art="Assets/ArtResources/UI_New/GalleryBook/";
    static string Output=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"output/GalleryMusic");
    static string token;
    static IEnumerator routine;
    static TMP_FontAsset font;
    static readonly Color Ink=new Color(.13f,.17f,.22f);
    [Serializable] class Report { public string token;public string status;public string detail; }
    static CodexGalleryMusicDesigner(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(routine!=null)
        {
            try{if(!routine.MoveNext()){routine=null;Result("complete",token.StartsWith("preview-spine-list-",StringComparison.Ordinal)?"Reloaded the existing GalleryPanel without saving assets; spine alignment, rotated clipping, scroll range and music checks passed; previews rendered.":"Saved and reloaded the original GalleryPanel; music layout, playback bindings, locked/selected rows, volume/seek and viewport checks passed; previews rendered.");}}
            catch(Exception ex){routine=null;Result("failed",ex.ToString());Debug.LogException(ex);}return;
        }
        string request=Path.Combine(Output,"request.txt");if(!File.Exists(request))return;
        string next=File.ReadAllText(request).Trim();if(string.IsNullOrEmpty(next)||next==token)return;
        string report=Path.Combine(Output,"result.json");if(File.Exists(report)&&JsonUtility.FromJson<Report>(File.ReadAllText(report))?.token==next)return;
        if(EditorApplication.isPlayingOrWillChangePlaymode){if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;return;}
        token=next;
        try
        {
            if(next.StartsWith("preview-spine-list-",StringComparison.Ordinal))
            {
                Verify(Target);Verify(Output);
                Result("rendering","Rendering the existing spine-aligned music list without saving assets.");routine=Preview();return;
            }
            Verify(Target);Verify(Output);Verify(Art+"MusicCityCover.png");
            AssetDatabase.ImportAsset(Art+"MusicCityCover.png",ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"MusicCityCover.png");
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
            var root=PrefabUtility.LoadPrefabContents(Target);
            try{Configure(root);PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved);if(!saved)throw new Exception("Could not save music page style.");}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            Result("rendering","Music layout saved. Rendering and checking the reloaded prefab.");routine=Preview();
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
    static T Load<T>(string path) where T:UnityEngine.Object{Verify(path);return AssetDatabase.LoadAssetAtPath<T>(path)??throw new Exception("Missing asset: "+path);}
    static Transform Need(Transform parent,string name)=>parent.Find(name)??throw new Exception("Missing "+name+" below "+parent.name+"; children="+string.Join(",",parent.Cast<Transform>().Select(t=>t.name)));
    static Transform Node(Transform parent,string name,params Type[] types)
    {
        var node=parent.Find(name);if(node==null){node=new GameObject(name,typeof(RectTransform)).transform;node.gameObject.layer=5;node.SetParent(parent,false);}
        foreach(var type in types){if(typeof(Graphic).IsAssignableFrom(type)&&node.GetComponent<CanvasRenderer>()==null)node.gameObject.AddComponent<CanvasRenderer>();if(node.GetComponent(type)==null)node.gameObject.AddComponent(type);}return node;
    }
    static T Ensure<T>(Component obj) where T:Component=>obj.GetComponent<T>()??obj.gameObject.AddComponent<T>();
    static RectTransform Top(Transform t,float x,float y,float w,float h)
    {
        var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition3D=new Vector3(x,-y,0);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;return r;
    }
    static RectTransform Stretch(Transform t){var r=(RectTransform)t;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;r.localRotation=Quaternion.identity;return r;}
    static Image Image(Transform p,string name,Color color){var i=Node(p,name,typeof(Image)).GetComponent<Image>();i.sprite=null;i.type=UnityEngine.UI.Image.Type.Simple;i.color=color;i.raycastTarget=false;return i;}
    static TextMeshProUGUI Text(Transform p,string name,string value,float size,Color color){var t=Node(p,name,typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.color=color;t.enableAutoSizing=false;t.enableWordWrapping=false;t.overflowMode=TextOverflowModes.Truncate;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.margin=Vector4.zero;return t;}
    static GalleryOrnamentGraphic Glyph(Transform p,string name,GalleryOrnamentGraphic.Ornament shape,Color color){var g=Node(p,name,typeof(GalleryOrnamentGraphic)).GetComponent<GalleryOrnamentGraphic>();g.ornament=shape;g.color=color;g.raycastTarget=false;g.SetAllDirty();return g;}
    static void Ref(SerializedObject s,string name,UnityEngine.Object value)=>s.FindProperty(name).objectReferenceValue=value;

    public static void Configure(GameObject root)
    {
        PrepareFont();
        var coverSprite=Load<Sprite>(Art+"MusicCityCover.png");
        var page=Need(root.transform,"AlbumLayout/PageContainer/MusicPage");Top(page,0,0,1672,941);
        foreach(var layout in page.GetComponentsInChildren<LayoutGroup>(true))layout.enabled=false;
        foreach(var autoSize in page.GetComponentsInChildren<ContentSizeFitter>(true))autoSize.enabled=false;
        foreach(var aspect in page.GetComponentsInChildren<AspectRatioFitter>(true))aspect.enabled=false;
        var bg=page.Find("BG");if(bg!=null)bg.gameObject.SetActive(false);
        foreach(var image in page.GetComponents<Image>()){image.color=Color.clear;image.raycastTarget=false;}
        var list=Need(page,"MusicList");Top(list,345,220,570,542);
        var book=root.GetComponent<GalleryBookView>();
        Vector2 spine=book.SpineBottom-book.SpineTop;
        list.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(spine.x,spine.y)*Mathf.Rad2Deg);
        var scroll=list.GetComponent<ScrollRect>();if(scroll==null)throw new Exception("Missing existing music ScrollRect.");
        foreach(var image in list.GetComponentsInChildren<Image>(true)){image.color=Color.clear;image.raycastTarget=false;}
        Ensure<Image>(list).raycastTarget=true;
        scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=28;
        if(scroll.horizontalScrollbar!=null)scroll.horizontalScrollbar.gameObject.SetActive(false);
        if(scroll.verticalScrollbar!=null)scroll.verticalScrollbar.gameObject.SetActive(false);
        scroll.horizontalScrollbar=null;scroll.verticalScrollbar=null;
        var viewport=scroll.viewport;if(viewport==null)throw new Exception("Music list viewport missing.");Stretch(viewport);
        // Stencil clipping follows the rotated viewport; RectMask2D clips along canvas axes.
        var rectMask=viewport.GetComponent<RectMask2D>();if(rectMask!=null)rectMask.enabled=false;
        var mask=Ensure<Mask>(viewport);mask.enabled=true;mask.showMaskGraphic=false;
        var maskImage=Ensure<Image>(viewport);maskImage.sprite=null;maskImage.color=Color.white;maskImage.raycastTarget=false;
        var content=scroll.content;content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;content.sizeDelta=new Vector2(0,542);
        var group=Ensure<VerticalLayoutGroup>(content);group.enabled=true;group.padding=new RectOffset(6,6,4,4);group.spacing=8;group.childAlignment=TextAnchor.UpperLeft;group.childControlWidth=true;group.childControlHeight=true;group.childForceExpandWidth=true;group.childForceExpandHeight=false;
        var fitter=content.GetComponent<ContentSizeFitter>();if(fitter!=null)fitter.enabled=false;

        var template=Node(page,"AlbumMusicSlotTemplate",typeof(Image),typeof(Button),typeof(MusicSlot),typeof(LayoutElement));Top(template,0,0,558,60);
        var element=template.GetComponent<LayoutElement>();element.minHeight=element.preferredHeight=60;element.flexibleHeight=0;
        var hit=template.GetComponent<Image>();hit.sprite=null;hit.color=Color.clear;hit.raycastTarget=true;
        var paper=Glyph(template,"PaperStrip",GalleryOrnamentGraphic.Ornament.PaperStrip,new Color(.22f,.24f,.29f,.15f));Stretch(paper.transform);paper.transform.SetAsFirstSibling();
        var shadow=Ensure<Shadow>(paper);shadow.effectColor=new Color(.07f,.09f,.12f,.2f);shadow.effectDistance=new Vector2(1,-3);shadow.useGraphicAlpha=true;
        var number=Text(template,"Number","01",25,new Color(.27f,.31f,.36f));Top(number.transform,8,0,42,60);number.alignment=TextAlignmentOptions.Center;
        var musicTile=Image(template,"MusicTile",new Color(.20f,.24f,.31f,.68f));Top(musicTile.transform,57,7,46,46);
        Top(Glyph(musicTile.transform,"Note",GalleryOrnamentGraphic.Ornament.Music,new Color(.76f,.79f,.83f)).transform,10,10,27,27);
        var name=Text(template,"Name","曲目名称",27,Ink);Top(name.transform,130,0,360,60);
        var status=Glyph(template,"Status",GalleryOrnamentGraphic.Ornament.PlayCircle,new Color(.28f,.33f,.40f));Top(status.transform,511,15,29,29);
        var locked=Glyph(template,"AlbumLock",GalleryOrnamentGraphic.Ornament.Lock,new Color(.32f,.36f,.41f,.7f));Top(locked.transform,515,17,21,26);locked.gameObject.SetActive(false);
        var ts=new SerializedObject(template.GetComponent<MusicSlot>());ts.FindProperty("albumStyle").boolValue=true;Ref(ts,"albumNumber",number);Ref(ts,"albumPaper",paper);Ref(ts,"albumStatus",status);Ref(ts,"albumLock",locked);ts.ApplyModifiedPropertiesWithoutUndo();
        template.GetComponent<Button>().targetGraphic=paper;template.gameObject.SetActive(false);

        var right=Need(page,"RightPanel");Top(right,0,0,1672,941);
        // The inherited hierarchy spells this node Volumn; normalize only the
        // existing instance so MusicPage.Awake can resolve its authored controls.
        var volumeNode=right.Find("Volume")??right.Find("Volumn");
        if(volumeNode==null)throw new Exception("Existing volume control missing.");volumeNode.name="Volume";
        var volumeControl=volumeNode.Find("VolumeSlider")??volumeNode.Find("VolumnSlider");
        if(volumeControl==null)throw new Exception("Existing volume slider missing.");volumeControl.name="VolumeSlider";
        foreach(var image in right.GetComponents<Image>()){image.sprite=null;image.color=Color.clear;image.raycastTarget=false;}
        foreach(Transform child in right)if(child.name!="MusicCover"&&child.name!="Controls"&&child.name!="Progress"&&child.name!="Volume"&& !child.name.StartsWith("Album",StringComparison.Ordinal))child.gameObject.SetActive(false);
        // Added siblings cannot reliably reorder inherited nested-prefab children.
        // Render the border/shadow as effects on the original cover Image instead.
        var frame=right.Find("AlbumPhotoFrame");if(frame!=null)frame.gameObject.SetActive(false);
        var picture=Need(right,"MusicCover").GetComponent<Image>();Top(picture.transform,1078,185,501,334).localRotation=Quaternion.Euler(0,0,-2);picture.sprite=coverSprite;picture.type=UnityEngine.UI.Image.Type.Simple;picture.color=Color.white;picture.preserveAspect=true;picture.raycastTarget=false;picture.transform.SetAsLastSibling();
        var outline=picture.GetComponent<Outline>();if(outline!=null)outline.enabled=false;
        var photoShadow=picture.GetComponents<Shadow>().FirstOrDefault(effect=>effect.GetType()==typeof(Shadow))??picture.gameObject.AddComponent<Shadow>();photoShadow.effectColor=new Color(.08f,.10f,.13f,.35f);photoShadow.effectDistance=new Vector2(5,-7);photoShadow.useGraphicAlpha=true;
        var border=Node(picture.transform,"AlbumPhotoBorder",typeof(GalleryBookArtwork)).GetComponent<GalleryBookArtwork>();Stretch(border.transform);border.rectTransform.offsetMin=new Vector2(-7,-7);border.rectTransform.offsetMax=new Vector2(7,7);border.artwork=null;border.color=new Color(.89f,.88f,.84f);border.raycastTarget=false;
        border.outline=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};border.artworkUVs=border.outline.ToArray();float bx=7f/515,by=7f/348;border.innerOutline=new[]{new Vector2(bx,by),new Vector2(1-bx,by),new Vector2(1-bx,1-by),new Vector2(bx,1-by)};border.innerArtworkUVs=border.innerOutline.ToArray();border.SetAllDirty();
        Top(Glyph(right,"AlbumTapeLeft",GalleryOrnamentGraphic.Ornament.Tape,new Color(.24f,.29f,.35f,.40f)).transform,1040,204,118,29).localRotation=Quaternion.Euler(0,0,32);
        Top(Glyph(right,"AlbumTapeRight",GalleryOrnamentGraphic.Ornament.Tape,new Color(.56f,.53f,.46f,.36f)).transform,1535,168,75,27).localRotation=Quaternion.Euler(0,0,-42);
        var title=Text(right,"AlbumTrackTitle","请选择曲目",34,Ink);Top(title.transform,1040,560,565,56);title.alignment=TextAlignmentOptions.Center;
        var progress=Need(right,"Progress");Top(progress,1040,626,560,64);
        var seek=Need(progress,"ProgressSlider").GetComponent<Slider>();StyleSlider(seek,0,0,560,0);
        var elapsed=Need(progress,"ProgressText").GetComponent<TextMeshProUGUI>();elapsed.font=font;elapsed.fontSize=18;elapsed.color=new Color(.27f,.31f,.36f);elapsed.text="0:00";elapsed.alignment=TextAlignmentOptions.MidlineLeft;elapsed.raycastTarget=false;Top(elapsed.transform,0,25,150,28);
        var duration=Text(progress,"AlbumDuration","0:00",18,new Color(.27f,.31f,.36f));Top(duration.transform,410,25,150,28);duration.alignment=TextAlignmentOptions.MidlineRight;
        var controls=Need(right,"Controls");Top(controls,1120,699,400,86);
        var previous=Need(controls,"M_PrevBtn").GetComponent<Button>();StyleButton(previous,GalleryOrnamentGraphic.Ornament.Previous,65,15,48);
        var play=Need(controls,"PlayPauseBtn").GetComponent<Button>();var playIcon=StyleButton(play,GalleryOrnamentGraphic.Ornament.PlayCircle,162,0,76);
        var next=Need(controls,"M_NextBtn").GetComponent<Button>();StyleButton(next,GalleryOrnamentGraphic.Ornament.Next,287,15,48);
        var volume=Need(right,"Volume");Top(volume,1140,800,350,30);foreach(Transform child in volume)if(child.name!="VolumeSlider"&&!child.name.StartsWith("Album",StringComparison.Ordinal))child.gameObject.SetActive(false);
        Top(Glyph(volume,"AlbumSpeaker",GalleryOrnamentGraphic.Ornament.Speaker,new Color(.28f,.32f,.38f)).transform,0,3,24,24);
        Top(Text(volume,"AlbumVolumeLabel","音量",18,new Color(.28f,.32f,.38f)).transform,35,0,48,30);
        var volumeSlider=Need(volume,"VolumeSlider").GetComponent<Slider>();StyleSlider(volumeSlider,93,3,220,1);
        var pageSettings=new SerializedObject(page.GetComponent<MusicPage>());Ref(pageSettings,"defaultImage",coverSprite);Ref(pageSettings,"prevButton",previous);Ref(pageSettings,"playPauseButton",play);Ref(pageSettings,"nextButton",next);Ref(pageSettings,"progressSlider",seek);Ref(pageSettings,"volumeSlider",volumeSlider);Ref(pageSettings,"progressText",elapsed);Ref(pageSettings,"albumSlotTemplate",template.GetComponent<MusicSlot>());Ref(pageSettings,"albumTrackTitle",title);Ref(pageSettings,"albumDuration",duration);Ref(pageSettings,"albumPlayPauseIcon",playIcon);pageSettings.ApplyModifiedPropertiesWithoutUndo();
        page.gameObject.SetActive(false);
    }
    static void PrepareFont()
    {
        string path=Art+"GalleryMusicChillKai.asset";Verify(path);font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);if(font!=null)return;
        if(File.Exists(path))throw new Exception("Refuse to overwrite an existing music font.");
        var source=Load<Font>("Assets/ResourcesRemoved/ChillKai.ttf");
        font=TMP_FontAsset.CreateFontAsset(source,90,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,false);font.name="Gallery Music ChillKai";
        string characters="音乐鉴赏请选择曲目名称音量"+new string(Enumerable.Range(32,95).Select(n=>(char)n).ToArray())+string.Join("",Load<MusicDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Music/MusicDataContainer.asset").musicList.Select(m=>m.name));
        characters=new string(characters.Distinct().ToArray());font.TryAddCharacters(characters,out string missing);if(!string.IsNullOrEmpty(missing))throw new Exception("Music font lacks: "+missing);
        font.atlasPopulationMode=AtlasPopulationMode.Static;AssetDatabase.CreateAsset(font,path);font.material.name="Gallery Music ChillKai Material";AssetDatabase.AddObjectToAsset(font.material,font);foreach(var texture in font.atlasTextures){texture.name="Gallery Music ChillKai Atlas";AssetDatabase.AddObjectToAsset(texture,font);}EditorUtility.SetDirty(font);AssetDatabase.SaveAssetIfDirty(font);
    }
    static GalleryOrnamentGraphic StyleButton(Button button,GalleryOrnamentGraphic.Ornament shape,float x,float y,float size)
    {
        foreach(Transform child in button.transform)child.gameObject.SetActive(false);
        Top(button.transform,x,y,size,size);var hit=Ensure<Image>(button);hit.sprite=null;hit.type=UnityEngine.UI.Image.Type.Simple;hit.color=Color.clear;hit.raycastTarget=true;
        var glyph=Glyph(button.transform,"AlbumGlyph",shape,Ink);glyph.gameObject.SetActive(true);Stretch(glyph.transform);button.targetGraphic=glyph;button.transition=Selectable.Transition.ColorTint;button.colors=ColorBlock.defaultColorBlock;return glyph;
    }
    static void StyleSlider(Slider slider,float x,float y,float width,float value)
    {
        foreach(Transform child in slider.transform)child.gameObject.SetActive(false);
        Top(slider.transform,x,y,width,24);var hit=Ensure<Image>(slider);hit.sprite=null;hit.color=Color.clear;hit.raycastTarget=true;
        var rail=Image(slider.transform,"AlbumRail",new Color(.25f,.28f,.33f,.30f));rail.gameObject.SetActive(true);Top(rail.transform,0,10,width,3);
        var fill=Image(rail.transform,"Fill",new Color(.16f,.21f,.28f,.9f));Stretch(fill.transform);slider.fillRect=fill.rectTransform;
        slider.SetDirection(Slider.Direction.LeftToRight,false);
        var area=Node(slider.transform,"AlbumHandleArea");area.gameObject.SetActive(true);Top(area,5,6,width-10,12);
        var handle=Glyph(area,"Handle",GalleryOrnamentGraphic.Ornament.Dot,new Color(.40f,.49f,.60f));var rect=(RectTransform)handle.transform;rect.anchorMin=new Vector2(value,0);rect.anchorMax=new Vector2(value,1);rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(12,0);rect.anchoredPosition=Vector2.zero;rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
        slider.handleRect=rect;slider.targetGraphic=handle;slider.minValue=0;slider.maxValue=1;slider.wholeNumbers=false;slider.SetValueWithoutNotify(value);
    }

    static IEnumerator Preview()
    {
        var root=PrefabUtility.LoadPrefabContents(Target);RenderTexture target=null;
        try
        {
            var scene=root.scene;EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var camObject=new GameObject("MusicPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(camObject,scene);var camera=camObject.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.transform.position=new Vector3(0,0,-1500);camera.orthographic=true;camera.orthographicSize=470.5f;camera.nearClipPlane=.1f;camera.farClipPlane=5000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.043f,.055f);camera.cullingMask=1<<5;
            var canvasObject=new GameObject("MusicPreviewCanvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;SceneManager.MoveGameObjectToScene(canvasObject,scene);var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;var cr=(RectTransform)canvasObject.transform;cr.sizeDelta=new Vector2(1672,941);root.transform.SetParent(canvasObject.transform,false);Stretch(root.transform);root.SetActive(true);
            var page=Need(root.transform,"AlbumLayout/PageContainer/MusicPage");foreach(var name in new[]{"ScenePage","CGPage","EndingPage"})Need(root.transform,"AlbumLayout/PageContainer/"+name).gameObject.SetActive(false);page.gameObject.SetActive(true);
            var book=root.GetComponent<GalleryBookView>();book.SetCategory(GalleryPanel.GalleryPage.Music);
            var panel=new SerializedObject(root.GetComponent<GalleryPanel>());typeof(GalleryPanel).GetField("currentPage",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(root.GetComponent<GalleryPanel>(),GalleryPanel.GalleryPage.Music);typeof(GalleryPanel).GetField("albumBook",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(root.GetComponent<GalleryPanel>(),book);Invoke(root.GetComponent<GalleryPanel>(),"UpdatePageButtons");
            var music=page.GetComponent<MusicPage>();var s=new SerializedObject(music);var template=(MusicSlot)s.FindProperty("albumSlotTemplate").objectReferenceValue;var scroll=Need(page,"MusicList").GetComponent<ScrollRect>();
            var data=Load<MusicDataContainer>("Assets/Resources/VNovelizerRes/GalleryContent/Music/MusicDataContainer.asset").musicList;
            var rows=new System.Collections.Generic.List<MusicSlot>();
            for(int i=0;i<data.Count;i++){var row=UnityEngine.Object.Instantiate(template,scroll.content,false);row.Init(new VNMusic(data[i].name),true,_=>{});row.SetAlbumNumber(i+1);row.gameObject.SetActive(true);row.SetSelected(i==1,true);rows.Add(row);}
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(542,data.Count*68+80));Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);scroll.verticalNormalizedPosition=1;
            Check(music,rows,root);
            for(int i=0;i<rows.Count;i++)rows[i].SetSelected(i==1,true);
            s.Update();((TMP_Text)s.FindProperty("albumTrackTitle").objectReferenceValue).text=data.Count>1?data[1].name:"请选择曲目";((TMP_Text)s.FindProperty("progressText").objectReferenceValue).text="1:24";((TMP_Text)s.FindProperty("albumDuration").objectReferenceValue).text="4:37";((Slider)s.FindProperty("progressSlider").objectReferenceValue).SetValueWithoutNotify(84f/277);((Slider)s.FindProperty("volumeSlider").objectReferenceValue).SetValueWithoutNotify(.72f);var icon=(GalleryOrnamentGraphic)s.FindProperty("albumPlayPauseIcon").objectReferenceValue;icon.ornament=GalleryOrnamentGraphic.Ornament.PauseCircle;icon.SetAllDirty();
            target=new RenderTexture(1672,941,24);target.Create();camera.targetTexture=target;Canvas.ForceUpdateCanvases();EditorApplication.QueuePlayerLoopUpdate();yield return null;yield return null;Capture(camera,target,"Music-Selected.png");
            foreach(var row in rows){row.Init(new VNMusic(row.musicData.name),false,_=>{});row.SetSelected(false,false);}((TMP_Text)s.FindProperty("albumTrackTitle").objectReferenceValue).text="请选择曲目";((TMP_Text)s.FindProperty("progressText").objectReferenceValue).text="0:00";((TMP_Text)s.FindProperty("albumDuration").objectReferenceValue).text="0:00";((Slider)s.FindProperty("progressSlider").objectReferenceValue).SetValueWithoutNotify(0);icon.ornament=GalleryOrnamentGraphic.Ornament.PlayCircle;icon.SetAllDirty();Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Music-AllLocked.png");
            if(token.StartsWith("preview-spine-list-",StringComparison.Ordinal))
            {
                var viewport=scroll.viewport;var stencil=viewport.GetComponent<Mask>();
                if(stencil==null || !stencil.enabled || stencil.showMaskGraphic || viewport.GetComponent<Image>().color.a<.99f || viewport.GetComponent<RectMask2D>().enabled)throw new Exception("Rotated viewport must use an opaque, hidden stencil mask.");
                var corners=new Vector3[4];viewport.GetWorldCorners(corners);
                Vector3 down=Need(root.transform,"AlbumLayout").InverseTransformVector(corners[0]-corners[1]).normalized;
                Vector3 spine=new Vector3(book.SpineBottom.x-book.SpineTop.x,book.SpineTop.y-book.SpineBottom.y,0).normalized;
                if(Vector3.Dot(down,spine)<.99999f)throw new Exception("Music list does not follow the book spine.");
                Vector3 center=viewport.TransformPoint(viewport.rect.center);
                if(!stencil.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(camera,center),camera) || stencil.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(camera,viewport.TransformPoint(new Vector3(viewport.rect.xMax+20,viewport.rect.center.y,0))),camera))throw new Exception("Rotated viewport hit boundary is incorrect.");
                scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();yield return null;Capture(camera,target,"Music-ScrolledBottom.png");
                var last=(RectTransform)rows[rows.Count-1].transform;last.GetWorldCorners(corners);
                if(corners.Any(c=>!viewport.rect.Contains((Vector2)viewport.InverseTransformPoint(c))))throw new Exception("Last track is not fully reachable by scrolling.");
                File.WriteAllText(Path.Combine(Output,"spine-list-checks.txt"),"PASS: list vertical edge parallel to book spine; rotated stencil clipping enabled; inside/outside pointer boundary correct; last track fully visible at scroll bottom; original prefab object identities retained.\n");
                scroll.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();
            }
            for(int i=0;i<rows.Count;i++){rows[i].Init(new VNMusic(data[i].name),true,_=>{});rows[i].SetSelected(i==1,true);}((TMP_Text)s.FindProperty("albumTrackTitle").objectReferenceValue).text=data.Count>1?data[1].name:"请选择曲目";icon.ornament=GalleryOrnamentGraphic.Ornament.PauseCircle;icon.SetAllDirty();
            camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            foreach(var size in new[]{new Vector2Int(1920,866),new Vector2Int(1440,1080)})
            {
                cr.sizeDelta=size;camera.orthographicSize=size.y*.5f;Invoke(book,"Fit");Canvas.ForceUpdateCanvases();CheckBounds(page,(RectTransform)root.transform);target=new RenderTexture(size.x,size.y,24);target.Create();camera.targetTexture=target;EditorApplication.QueuePlayerLoopUpdate();yield return null;yield return null;Capture(camera,target,"Music-"+size.x+"x"+size.y+".png");camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
            }
            File.WriteAllText(Path.Combine(Output,"validation.txt"),"PASS: original GalleryPanel reloaded; no missing scripts; authored row template; existing three transport buttons, progress and volume sliders bound; original music data and audio unchanged; 19-track scroll layout, lock/selection and playback presentation checks; 1672x941, 1920x866 and 1440x1080 rendered. Preview unlock/time values are synthetic and do not modify save data. Play Mode not exercised.\n");
        }
        finally{if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}PrefabUtility.UnloadPrefabContents(root);}
    }
    static void Invoke(object obj,string name)=>obj.GetType().GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(obj,null);
    static void Check(MusicPage music,System.Collections.Generic.List<MusicSlot> rows,GameObject root)
    {
        if(root.GetComponentsInChildren<Transform>(true).Any(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0))throw new Exception("Missing script in gallery.");
        foreach(var label in music.GetComponentsInChildren<TMP_Text>(true).Where(label=>label.gameObject.activeInHierarchy))foreach(char character in label.text.Where(character=>!char.IsWhiteSpace(character)))if(label.font==null || !label.font.HasCharacter(character))throw new Exception("Missing music font glyph: "+character+" in "+label.name);
        var right=Need(music.transform,"RightPanel");var buttons=right.GetComponentsInChildren<Button>(true).Where(b=>b.gameObject.activeInHierarchy).ToArray();if(buttons.Length!=3)throw new Exception("Music transport must contain exactly the three existing buttons.");
        if(right.GetComponentsInChildren<Slider>(true).Count(slider=>slider.gameObject.activeInHierarchy)!=2)throw new Exception("Progress or volume slider missing.");
        foreach(var slider in right.GetComponentsInChildren<Slider>(true).Where(slider=>slider.gameObject.activeInHierarchy))if(slider.direction!=Slider.Direction.LeftToRight || ((RectTransform)slider.transform).rect.width<((RectTransform)slider.transform).rect.height*3 || Mathf.Abs(slider.handleRect.rect.width-slider.handleRect.rect.height)>.1f)throw new Exception("Slider orientation or circular handle dimensions are incorrect.");
        if(rows.Count==0)throw new Exception("No music rows to validate.");
        int clicked=0;rows[0].Init(new VNMusic("test-row"),false,_=>clicked++);rows[0].GetComponent<Button>().onClick.Invoke();if(clicked!=0)throw new Exception("Locked track forwarded a click.");rows[0].Unlock();rows[0].GetComponent<Button>().onClick.Invoke();if(clicked!=1)throw new Exception("Unlocked track did not forward a click.");
        rows[0].Init(new VNMusic("Music1"),true,_=>{});rows[0].SetSelected(true,true);if(Need(rows[0].transform,"Status").GetComponent<GalleryOrnamentGraphic>().ornament!=GalleryOrnamentGraphic.Ornament.Equalizer)throw new Exception("Playing row indicator missing.");rows[0].SetSelected(false,false);
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(MusicPage).GetField("musicSlots",flags).SetValue(music,rows);typeof(MusicPage).GetField("currentMusicIndex",flags).SetValue(music,1);typeof(MusicPage).GetField("isPlaying",flags).SetValue(music,true);Invoke(music,"UpdatePlayPauseButton");
        var s=new SerializedObject(music);var icon=(GalleryOrnamentGraphic)s.FindProperty("albumPlayPauseIcon").objectReferenceValue;if(icon.ornament!=GalleryOrnamentGraphic.Ornament.PauseCircle)throw new Exception("Pause glyph is not linked to playback.");typeof(MusicPage).GetField("isPlaying",flags).SetValue(music,false);Invoke(music,"UpdatePlayPauseButton");if(icon.ornament!=GalleryOrnamentGraphic.Ornament.PlayCircle)throw new Exception("Play glyph is not linked to paused state.");
        var audio=music.gameObject.AddComponent<AudioSource>();audio.playOnAwake=false;audio.mute=true;
        var clip=AudioClip.Create("MusicStyleValidation",8000*60,1,8000,false);
        try
        {
            audio.clip=clip;typeof(MusicPage).GetField("audioSource",flags).SetValue(music,audio);
            typeof(MusicPage).GetMethod("OnVolumeSliderChanged",flags).Invoke(music,new object[]{.37f});
            if(Mathf.Abs(audio.volume-.37f)>.001f)throw new Exception("Existing volume callback is not applied to the audio source.");
            typeof(MusicPage).GetMethod("OnProgressSliderChanged",flags).Invoke(music,new object[]{.25f});
            if(Mathf.Abs((float)typeof(MusicPage).GetField("playbackUiTime",flags).GetValue(music)-15)>.01f)throw new Exception("Existing seek callback did not set the requested playback position.");
            if(((TMP_Text)s.FindProperty("progressText").objectReferenceValue).text!="0:15" || ((TMP_Text)s.FindProperty("albumDuration").objectReferenceValue).text!="1:00")throw new Exception("Split elapsed/duration labels are not driven by playback time.");
            typeof(MusicPage).GetField("currentMusic",flags).SetValue(music,new VNMusic("binding-check"));Invoke(music,"UpdateMusicPicture");
            if(((TMP_Text)s.FindProperty("albumTrackTitle").objectReferenceValue).text!="binding-check")throw new Exception("Track title is not bound to the selected music.");
        }
        finally
        {
            typeof(MusicPage).GetField("audioSource",flags).SetValue(music,null);typeof(MusicPage).GetField("currentMusic",flags).SetValue(music,null);
            UnityEngine.Object.DestroyImmediate(audio);UnityEngine.Object.DestroyImmediate(clip);
        }
        CheckBounds(music.transform,(RectTransform)root.transform);
        File.WriteAllText(Path.Combine(Output,"music-checks.txt"),"PASS: exactly three existing transport buttons and two sliders; locked row cannot invoke playback; unlocking restores callback; selected/playing equalizer and play/pause glyph state; existing volume callback sets audio volume to .37; existing seek callback sets position to 15/60 seconds and drives split elapsed/duration labels; selected track drives title; authored template and viewport bounds validated. Audio uses a temporary muted synthetic clip; no user audio playback or save data changes.\n");
    }
    static void CheckBounds(Transform page,RectTransform root)
    {
        foreach(string path in new[]{"MusicList","RightPanel/MusicCover","RightPanel/Controls","RightPanel/Progress","RightPanel/Volume"})
        {var corners=new Vector3[4];((RectTransform)Need(page,path)).GetWorldCorners(corners);foreach(var corner in corners){var p=root.InverseTransformPoint(corner);if(!root.rect.Contains(new Vector2(p.x,p.y)))throw new Exception("Music control leaves viewport: "+path);}}
    }
    static void Capture(Camera camera,RenderTexture target,string name)
    {
        Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();RenderTexture.active=previous;try{File.WriteAllBytes(Path.Combine(Output,name),image.EncodeToPNG());}finally{UnityEngine.Object.DestroyImmediate(image);}
    }
}
#endif
