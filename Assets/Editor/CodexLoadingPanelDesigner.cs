#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Opt-in authoring in the original project. Saves only the approved existing prefab.
// No scene saves, asset deletion, links, temporary projects or global SaveAssets calls.
[InitializeOnLoad]
public static class CodexLoadingPanelDesigner
{
    public const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/Loading/LoadingProgressPanel.prefab";
    const string Background = "Assets/Resources/VNovelizerRes/Backgrounds/黄昏城市窗边的温馨书桌.jpg";
    const string Title = "Assets/Resources/VNovelizerRes/Backgrounds/致永不重启的夏夜.png";
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/MiSans-Light Project SDF.asset";
    const string OwnSource = "Assets/Editor/CodexLoadingPanelDesigner.cs";
    static long sourceTicks = File.GetLastWriteTimeUtc(OwnSource).Ticks;
    static readonly Color Gold = new Color(.80f,.65f,.43f);
    static readonly Color Paper = new Color(.93f,.89f,.81f);
    static readonly Color Muted = new Color(.60f,.65f,.69f);
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static TMP_FontAsset font;
    static string token;
    static double nextCheck;
    static IEnumerator routine;
    static string Output => Path.Combine(Directory.GetParent(Application.dataPath).FullName,"output/LoadingPanelRedesign");
    [Serializable] class Report { public string token; public string status; public string detail; }

    static CodexLoadingPanelDesigner() { EditorApplication.update += Tick; }
    [MenuItem("Tools/VNovelizer/Loading/Apply summer-night design")]
    static void Request()
    {
        Verify(Output); Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output,"request.txt"),Guid.NewGuid().ToString());
    }
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if(routine != null)
        {
            try { if(!routine.MoveNext()) { (routine as IDisposable)?.Dispose(); routine=null; Result("complete",token.StartsWith("preview:",StringComparison.Ordinal)?"Saved prefab validated without authoring changes; fill mesh bounds, progress/failure/retry states and four aspect ratios checked.":"Approved prefab saved using PrefabUtility, reloaded, references and progress/failure/retry states checked; four aspect ratios rendered."); } }
            catch(Exception ex) { (routine as IDisposable)?.Dispose(); routine=null; Result("failed",ex.ToString()); Debug.LogException(ex); }
            return;
        }
        if(EditorApplication.timeSinceStartup < nextCheck || EditorApplication.isPlayingOrWillChangePlaymode) return;
        nextCheck=EditorApplication.timeSinceStartup+1;
        long changed=File.GetLastWriteTimeUtc(OwnSource).Ticks;
        if(changed!=sourceTicks) { sourceTicks=changed; AssetDatabase.ImportAsset(OwnSource,ImportAssetOptions.ForceUpdate); UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation(); return; }
        string request=Path.Combine(Output,"request.txt");
        if(!File.Exists(request)) return;
        string next=File.ReadAllText(request).Trim();
        if(string.IsNullOrEmpty(next) || next==token) return;
        string report=Path.Combine(Output,"result.json");
        if(File.Exists(report) && JsonUtility.FromJson<Report>(File.ReadAllText(report))?.token==next) return;
        token=next;
        try
        {
            Verify(Target); Verify(Output); Directory.CreateDirectory(Output);
            // Validate the saved prefab without reapplying the design or saving assets.
            if(next.StartsWith("preview:",StringComparison.Ordinal))
            {
                AssetDatabase.ImportAsset("Assets/ArtResources/UI/LoadingProgressFill.png",ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(Target,ImportAssetOptions.ForceSynchronousImport);
                Result("rendering","Checking the saved prefab without authoring changes.");
                routine=Preview();
                return;
            }
            string backup=Path.Combine(Output,"LoadingProgressPanel.before.prefab.txt");
            if(!File.Exists(backup)) File.Copy(Target,backup,false);
            Result("authoring","Updating only the approved LoadingProgressPanel prefab.");
            var root=PrefabUtility.LoadPrefabContents(Target);
            try { Configure(root); PrefabUtility.SaveAsPrefabAsset(root,Target,out bool saved); if(!saved) throw new Exception("Prefab save failed."); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Result("rendering","Prefab saved; checking the reloaded asset and rendering loading/failure views.");
            routine=Preview();
        }
        catch(Exception ex) { Result("failed",ex.ToString()); Debug.LogException(ex); }
    }
    static void Result(string status,string detail) => File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(new Report{token=token,status=status,detail=detail},true));
    static void Verify(string path)
    {
        string project=Directory.GetParent(Application.dataPath).FullName;
        string full=Path.GetFullPath(Path.IsPathRooted(path)?path:Path.Combine(project,path));
        if(!full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new Exception("Outside original project: "+full);
        for(string current=full;!string.IsNullOrEmpty(current);current=Path.GetDirectoryName(current))
            if((File.Exists(current)||Directory.Exists(current)) && (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0) throw new Exception("Linked path refused: "+current);
    }
    static T Load<T>(string path) where T:UnityEngine.Object { Verify(path); return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception("Missing asset: "+path); }
    static Transform Need(Transform p,string name) => p.Find(name) ?? throw new Exception("Missing "+name+" under "+p.name);
    static Transform Node(Transform p,string name,params Type[] types)
    {
        var t=p.Find(name);
        if(t==null) { t=new GameObject(name,typeof(RectTransform)).transform; t.gameObject.layer=5; t.SetParent(p,false); }
        foreach(var type in types)
        {
            if(typeof(Graphic).IsAssignableFrom(type) && t.GetComponent<CanvasRenderer>()==null) t.gameObject.AddComponent<CanvasRenderer>();
            if(t.GetComponent(type)==null) t.gameObject.AddComponent(type);
        }
        return t;
    }
    static RectTransform Stretch(Transform t)
    {
        var r=(RectTransform)t; r.localScale=Vector3.one; r.localRotation=Quaternion.identity;
        r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.pivot=new Vector2(.5f,.5f); r.offsetMin=r.offsetMax=Vector2.zero; return r;
    }
    static RectTransform Top(Transform t,float x,float y,float w,float h)
    {
        var r=(RectTransform)t; r.localScale=Vector3.one; r.localRotation=Quaternion.identity;
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1); r.anchoredPosition3D=new Vector3(x,-y,0); r.sizeDelta=new Vector2(w,h); return r;
    }
    static RectTransform Bottom(Transform t,float left,float right,float bottom,float height)
    {
        var r=(RectTransform)t; r.localScale=Vector3.one; r.localRotation=Quaternion.identity;
        r.anchorMin=new Vector2(0,0); r.anchorMax=new Vector2(1,0); r.pivot=new Vector2(.5f,0);
        r.offsetMin=new Vector2(left,bottom); r.offsetMax=new Vector2(-right,bottom+height); return r;
    }
    static Image Image(Transform p,string name,Color color)
    {
        var image=Node(p,name,typeof(Image)).GetComponent<Image>(); image.sprite=null; image.type=UnityEngine.UI.Image.Type.Simple; image.color=color; image.raycastTarget=false; return image;
    }
    static TMP_Text Style(TMP_Text text,float size,Color color,TextAlignmentOptions alignment)
    {
        text.font=font; text.fontSharedMaterial=font.material; text.fontSize=size; text.color=color;
        text.enableAutoSizing=false; text.enableWordWrapping=false; text.overflowMode=TextOverflowModes.Ellipsis;
        text.alignment=alignment; text.margin=Vector4.zero; text.raycastTarget=false; return text;
    }
    static TMP_Text Text(Transform p,string name,string value,float size,Color color)
    {
        var text=Node(p,name,typeof(TextMeshProUGUI)).GetComponent<TMP_Text>(); Style(text,size,color,TextAlignmentOptions.MidlineLeft); text.text=value; return text;
    }
    static void Ref(SerializedObject s,string name,UnityEngine.Object value) => s.FindProperty(name).objectReferenceValue=value;

    static void Configure(GameObject root)
    {
        font=Load<TMP_FontAsset>(FontPath);
        AddApprovedMissingGlyph();
        root.transform.localScale=Vector3.one;
        var canvas=root.GetComponent<Canvas>(); canvas.sortingOrder=88;
        var scaler=root.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=0;
        var content=Need(root.transform,"Content"); Stretch(content);
        var panel=content.GetComponent<LoadingProgressPanel>(); if(panel==null) throw new Exception("Existing controller missing.");
        var bg=Need(content,"Background").GetComponent<Image>(); Stretch(bg.transform);
        bg.sprite=Load<Sprite>(Background); bg.color=Color.white; bg.type=UnityEngine.UI.Image.Type.Simple; bg.raycastTarget=true;
        var cover=bg.GetComponent<AspectRatioFitter>() ?? bg.gameObject.AddComponent<AspectRatioFitter>();
        cover.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent; cover.aspectRatio=bg.sprite.rect.width/bg.sprite.rect.height;
        bg.transform.SetAsFirstSibling();
        var scrim=Image(content,"SummerNightScrim",new Color(.025f,.045f,.075f,.18f)); Stretch(scrim.transform); scrim.transform.SetSiblingIndex(1);
        var shade=Node(content,"SummerNightLowerShade"); Bottom(shade,0,0,0,400); shade.SetSiblingIndex(2);
        for(int i=0;i<48;i++)
        {
            float t=i/48f;
            var band=Image(shade,"Band"+i.ToString("D2"),new Color(.025f,.045f,.075f,.96f*Mathf.Pow(1-t,.65f)));
            var r=Stretch(band.transform); r.anchorMin=new Vector2(0,t); r.anchorMax=new Vector2(1,(i+1)/48f); r.offsetMin=r.offsetMax=Vector2.zero;
        }
        var signature=Node(content,"SummerNightSignature"); Top(signature,140,144,470,370);
        var place=Text(signature,"PlaceAndYear","滨海市 · 2042",20,Muted); place.characterSpacing=5; Top(place.transform,0,0,440,32);
        var title=Image(signature,"GameTitle",Paper); title.sprite=Load<Sprite>(Title); title.preserveAspect=true; Top(title.transform,0,62,450,265);
        var motif=Node(signature,"FilmBookmark"); Top(motif,2,353,84,14);
        Top(Image(motif,"TopEdge",new Color(Gold.r,Gold.g,Gold.b,.55f)).transform,0,0,84,1);
        Top(Image(motif,"BottomEdge",new Color(Gold.r,Gold.g,Gold.b,.55f)).transform,0,13,84,1);
        for(int i=0;i<7;i++) Top(Image(motif,"Perforation"+i,new Color(Gold.r,Gold.g,Gold.b,.65f)).transform,4+i*12,4,4,6);
        var note=Text(signature,"SummerNightNote","故事正在继续",20,Paper); note.characterSpacing=3; Top(note.transform,106,344,320,32);

        var bar=Need(content,"ProgressBar"); Bottom(bar,140,140,200,6);
        var track=bar.GetComponent<Image>(); track.sprite=null; track.type=UnityEngine.UI.Image.Type.Simple; track.color=new Color(.30f,.35f,.40f,.55f); track.raycastTarget=false;
        var fill=Need(bar,"Fill").GetComponent<Image>(); Stretch(fill.transform);
        // An opaque rectangle keeps sprite padding from shrinking the filled track.
        fill.sprite=Load<Sprite>("Assets/ArtResources/UI/LoadingProgressFill.png"); fill.type=UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal; fill.fillOrigin=0; fill.fillAmount=0; fill.color=Gold; fill.raycastTarget=false;
        var info=Need(bar,"TaskInfo"); var layout=info.GetComponent<HorizontalLayoutGroup>(); if(layout!=null) layout.enabled=false; Bottom(info,0,0,30,66);
        var task=Need(info,"TaskNameText").GetComponent<TMP_Text>(); Style(task,27,Paper,TextAlignmentOptions.BottomLeft);
        Stretch(task.transform).offsetMax=new Vector2(-220,0); task.enableAutoSizing=true; task.fontSizeMin=20; task.fontSizeMax=27; task.text="准备加载…";
        var percent=(info.Find("ProgressText") ?? Need(bar,"ProgressText")).GetComponent<TMP_Text>(); percent.transform.SetParent(info,false);
        Style(percent,34,Gold,TextAlignmentOptions.BottomRight); var pr=(RectTransform)percent.transform;
        pr.anchorMin=pr.anchorMax=pr.pivot=new Vector2(1,0); pr.anchoredPosition=Vector2.zero; pr.sizeDelta=new Vector2(170,66); percent.text="0.0%";
        var spinner=info.Find("LoadingIcon") ?? Need(bar,"LoadingIcon"); spinner.SetParent(info,false); var sr=(RectTransform)spinner;
        sr.anchorMin=sr.anchorMax=new Vector2(1,0); sr.pivot=new Vector2(.5f,.5f); sr.anchoredPosition=new Vector2(-192,20); sr.sizeDelta=new Vector2(26,26);
        spinner.GetComponent<Image>().color=Gold; spinner.GetComponent<Image>().raycastTarget=false;
        var loading=Need(bar,"LoadingText"); loading.gameObject.SetActive(false);
        var detail=(bar.Find("DetailText") ?? Need(info,"DetailText")).GetComponent<TMP_Text>(); detail.transform.SetParent(bar,false);
        Style(detail,21,Muted,TextAlignmentOptions.TopLeft); Bottom(detail.transform,0,0,-78,56);
        detail.enableWordWrapping=true; detail.overflowMode=TextOverflowModes.Ellipsis; detail.text=""; detail.gameObject.SetActive(false);
        var footer=Text(content,"SummerNightFooter","每一次相遇，都值得被记住。",18,Muted); Bottom(footer.transform,140,140,30,30); footer.characterSpacing=2;
        var actions=Node(content,"FailureActions"); Bottom(actions,0,0,78,48);
        var retry=FailureButton(actions,"RetryButton","重试",-84);
        var exit=FailureButton(actions,"ExitButton","退出",84); actions.gameObject.SetActive(false);
        var serialized=new SerializedObject(panel);
        Ref(serialized,"progressBarFill",fill); Ref(serialized,"progressText",percent); Ref(serialized,"taskNameText",task); Ref(serialized,"detailText",detail);
        Ref(serialized,"loadingIcon",spinner.gameObject); Ref(serialized,"failureActionsRoot",actions.gameObject); Ref(serialized,"retryButton",retry); Ref(serialized,"exitButton",exit);
        serialized.FindProperty("showTaskCountDetails").boolValue=false; serialized.FindProperty("iconRotationSpeed").floatValue=70;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    static void AddApprovedMissingGlyph()
    {
        // User explicitly requested an incremental glyph addition to this existing font.
        // Never clear or regenerate its atlas; preserve every previous glyph and index.
        if(font.HasCharacter('故')) return;
        Verify(FontPath);
        string backup=Path.Combine(Output,"MiSans-Light-Project-SDF.before-glyph.asset.txt");
        if(!File.Exists(backup)) File.Copy(FontPath,backup,false);
        int count=font.characterTable.Count;
        var originalGlyphs=font.characterTable.ToDictionary(c=>c.unicode,c=>c.glyphIndex);
        var originalMode=font.atlasPopulationMode;
        try
        {
            font.atlasPopulationMode=AtlasPopulationMode.Dynamic;
            if(font.sourceFontFile==null) throw new Exception("Existing source font reference is missing.");
            if(!font.TryAddCharacters("故",out string missing) || !string.IsNullOrEmpty(missing)) throw new Exception("Could not append the approved 故 glyph to the existing font atlas.");
        }
        finally { font.atlasPopulationMode=originalMode; }
        if(font.characterTable.Count!=count+1 || originalGlyphs.Any(pair=>font.characterLookupTable[pair.Key].glyphIndex!=pair.Value)) throw new Exception("Incremental glyph update changed existing character mappings.");
        foreach(var atlas in font.atlasTextures) EditorUtility.SetDirty(atlas);
        EditorUtility.SetDirty(font); AssetDatabase.SaveAssetIfDirty(font);
        if(!Load<TMP_FontAsset>(FontPath).HasCharacter('故')) throw new Exception("Appended glyph missing after font save.");
    }
    static Button FailureButton(Transform p,string name,string label,float x)
    {
        var node=Node(p,name,typeof(Image),typeof(Button)); var r=(RectTransform)node;
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f); r.anchoredPosition=new Vector2(x,24); r.sizeDelta=new Vector2(144,48);
        var image=node.GetComponent<Image>(); image.sprite=null; image.color=new Color(.09f,.13f,.18f,.98f); image.raycastTarget=true;
        var outline=node.GetComponent<Outline>() ?? node.gameObject.AddComponent<Outline>(); outline.effectColor=new Color(Gold.r,Gold.g,Gold.b,.55f); outline.effectDistance=new Vector2(1,-1);
        var text=Text(node,"Label",label,22,Paper); Stretch(text.transform); text.alignment=TextAlignmentOptions.Center;
        var button=node.GetComponent<Button>(); button.targetGraphic=image;
        var colors=button.colors; colors.normalColor=Color.white; colors.highlightedColor=new Color(1.35f,1.25f,1.10f); colors.pressedColor=new Color(.65f,.65f,.65f); colors.selectedColor=colors.highlightedColor; colors.disabledColor=new Color(.45f,.45f,.45f,.65f); button.colors=colors;
        return button;
    }

    static IEnumerator Preview()
    {
        var root=PrefabUtility.LoadPrefabContents(Target); RenderTexture target=null; Camera camera=null;
        try
        {
            var panel=root.GetComponentInChildren<LoadingProgressPanel>(true);
            if(root.GetComponentsInChildren<Transform>(true).Any(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)) throw new Exception("Missing script in saved loading panel.");
            var bindings=new SerializedObject(panel);
            foreach(string name in new[]{"progressBarFill","progressText","taskNameText","detailText","loadingIcon","failureActionsRoot","retryButton","exitButton"})
                if(bindings.FindProperty(name).objectReferenceValue==null) throw new Exception("Missing binding: "+name);
            var scene=root.scene; EditorSceneManager.SetSceneCullingMask(scene,1UL<<63);
            var cam=new GameObject("LoadingPreviewCamera",typeof(Camera)); SceneManager.MoveGameObjectToScene(cam,scene); camera=cam.GetComponent<Camera>();
            camera.scene=scene; camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene); camera.transform.position=new Vector3(0,0,-1500);
            camera.orthographic=true; camera.nearClipPlane=.1f; camera.farClipPlane=5000; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.025f,.045f,.075f); camera.cullingMask=1<<5;
            var canvas=root.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace; canvas.worldCamera=camera;
            root.GetComponent<CanvasScaler>().enabled=false; var rect=(RectTransform)root.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f); rect.anchoredPosition3D=Vector3.zero; rect.localScale=Vector3.one;
            int retry=0,exit=0;
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1920,866),new Vector2Int(1440,1080),new Vector2Int(1280,720)})
            {
                float logicalHeight=1920f*size.y/size.x; rect.sizeDelta=new Vector2(1920,logicalHeight); camera.orthographicSize=logicalHeight*.5f;
                target=new RenderTexture(size.x,size.y,24); target.Create(); camera.targetTexture=target;
                panel.ClearFailureState(); Progress(panel,.63f,"正在准备故事资源",3);
                Canvas.ForceUpdateCanvases(); EditorApplication.QueuePlayerLoopUpdate(); yield return null; yield return null;
                CheckBounds(root,panel); CheckFillGeometry(panel); Capture(camera,target,"Loading-"+size.x+"x"+size.y+".png");
                if(size.x==1920 && size.y==1080)
                {
                    Progress(panel,0,"准备加载…",0); yield return null; CheckFillGeometry(panel); Capture(camera,target,"Loading-Start.png");
                    Progress(panel,1,"加载完成",0); yield return null; CheckFillGeometry(panel); Capture(camera,target,"Loading-Complete.png");
                    panel.ShowRemoteContentFailure("资源下载失败，请检查网络后重试",()=>retry++,()=>exit++);
                    var detail=(TMP_Text)bindings.FindProperty("detailText").objectReferenceValue;
                    if(!detail.gameObject.activeSelf || string.IsNullOrWhiteSpace(detail.text)) throw new Exception("Failure explanation must be visible.");
                    var actions=(GameObject)bindings.FindProperty("failureActionsRoot").objectReferenceValue;
                    if(!actions.activeSelf) throw new Exception("Authored failure actions not shown.");
                    ((Button)bindings.FindProperty("retryButton").objectReferenceValue).onClick.Invoke();
                    ((Button)bindings.FindProperty("exitButton").objectReferenceValue).onClick.Invoke();
                    if(retry!=1 || exit!=1) throw new Exception("Retry/exit callbacks not bound to authored buttons.");
                    yield return null; Capture(camera,target,"Loading-Failure.png");
                    panel.ClearFailureState(); Progress(panel,.25f,"重新准备故事资源",2);
                    if(actions.activeSelf || detail.gameObject.activeSelf || !((GameObject)bindings.FindProperty("loadingIcon").objectReferenceValue).activeSelf) throw new Exception("Failure state did not reset cleanly.");
                }
                camera.targetTexture=null; target.Release(); UnityEngine.Object.DestroyImmediate(target); target=null;
            }
            File.WriteAllText(Path.Combine(Output,"validation.txt"),"PASS: saved prefab reloaded; no missing scripts; all existing progress references and authored failure actions present; 0/63/100% views and fill mesh bounds checked; fill sprite has zero padding; long failure message visible; retry/exit callbacks invoke once; clearing failure restores loading; normal task-count diagnostics hidden; visible labels and loading controls within canvas at 1920x1080, 1920x866, 1440x1080 and 1280x720. Edit-mode presentation checked; real network download not performed.\n");
        }
        finally { if(camera!=null) camera.targetTexture=null; if(target!=null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); } PrefabUtility.UnloadPrefabContents(root); }
    }
    static void Progress(LoadingProgressPanel panel,float value,string name,int count) => typeof(LoadingProgressPanel).GetMethod("UpdateProgress",Private).Invoke(panel,new object[]{value,name,value,count});
    static void CheckFillGeometry(LoadingProgressPanel panel)
    {
        Canvas.ForceUpdateCanvases();
        var fill=Need(Need(panel.transform,"ProgressBar"),"Fill").GetComponent<Image>();
        if(fill.sprite==null || UnityEngine.Sprites.DataUtility.GetPadding(fill.sprite)!=Vector4.zero)
            throw new Exception("Progress fill requires a sprite without transparent padding.");
        var mesh=fill.canvasRenderer.GetMesh();
        if(mesh==null) throw new Exception("Progress fill mesh is missing.");
        try
        {
            if(fill.fillAmount==0)
            {
                if(mesh.vertexCount!=0) throw new Exception("Zero progress must draw no fill.");
                return;
            }
            if(mesh.vertexCount==0) throw new Exception("Progress fill mesh is missing.");
            var bounds=mesh.bounds; var rect=fill.GetPixelAdjustedRect();
            float right=rect.xMin+rect.width*fill.fillAmount;
            if(Mathf.Abs(bounds.min.x-rect.xMin)>.1f || Mathf.Abs(bounds.max.x-right)>.1f ||
               Mathf.Abs(bounds.min.y-rect.yMin)>.1f || Mathf.Abs(bounds.max.y-rect.yMax)>.1f)
                throw new Exception("Progress fill mesh does not cover the expected track area.");
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }
    static void CheckBounds(GameObject root,LoadingProgressPanel panel)
    {
        var rect=(RectTransform)root.transform; var corners=new Vector3[4];
        foreach(var text in panel.GetComponentsInChildren<TMP_Text>(true).Where(t=>t.gameObject.activeInHierarchy))
        {
            foreach(char c in text.text.Where(c=>!char.IsWhiteSpace(c)))
                if(text.font==null || !text.font.HasCharacter(c)) throw new Exception("Missing glyph "+c+" in "+text.name);
            text.rectTransform.GetWorldCorners(corners);
            if(corners.Any(c=>!rect.rect.Contains((Vector2)rect.InverseTransformPoint(c)))) throw new Exception("Text outside canvas: "+text.name);
        }
        var bar=Need(panel.transform,"ProgressBar"); ((RectTransform)bar).GetWorldCorners(corners);
        if(corners.Any(c=>!rect.rect.Contains((Vector2)rect.InverseTransformPoint(c)))) throw new Exception("Progress bar outside canvas.");
    }
    static void Capture(Camera camera,RenderTexture target,string file)
    {
        Canvas.ForceUpdateCanvases(); camera.Render(); var previous=RenderTexture.active; Texture2D pixels=null;
        try { RenderTexture.active=target; pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false); pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0); pixels.Apply(); File.WriteAllBytes(Path.Combine(Output,file),pixels.EncodeToPNG()); }
        finally { RenderTexture.active=previous; if(pixels!=null) UnityEngine.Object.DestroyImmediate(pixels); }
    }
}
#endif
