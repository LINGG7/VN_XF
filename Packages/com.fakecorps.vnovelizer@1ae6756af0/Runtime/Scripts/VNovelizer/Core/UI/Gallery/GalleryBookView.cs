using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Animation and scaling for the authored scrapbook hierarchy in GalleryPanel.</summary>
public class GalleryBookView : MonoBehaviour
{
    [SerializeField] RectTransform layout;
    [SerializeField] RectTransform leftLeaf;
    [SerializeField] GameObject leftPaper;
    [SerializeField] GameObject leftBinding;
    [SerializeField] GameObject cover;
    [SerializeField] CanvasGroup content;
    [SerializeField] CanvasGroup slotVisibility;
    [SerializeField] Material pageTurnBlur;
    [SerializeField] GameObject inputBlocker;
    [SerializeField] RectTransform turningLeaf;
    [SerializeField] CanvasGroup turningPhotos;
    [SerializeField] CanvasGroup turningBackPhotos;
    [SerializeField] Image turningShade;
    [SerializeField] SceneSlot[] turningSlots;
    [SerializeField] SceneSlot[] turningBackSlots;
    [SerializeField] GameObject turningUnderlay;
    [SerializeField] SceneSlot[] turningUnderSlots;
    [Header("Spine in 1672 x 941 artwork coordinates (top-left origin)")]
    [SerializeField] Vector2 spineTop = new Vector2(954, 57);
    [SerializeField] Vector2 spineBottom = new Vector2(1008, 870);
    [SerializeField] GalleryBookArtwork rightPaper;
    [SerializeField] GalleryBookArtwork turningPaper;
    [SerializeField] GalleryBookArtwork turningPaperShade;
    bool restPoseCaptured;
    RectTransform rightLeaf;
    GameObject rightBinding;
    Vector3 rightRestPosition;
    Quaternion rightRestRotation;
    Vector3 turningRestPosition;
    Quaternion turningRestRotation;
    readonly List<Graphic> blurredPages = new List<Graphic>();
    readonly List<Material> originalPageMaterials = new List<Material>();
    Material activePageBlur;
    bool turnPresentationActive;
    float originalSlotAlpha;
    bool originalSlotInteraction;
    bool originalSlotRaycasts;
    CanvasGroup turnSlotVisibility;
    GalleryBookArtwork.CurlGeometry forwardCurl;
    GalleryBookArtwork.CurlGeometry backwardCurl;
    GalleryBookArtwork.CurlGeometry turnContentCurl;
    RenderTexture turnSourceTexture, turnDestinationTexture;
    Canvas turnCaptureCanvas;
    Camera turnCaptureCamera;
    Texture turnOriginalLeftTexture, turnOriginalRightTexture;
    Vector2[] turnOriginalLeftUV, turnOriginalRightUV;
    bool turnForward, turnDestinationReady;
    Material closeContentBlur;
    RenderTexture closeContentTexture;
    GalleryBookArtwork closeLeftContent;
    GalleryBookArtwork closeRightContent;
    Camera closeCaptureCamera;
    Canvas closeCaptureCanvas;
    float closeOriginalAlpha;
    RectTransform categoryFan;
    readonly List<RectTransform> categoryLeaves = new List<RectTransform>();
    readonly List<GalleryBookArtwork> categoryFronts = new List<GalleryBookArtwork>();
    readonly List<GalleryBookArtwork> categoryBacks = new List<GalleryBookArtwork>();
    GalleryBookArtwork.CurlGeometry categoryPaperCurl, categoryContentCurl;
    Material categoryPaperMaterial, categoryContentMaterial;
    RenderTexture categoryContentTexture;
    [SerializeField] GameObject blankLeafPrefab;
    RectTransform categoryFanPool;
    readonly List<RectTransform> pooledCategoryLeaves = new List<RectTransform>();
    readonly List<GalleryBookArtwork> pooledCategoryFronts = new List<GalleryBookArtwork>();
    readonly List<GalleryBookArtwork> pooledCategoryBacks = new List<GalleryBookArtwork>();
    readonly float[] categoryDrawDepth = new float[6];
    RenderTexture categoryBlankTexture;
    GalleryBookArtwork.CurlGeometry cachedCategoryPaperCurl,cachedCategoryContentCurl;
    [SerializeField, Range(4,40)] float coverThickness = 22f;
    GalleryBookArtwork rigidCoverEdge, rigidCoverBacking;
    Material rigidCoverEdgeMaterial;
    Vector3 rigidCoverOriginalPosition;
    Vector2[] rigidCoverInnerOutline, rigidCoverOuterOutline;
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text subtitle;
    [SerializeField, Min(.2f)] float pageTurnDuration = 1.2f;
    [SerializeField, Min(.2f)] float closeDuration = 1.25f;
    [SerializeField, Min(.2f)] float openDuration = 1.35f;
    public bool IsAnimating { get; private set; }
    public Vector2 SpineTop => spineTop;
    public Vector2 SpineBottom => spineBottom;
    public Vector3 SpineAxis => new Vector3(spineTop.x - spineBottom.x, spineBottom.y - spineTop.y, 0).normalized;

    Vector3 SpinePoint => new Vector3(layout.rect.xMin + spineTop.x, layout.rect.yMax - spineTop.y, 0);

    void CaptureRestPose()
    {
        if (restPoseCaptured) return;
        if (rightPaper != null)
        {
            rightLeaf = rightPaper.transform.parent as RectTransform;
            rightBinding = rightLeaf.Find("BookBinding")?.gameObject;
            rightRestPosition = rightLeaf.localPosition;
            rightRestRotation = rightLeaf.localRotation;
        }
        if (turningLeaf != null) { turningRestPosition = turningLeaf.localPosition; turningRestRotation = turningLeaf.localRotation; }
        restPoseCaptured = true;
    }

    public void RebindSpineRestPose()
    {
        forwardCurl = backwardCurl = null;
        restPoseCaptured = false;
        CaptureRestPose();
    }

    void RotateAroundSpine(RectTransform leaf, float angle, Vector3 restPosition, Quaternion restRotation)
    {
        Quaternion rotation = Quaternion.AngleAxis(angle, SpineAxis);
        leaf.localPosition = SpinePoint + rotation * (restPosition - SpinePoint);
        leaf.localRotation = rotation * restRotation;
        leaf.localScale = Vector3.one;
    }

    public static Vector2 ReflectDesignPoint(Vector2 point, Vector2 top, Vector2 bottom)
    {
        Vector3 axis = new Vector3(top.x - bottom.x, bottom.y - top.y, 0).normalized;
        Vector3 origin = new Vector3(top.x, -top.y, 0);
        Vector3 reflected = origin + Quaternion.AngleAxis(180, axis) * (new Vector3(point.x, -point.y, 0) - origin);
        return new Vector2(reflected.x, -reflected.y);
    }

    void ConfigureTurningSurface(bool forward)
    {
        if (turningPaper == null) return;
        var left = leftPaper != null ? leftPaper.GetComponent<GalleryBookArtwork>() : null;
        var source = forward ? rightPaper : left;
        var destination = forward ? left : rightPaper;
        if (source == null || destination == null) return;
        ConfigureFace(turningPaper, source, false);
        ConfigureFace(turningPaperShade, destination, true);
        if (forward && forwardCurl == null) forwardCurl = GalleryBookArtwork.CreateCurlGeometry(source, destination, spineTop, spineBottom, true);
        if (!forward && backwardCurl == null) backwardCurl = GalleryBookArtwork.CreateCurlGeometry(source, destination, spineTop, spineBottom, false);
    }

    void ConfigureFace(GalleryBookArtwork face, GalleryBookArtwork source, bool backside)
    {
        if (face == null) return;
        if (face.artwork != source.artwork || face.outline != source.outline || face.artworkUVs != source.artworkUVs)
        {
            face.artwork = source.artwork; face.outline = source.outline; face.artworkUVs = source.artworkUVs;
            face.SetMaterialDirty();
        }
        face.color = Color.white;
        SetTurningSurfacePose(face.rectTransform, backside);
    }

    void SetTurningSurfacePose(RectTransform surface, bool backside)
    {
        Quaternion reflection = backside ? Quaternion.AngleAxis(180, SpineAxis) : Quaternion.identity;
        Vector3 origin = new Vector3(spineTop.x, -spineTop.y, 0);
        surface.anchoredPosition3D = origin + reflection * -origin;
        surface.localRotation = reflection;
        surface.localScale = Vector3.one;
    }

    void CopyTurningPhotoPose(SceneSlot source, SceneSlot destination, bool backside)
    {
        var from = (RectTransform)source.transform;
        var to = (RectTransform)destination.transform;
        Vector3 position = layout.InverseTransformPoint(from.position);
        Quaternion rotation = Quaternion.Inverse(layout.rotation) * from.rotation;
        if (backside)
        {
            Quaternion reflect = Quaternion.AngleAxis(180, SpineAxis);
            position = SpinePoint + reflect * (position - SpinePoint);
            rotation = reflect * rotation;
        }
        to.anchorMin = to.anchorMax = new Vector2(0, 1); to.pivot = from.pivot;
        to.sizeDelta = from.rect.size;
        to.anchoredPosition3D = position - new Vector3(layout.rect.xMin, layout.rect.yMax, 0);
        to.localRotation = rotation; to.localScale = from.localScale;
    }

    void OnEnable() { Fit(); ResetPose(); if(Application.isPlaying)WarmCategoryPool(); }
    void OnRectTransformDimensionsChange() { Fit(); }
    void Fit()
    {
        if (layout == null) return;
        var rect = ((RectTransform)transform).rect;
        if (rect.width <= 0 || rect.height <= 0) return;
        float scale = Mathf.Max(.001f, Mathf.Min(rect.width / 1672f, rect.height / 941f));
        layout.localScale = Vector3.one * scale;

        // Keep the complete book and its controls in proportion, while extending
        // the independent desk layer to cover the viewport at any aspect ratio.
        var desk = layout.Find("Desk")?.GetComponent<RawImage>();
        if (desk == null || desk.texture == null) return;
        var background = desk.rectTransform;
        background.anchorMin = background.anchorMax = background.pivot = new Vector2(.5f, .5f);
        background.anchoredPosition = Vector2.zero;
        background.sizeDelta = rect.size / scale;
        float textureAspect = (float)desk.texture.width / desk.texture.height;
        float screenAspect = rect.width / rect.height;
        if (screenAspect >= textureAspect)
        {
            float height = textureAspect / screenAspect;
            desk.uvRect = new Rect(0, (1 - height) * .5f, 1, height);
        }
        else
        {
            float width = screenAspect / textureAspect;
            desk.uvRect = new Rect((1 - width) * .5f, 0, width, 1);
        }
    }

    public void SetCategory(GalleryPanel.GalleryPage page)
    {
        if (title != null) title.text = page == GalleryPanel.GalleryPage.Scene ? "场景回顾" :
            page == GalleryPanel.GalleryPage.Ending ? "结局回顾" : page == GalleryPanel.GalleryPage.Music ? "音乐鉴赏" : "画面回顾";
        if (subtitle != null) subtitle.text = page == GalleryPanel.GalleryPage.Scene ? "SCENE GALLERY" :
            page == GalleryPanel.GalleryPage.Ending ? "ENDING GALLERY" : page == GalleryPanel.GalleryPage.Music ? "MUSIC GALLERY" : "CG GALLERY";
    }

    public bool TurnPage(bool forward, SceneSlot[] visibleSlots, Action commit)
    {
        if (IsAnimating || !isActiveAndEnabled || turningLeaf == null) return false;
        PrepareTurnVisuals(forward, visibleSlots);
        StartCoroutine(Turn(forward, visibleSlots, commit));
        return true;
    }

    public bool TurnContentPage(bool forward, CanvasGroup photos, Action commit)
    {
        if (IsAnimating || !isActiveAndEnabled || turningLeaf == null) return false;
        PrepareTurnVisuals(forward, null, photos);
        StartCoroutine(Turn(forward, null, commit));
        return true;
    }

    public void PrepareTurnVisuals(bool forward, SceneSlot[] visibleSlots, CanvasGroup photos = null)
    {
        CaptureRestPose();
        EndTurnPresentation();
        RotateAroundSpine(turningLeaf, 0, turningRestPosition, turningRestRotation);
        ConfigureTurningSurface(forward);
        BeginTurnPresentation(forward, photos);
        if (visibleSlots == null) return;
        if (turningUnderlay != null)
        {
            int[] stationary = forward ? new[] { 0, 1, 4, 5 } : new[] { 2, 3, 6, 7 };
            for (int i = 0; i < turningUnderSlots.Length; i++)
            {
                var source = visibleSlots[stationary[i]];
                source.CopyAlbumVisualTo(turningUnderSlots[i]);
                var from = (RectTransform)source.transform;
                var to = (RectTransform)turningUnderSlots[i].transform;
                to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax; to.pivot = from.pivot;
                to.sizeDelta = from.sizeDelta; to.anchoredPosition = from.anchoredPosition; to.localRotation = from.localRotation;
            }
            turningUnderlay.SetActive(false);
        }
        int[] indexes = forward ? new[] { 2, 3, 6, 7 } : new[] { 0, 1, 4, 5 };
        for (int i = 0; i < turningSlots.Length && i < indexes.Length; i++)
        {
            var source = visibleSlots[indexes[i]];
            source.CopyAlbumVisualTo(turningSlots[i]);
            CopyTurningPhotoPose(source, turningSlots[i], false);
        }
        if (turningBackPhotos != null) turningBackPhotos.alpha = 0;
    }

    public void RefreshTurningBack(bool forward, SceneSlot[] visibleSlots)
    {
        CaptureTurningDestination(forward);
        if (turningBackSlots == null) return;
        int[] indexes = forward ? new[] { 0, 1, 4, 5 } : new[] { 2, 3, 6, 7 };
        for (int i = 0; i < turningBackSlots.Length && i < indexes.Length; i++)
        {
            visibleSlots[indexes[i]].CopyAlbumVisualTo(turningBackSlots[i]);
            CopyTurningPhotoPose(visibleSlots[indexes[i]], turningBackSlots[i], true);
        }
    }

    public void HideTurningDestination(bool forward, SceneSlot[] visibleSlots)
    {
        // Page data may activate different slots at the midpoint. Their parent
        // stays hidden, so sparse destination pages retain their own active state.
        HideTurnPhotos();
    }

    void BeginTurnPresentation(bool forward, CanvasGroup photos = null)
    {
        turnPresentationActive = true;
        turnForward = forward;
        turnSlotVisibility = photos != null ? photos : slotVisibility;
        if (turnSlotVisibility != null)
        {
            originalSlotAlpha = turnSlotVisibility.alpha;
            originalSlotInteraction = turnSlotVisibility.interactable;
            originalSlotRaycasts = turnSlotVisibility.blocksRaycasts;
            // Preserve the real locked/unlocked visuals before hiding the live
            // controls. Only two captures are needed for the entire animation.
            if (pageTurnBlur != null) BeginTurnContent();
            turnSlotVisibility.alpha = 0;
            turnSlotVisibility.interactable = false;
            turnSlotVisibility.blocksRaycasts = false;
        }
        if (pageTurnBlur != null)
        {
            // Each transition owns its strength; the shared asset stays unchanged.
            activePageBlur = new Material(pageTurnBlur) { hideFlags = HideFlags.HideAndDontSave };
            activePageBlur.SetFloat("_BlurRadius", 0);
            // Each curved triangle selects its own visible side. A global
            // halfway texture switch cannot represent a sheet with a curled tip.
            activePageBlur.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            BlurPage(leftPaper != null ? leftPaper.GetComponent<GalleryBookArtwork>() : null);
            BlurPage(rightPaper);
            BlurPage(turningPaper);
            BlurPage(turningPaperShade);
        }
        HideTurnPhotos();
    }

    void BeginTurnContent()
    {
        var left = leftPaper != null ? leftPaper.GetComponent<GalleryBookArtwork>() : null;
        if (left == null || rightPaper == null) return;
        turnOriginalLeftTexture = left.artwork; turnOriginalLeftUV = left.artworkUVs;
        turnOriginalRightTexture = rightPaper.artwork; turnOriginalRightUV = rightPaper.artworkUVs;
        CreateContentCapture("Gallery page capture", out turnCaptureCanvas, out turnCaptureCamera);
        // Composite paper and content once. Each curved face then has one opaque
        // texture, so front/back content cannot bleed through the rolled edge.
        CopyCapturePaper(left); CopyCapturePaper(rightPaper);
        turnSourceTexture = CreateContentTexture("Gallery source page");
        turnDestinationTexture = CreateContentTexture("Gallery destination page");
        CaptureContentGroup(turnSlotVisibility, originalSlotAlpha, turnCaptureCanvas, turnCaptureCamera, turnSourceTexture);
        turnDestinationReady = false;
        var front = turnForward ? rightPaper : left;
        var back = turnForward ? left : rightPaper;
        turnContentCurl = GalleryBookArtwork.CreateCurlGeometry(front.rectTransform.rect,
            front.outline, front.outline, back.outline, back.outline, spineTop, spineBottom, turnForward);
        ApplyTurnContent();
    }

    void CopyCapturePaper(GalleryBookArtwork source)
    {
        var node = new GameObject("Captured paper", typeof(RectTransform), typeof(CanvasRenderer), typeof(GalleryBookArtwork));
        node.hideFlags = HideFlags.HideAndDontSave; node.layer = 5;
        var rect = (RectTransform)node.transform;
        rect.SetParent(turnCaptureCanvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = source.rectTransform.pivot; rect.sizeDelta = source.rectTransform.rect.size;
        rect.localPosition = layout.InverseTransformPoint(source.transform.position);
        rect.localRotation = Quaternion.Inverse(layout.rotation) * source.transform.rotation;
        rect.localScale = RelativeLayoutScale(source.transform);
        var graphic = node.GetComponent<GalleryBookArtwork>();
        graphic.artwork = source.artwork; graphic.outline = source.outline; graphic.artworkUVs = source.artworkUVs;
        graphic.color = source.color; graphic.material = source.material; graphic.raycastTarget = false;
    }

    public void CaptureTurningDestination(bool forward)
    {
        if (turnSourceTexture == null || turnSlotVisibility == null) return;
        CaptureContentGroup(turnSlotVisibility, originalSlotAlpha, turnCaptureCanvas, turnCaptureCamera, turnDestinationTexture);
        turnForward = forward; turnDestinationReady = true;
        ApplyTurnContent();
    }

    void ApplyTurnContent()
    {
        if (turnSourceTexture == null) return;
        var destination = turnDestinationReady ? turnDestinationTexture : turnSourceTexture;
        var left = leftPaper.GetComponent<GalleryBookArtwork>();
        SetPageCapture(left, turnForward ? turnSourceTexture : destination);
        SetPageCapture(rightPaper, turnForward ? destination : turnSourceTexture);
        SetPageCapture(turningPaper, turnSourceTexture);
        SetPageCapture(turningPaperShade, destination);
    }

    static void SetPageCapture(GalleryBookArtwork page, Texture texture)
    {
        if (page == null) return;
        if (page.artwork == texture && page.artworkUVs == page.outline) return;
        page.artwork = texture; page.artworkUVs = page.outline;
        page.SetAllDirty();
    }

    void EndTurnContent()
    {
        if (turnCaptureCanvas == null && turnSourceTexture == null) return;
        var left = leftPaper.GetComponent<GalleryBookArtwork>();
        left.artwork = turnOriginalLeftTexture; left.artworkUVs = turnOriginalLeftUV; left.SetAllDirty();
        rightPaper.artwork = turnOriginalRightTexture; rightPaper.artworkUVs = turnOriginalRightUV; rightPaper.SetAllDirty();
        // Restore face references before releasing the transient textures.
        ConfigureTurningSurface(turnForward);
        if (turnCaptureCamera != null) { turnCaptureCamera.targetTexture = null; ReleaseCloseObject(turnCaptureCamera.gameObject); }
        if (turnCaptureCanvas != null) ReleaseCloseObject(turnCaptureCanvas.gameObject);
        if (turnSourceTexture != null) { turnSourceTexture.Release(); ReleaseCloseObject(turnSourceTexture); }
        if (turnDestinationTexture != null) { turnDestinationTexture.Release(); ReleaseCloseObject(turnDestinationTexture); }
        turnCaptureCanvas = null; turnCaptureCamera = null;
        turnSourceTexture = turnDestinationTexture = null; turnContentCurl = null;
        turnOriginalLeftTexture = turnOriginalRightTexture = null;
        turnOriginalLeftUV = turnOriginalRightUV = null; turnDestinationReady = false;
    }

    void BlurPage(Graphic page)
    {
        if (page == null || blurredPages.Contains(page)) return;
        blurredPages.Add(page);
        originalPageMaterials.Add(page.material);
        page.material = activePageBlur;
    }

    void HideTurnPhotos()
    {
        if (turningPhotos != null) turningPhotos.alpha = 0;
        if (turningBackPhotos != null) turningBackPhotos.alpha = 0;
        if (turningUnderlay != null) turningUnderlay.SetActive(false);
    }

    void EndTurnPresentation()
    {
        if (!turnPresentationActive) return;
        EndTurnContent();
        for (int i = 0; i < blurredPages.Count; i++)
            if (blurredPages[i] != null) blurredPages[i].material = originalPageMaterials[i];
        blurredPages.Clear();
        originalPageMaterials.Clear();
        if (activePageBlur != null)
        {
            if (Application.isPlaying) Destroy(activePageBlur);
            else DestroyImmediate(activePageBlur);
            activePageBlur = null;
        }
        if (turnSlotVisibility != null)
        {
            turnSlotVisibility.alpha = originalSlotAlpha;
            turnSlotVisibility.interactable = originalSlotInteraction;
            turnSlotVisibility.blocksRaycasts = originalSlotRaycasts;
        }
        turnSlotVisibility = null;
        turnPresentationActive = false;
    }

    public void FinishTurnVisuals()
    {
        if (turningPaper != null) turningPaper.ClearCurl();
        if (turningPaperShade != null) turningPaperShade.ClearCurl();
        if (turningUnderlay != null) turningUnderlay.SetActive(false);
        if (turningLeaf != null) turningLeaf.gameObject.SetActive(false);
        EndTurnPresentation();
    }

    IEnumerator Turn(bool forward, SceneSlot[] visibleSlots, Action commit)
    {
        SetBusy(true);
        try
        {
            // The reverse side becomes visible locally before the whole leaf
            // reaches 90 degrees. Prepare destination data while live controls
            // are hidden, then capture it before displaying any curved frame.
            commit?.Invoke();
            CaptureTurningDestination(forward);
            turningLeaf.gameObject.SetActive(true);
            float elapsed = 0;
            while (elapsed < pageTurnDuration)
            {
                float t = Mathf.Clamp01(elapsed / pageTurnDuration);
                SetTurnPose(t, forward);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            SetTurnPose(1, forward);
        }
        finally
        {
            FinishTurnVisuals();
            SetBusy(false);
        }
    }

    // Also used by the editor preview to inspect the actual animation geometry.
    public void SetTurnPose(float progress, bool forward)
    {
        if (activePageBlur != null)
        {
            // Fade in over the first 30%, hold through the middle, then fade out
            // before landing. Both endpoints have the original crisp paper.
            float fadeIn = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / .3f));
            float fadeOut = Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - progress) / .3f));
            float radius = pageTurnBlur.GetFloat("_BlurRadius") * fadeIn * fadeOut;
            activePageBlur.SetFloat("_BlurRadius", radius);
            activePageBlur.SetFloat("_BlurMipBias", turnSourceTexture != null ?
                Mathf.Max(0, Mathf.Log(Mathf.Max(1, radius * .35f), 2)) : 0);
        }
        float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress));
        CaptureRestPose();
        ConfigureTurningSurface(forward);
        ApplyTurnContent();
        RotateAroundSpine(turningLeaf, (forward ? 180 : -180) * t, turningRestPosition, turningRestRotation);
        var geometry = turnContentCurl ?? (forward ? forwardCurl : backwardCurl);
        if (turningPaper != null) turningPaper.SetCurl(geometry, t, false);
        if (turningPaperShade != null) turningPaperShade.SetCurl(geometry, t, true);
        if (activePageBlur != null && geometry != null)
        {
            float theta = Mathf.PI * t;
            float light;
            Vector3 tip = GalleryBookArtwork.CurlPoint(geometry,
                geometry.hinge - geometry.axis * (geometry.height * .5f) + geometry.outward * geometry.width, t, out light);
            Vector3 projectedTip = Quaternion.AngleAxis((forward ? 180 : -180) * t, SpineAxis) *
                (tip - new Vector3(geometry.hinge.x, geometry.hinge.y, 0));
            float edge = Vector3.Dot(projectedTip, geometry.outward);
            Vector2 axis = new Vector2(SpineAxis.y, -SpineAxis.x);
            activePageBlur.SetVector("_CurlShadowAxis", new Vector4(axis.x, axis.y, geometry.hinge.x, geometry.hinge.y));
            activePageBlur.SetVector("_CurlShadow", new Vector4(edge * (forward ? 1 : -1),
                Mathf.Lerp(24, 100, Mathf.Sin(theta)), .22f * Mathf.Sin(theta), 0));
        }
        HideTurnPhotos();
        if (turningShade != null) turningShade.color = Color.clear;
    }

    public bool SwitchCategory(Action commit)
    {
        if (IsAnimating || !isActiveAndEnabled || rightPaper == null) return false;
        StartCoroutine(CloseAndOpen(commit));
        return true;
    }

    IEnumerator CloseAndOpen(Action commit)
    {
        SetBusy(true);
        try
        {
            float elapsed = 0;
            while (elapsed < closeDuration)
            {
                SetClosePose(Mathf.SmoothStep(0, 1, elapsed / closeDuration));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            SetClosePose(1);
            commit?.Invoke();
            // Keep a short, readable closed-book beat; unaffected by a paused game's time scale.
            float pause = 0;
            while (pause < .12f) { pause += Time.unscaledDeltaTime; yield return null; }
            // Capture the destination only after its page has been populated.
            if (closeContentTexture != null) CaptureCloseContent();
            elapsed = 0;
            while (elapsed < openDuration)
            {
                SetClosePose(1 - Mathf.SmoothStep(0, 1, elapsed / openDuration));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }
        finally
        {
            SetClosePose(0);
            SetBusy(false);
        }
    }

    public void SetClosePose(float closed)
    {
        CaptureRestPose();
        closed = Mathf.Clamp01(closed);
        float paperProgress = CategoryPaperProgress(closed);
        float coverProgress = CategoryCoverProgress(closed);
        if (closed > 0) BeginRigidCover();
        // Finish the soft sheets first, then rotate the complete rigid board.
        // Reversing this timeline opens the board before releasing the sheets.
        if (rightLeaf != null) RotateAroundSpine(rightLeaf, 180 * coverProgress, rightRestPosition, rightRestRotation);
        if (rightPaper != null) rightPaper.gameObject.SetActive(coverProgress < .5f);
        if (rightBinding != null) rightBinding.SetActive(coverProgress < .5f);
        if (cover != null) cover.SetActive(coverProgress >= .5f);
        if (rigidCoverBacking != null) rigidCoverBacking.gameObject.SetActive(coverProgress < .5f);
        UpdateRigidCoverEdge(coverProgress);
        if (closed > 0 && content != null && pageTurnBlur != null)
        {
            if (closeContentTexture == null) BeginCloseContent();
            float radius = 18 * Mathf.SmoothStep(0, 1, paperProgress / .55f);
            closeContentBlur.SetFloat("_BlurRadius", radius);
            closeContentBlur.SetFloat("_BlurMipBias", Mathf.Max(0, Mathf.Log(Mathf.Max(1, radius * .5f), 2)));
            if (closeRightContent != null) closeRightContent.gameObject.SetActive(coverProgress < .5f);
            // Once the first sheet has passed, its old contents must not remain
            // visible underneath the later blank sheets. Reverse on opening.
            float retainedAlpha = closeOriginalAlpha * (1 - Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(.35f, .7f, CategoryLeafPhase(paperProgress, 0))));
            if (closeLeftContent != null) closeLeftContent.color = new Color(1, 1, 1, retainedAlpha);
            if (closeRightContent != null) closeRightContent.color = new Color(1, 1, 1, retainedAlpha);
            if (categoryFan == null) BeginCategoryFan();
            UpdateCategoryFan(paperProgress);
            content.alpha = 0;
        }
        else
        {
            EndCloseContent();
            EndRigidCover();
            if (content != null) content.alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(closed / .35f));
        }
    }

    void BeginRigidCover()
    {
        if (rigidCoverEdge != null || cover == null || rightLeaf == null) return;
        var shell = cover.transform.Find("SpineAlignedCover")?.GetComponent<GalleryBookArtwork>();
        if (shell == null) return;
        var liner = rightBinding != null ? rightBinding.GetComponent<GalleryBookArtwork>() : rightPaper;
        if (liner == null) liner = rightPaper;
        rigidCoverInnerOutline = liner.outline;
        rigidCoverOuterOutline = shell.outline;
        rigidCoverOriginalPosition = ((RectTransform)cover.transform).anchoredPosition3D;
        rigidCoverEdgeMaterial = new Material(pageTurnBlur != null ? pageTurnBlur : shell.material) { hideFlags = HideFlags.HideAndDontSave };
        rigidCoverEdgeMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
        rigidCoverEdgeMaterial.SetFloat("_BlurRadius", 0); rigidCoverEdgeMaterial.SetFloat("_BlurMipBias", 0);
        rigidCoverEdge = CreateRigidBoardGraphic("Rigid cover bevel and board core", liner);
        rigidCoverEdge.material = rigidCoverEdgeMaterial; rigidCoverEdge.SetRigidEdge(coverThickness);
        rigidCoverEdge.transform.SetAsLastSibling();
        // The painted spread has different left/right perspective contours.
        // Its open liner must follow the existing right binding, not the
        // reflected closed-cover contour, which protrudes beyond the page.
        rigidCoverBacking = CreateRigidBoardGraphic("Rigid cover inner leather rim", liner);
        rigidCoverBacking.color = new Color(.055f,.075f,.095f,1);
        rigidCoverBacking.transform.SetAsFirstSibling();
        // Separate outer leather from the inner liner with a real 3D board edge.
        ((RectTransform)cover.transform).anchoredPosition3D = rigidCoverOriginalPosition + Vector3.forward * coverThickness;
    }

    void UpdateRigidCoverEdge(float progress)
    {
        if (rigidCoverEdge == null) return;
        var outline = progress < .5f ? rigidCoverInnerOutline : rigidCoverOuterOutline;
        if (rigidCoverEdge.outline != outline)
        {
            rigidCoverEdge.outline = outline;rigidCoverEdge.SetVerticesDirty();
        }
        rigidCoverEdge.gameObject.SetActive(progress > .001f);
    }

    GalleryBookArtwork CreateRigidBoardGraphic(string nodeName, GalleryBookArtwork source)
    {
        var node = new GameObject(nodeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(GalleryBookArtwork));
        node.hideFlags = HideFlags.HideAndDontSave; node.layer = 5;
        var rect = (RectTransform)node.transform;rect.SetParent(rightLeaf,false);
        rect.anchorMin = rect.anchorMax = new Vector2(0,1);rect.pivot = source.rectTransform.pivot;
        rect.sizeDelta = source.rectTransform.rect.size;
        rect.localPosition = rightLeaf.InverseTransformPoint(source.transform.position);
        rect.localRotation = Quaternion.Inverse(rightLeaf.rotation) * source.transform.rotation;
        Vector3 a = source.transform.lossyScale,b = rightLeaf.lossyScale;
        rect.localScale = new Vector3(a.x/b.x,a.y/b.y,a.z/b.z);
        var graphic = node.GetComponent<GalleryBookArtwork>();
        graphic.outline = source.outline;graphic.color = Color.white;graphic.raycastTarget = false;
        return graphic;
    }

    void EndRigidCover()
    {
        if (rigidCoverEdge == null && rigidCoverBacking == null) return;
        if (cover != null) ((RectTransform)cover.transform).anchoredPosition3D = rigidCoverOriginalPosition;
        if (rigidCoverEdge != null) { rigidCoverEdge.gameObject.SetActive(false);ReleaseCloseObject(rigidCoverEdge.gameObject); }
        if (rigidCoverBacking != null) { rigidCoverBacking.gameObject.SetActive(false);ReleaseCloseObject(rigidCoverBacking.gameObject); }
        if (rigidCoverEdgeMaterial != null) ReleaseCloseObject(rigidCoverEdgeMaterial);
        rigidCoverEdge = rigidCoverBacking = null;rigidCoverEdgeMaterial = null;
        rigidCoverInnerOutline = rigidCoverOuterOutline = null;
    }

    internal static float CategoryPaperProgress(float closed) => Mathf.Clamp01(closed / .64f);
    internal static float CategoryCoverProgress(float closed)
    {
        // Last sheet finishes at (.72 + 5 * .04) * .64 = .5888.
        // Start the board there, with only a short acceleration ramp.
        float t = Mathf.InverseLerp(.1f, 1, closed);
        const float ramp = .04f;
        return t < ramp ? t * t / (2 * ramp * (1 - ramp * .5f)) :
            (t - ramp * .5f) / (1 - ramp * .5f);
    }

    void BeginCloseContent()
    {
        closeOriginalAlpha = content.alpha;
        closeContentTexture = CreateContentTexture("Gallery category content",1024);
        closeContentBlur = new Material(pageTurnBlur) { hideFlags = HideFlags.HideAndDontSave };
        closeContentBlur.SetFloat("_BlurRadius", 0);
        closeContentBlur.SetFloat("_FastBlur",1);
        CreateContentCapture("Gallery category capture", out closeCaptureCanvas, out closeCaptureCamera);
        CreateFlatCapturePaper(leftPaper.GetComponent<GalleryBookArtwork>());
        CreateFlatCapturePaper(rightPaper);
        CaptureCloseContent();
        closeLeftContent = CreateCloseContent(leftPaper.GetComponent<GalleryBookArtwork>());
        closeRightContent = CreateCloseContent(rightPaper);
    }

    // A deterministic cascade: each sheet starts 4% later than the previous
    // one. Reversing the same schedule opens the stack continuously.
    internal static float CategoryLeafPhase(float closed, int index)
    {
        return Mathf.SmoothStep(0, 1, Mathf.Clamp01((closed - index * .04f) / .72f));
    }

    void BeginCategoryFan()
    {
        if (turningLeaf == null || turningPaper == null || turningPaperShade == null) return;
        var left = leftPaper.GetComponent<GalleryBookArtwork>();
        WarmCategoryPool();categoryFan=categoryFanPool;
        categoryLeaves.AddRange(pooledCategoryLeaves);categoryFronts.AddRange(pooledCategoryFronts);categoryBacks.AddRange(pooledCategoryBacks);
        categoryPaperMaterial = new Material(pageTurnBlur) { hideFlags = HideFlags.HideAndDontSave };
        categoryPaperMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
        categoryPaperMaterial.SetFloat("_BlurRadius", 0); categoryPaperMaterial.SetFloat("_BlurMipBias", 0);
        categoryPaperMaterial.SetFloat("_FastBlur",1);
        categoryContentMaterial = new Material(categoryPaperMaterial) { hideFlags = HideFlags.HideAndDontSave };
        if(cachedCategoryPaperCurl==null)cachedCategoryPaperCurl=GalleryBookArtwork.CreateCurlGeometry(rightPaper,left,spineTop,spineBottom,true);
        if(cachedCategoryContentCurl==null)cachedCategoryContentCurl=GalleryBookArtwork.CreateCurlGeometry(rightPaper.rectTransform.rect,rightPaper.outline,rightPaper.outline,left.outline,left.artworkUVs,spineTop,spineBottom,true);
        categoryPaperCurl=cachedCategoryPaperCurl;categoryContentCurl=cachedCategoryContentCurl;
        // Share one captured spread between stationary and turning content.
        categoryContentTexture=closeContentTexture;
        var source=rightPaper.artwork;
        int width=Mathf.Min(1024,source.width),height=Mathf.Max(16,Mathf.RoundToInt(source.height*(float)width/source.width));
        categoryBlankTexture=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32){name="Gallery blank paper mip atlas",hideFlags=HideFlags.HideAndDontSave,useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear};
        categoryBlankTexture.Create();var previousTarget=RenderTexture.active;
        try{Graphics.Blit(source,categoryBlankTexture);categoryBlankTexture.GenerateMips();}
        finally{RenderTexture.active=previousTarget;}
        for (int i = 0; i < 6; i++)
        {
            var leaf=categoryLeaves[i];
            leaf.localPosition = turningRestPosition; leaf.localRotation = turningRestRotation;
            ConfigureCategoryFace(categoryFronts[i],rightPaper,false,i);
            ConfigureCategoryFace(categoryBacks[i],left,true,i);
        }
        // Keep controls above the transient paper stack.
        if (inputBlocker != null && inputBlocker.transform.parent == layout)
            categoryFan.SetSiblingIndex(inputBlocker.transform.GetSiblingIndex());
    }

    void WarmCategoryPool()
    {
        if(categoryFanPool!=null || layout==null || turningLeaf==null || turningPaper==null)return;
        CaptureRestPose();
        if(blankLeafPrefab==null)blankLeafPrefab=Resources.Load<GameObject>("VNovelizerRes/VNPrefabs/UI/Gallery/GalleryBlankLeaf");
        var root=new GameObject("Category page cascade pool",typeof(RectTransform));root.hideFlags=HideFlags.HideAndDontSave;root.layer=5;root.SetActive(false);
        categoryFanPool=(RectTransform)root.transform;categoryFanPool.SetParent(layout,false);
        categoryFanPool.anchorMin=categoryFanPool.anchorMax=categoryFanPool.pivot=layout.pivot;
        categoryFanPool.sizeDelta=layout.rect.size;categoryFanPool.anchoredPosition3D=Vector3.zero;
        for(int i=0;i<6;i++)
        {
            var node=blankLeafPrefab!=null?Instantiate(blankLeafPrefab,categoryFanPool,false):new GameObject("Gallery blank leaf",typeof(RectTransform));
            node.name="Category sheet "+(i+1);node.hideFlags=HideFlags.HideAndDontSave;node.layer=5;
            var leaf=(RectTransform)node.transform;if(leaf.parent!=categoryFanPool)leaf.SetParent(categoryFanPool,false);
            CopyRectPose(turningLeaf,leaf);node.SetActive(false);
            pooledCategoryLeaves.Add(leaf);
            pooledCategoryFronts.Add(FindOrCreatePooledFace(leaf,"Front paper"));
            pooledCategoryBacks.Add(FindOrCreatePooledFace(leaf,"Reverse paper"));
        }
    }

    GalleryBookArtwork FindOrCreatePooledFace(RectTransform leaf,string faceName)
    {
        var existing=leaf.Find(faceName);if(existing!=null)return existing.GetComponent<GalleryBookArtwork>();
        var node=new GameObject(faceName,typeof(RectTransform),typeof(CanvasRenderer),typeof(GalleryBookArtwork));node.layer=5;
        var rect=(RectTransform)node.transform;rect.SetParent(leaf,false);CopyRectPose(turningPaper.rectTransform,rect);
        return node.GetComponent<GalleryBookArtwork>();
    }

    static void CopyRectPose(RectTransform source, RectTransform target)
    {
        target.anchorMin = source.anchorMin; target.anchorMax = source.anchorMax; target.pivot = source.pivot;
        target.sizeDelta = source.sizeDelta; target.anchoredPosition3D = source.anchoredPosition3D;
        target.localRotation = source.localRotation; target.localScale = source.localScale;
    }

    void ConfigureCategoryFace(GalleryBookArtwork graphic, GalleryBookArtwork source, bool back, int index)
    {
        var rect=graphic.rectTransform;SetTurningSurfacePose(rect,back);
        graphic.outline = source.outline;
        bool hasContent = index == 0 && !back;
        graphic.artwork = hasContent ? categoryContentTexture : categoryBlankTexture;
        graphic.artworkUVs = hasContent ? source.outline : source.artworkUVs;
        graphic.material = hasContent ? categoryContentMaterial : categoryPaperMaterial;
        graphic.raycastTarget = false;
        graphic.SetAllDirty();
    }

    void UpdateCategoryFan(float closed)
    {
        if (categoryFan == null) return;
        categoryFan.gameObject.SetActive(closed > 0 &&
            CategoryLeafPhase(closed, categoryLeaves.Count - 1) < .999f);
        float radius = 18 * Mathf.SmoothStep(0, 1, closed / .55f);
        if (categoryPaperMaterial != null)
        {
            // Auxiliary sheets contain only the paper atlas, softened with the
            // same envelope as the first content-bearing sheet.
            categoryPaperMaterial.SetFloat("_BlurRadius", radius);
            categoryPaperMaterial.SetFloat("_BlurMipBias", Mathf.Max(0,Mathf.Log(Mathf.Max(1,radius*.4f),2)));
        }
        if (categoryContentMaterial != null)
        {
            categoryContentMaterial.SetFloat("_BlurRadius", radius);
            categoryContentMaterial.SetFloat("_BlurMipBias", Mathf.Max(0, Mathf.Log(Mathf.Max(1, radius * .5f), 2)));
        }
        for (int i = 0; i < categoryLeaves.Count; i++)
        {
            float phase = CategoryLeafPhase(closed, i);
            categoryDrawDepth[i]=Mathf.Sin(Mathf.PI*phase);
            bool moving = phase > .001f && phase < .999f;
            categoryLeaves[i].gameObject.SetActive(moving);
            if (!moving) continue;
            RotateAroundSpine(categoryLeaves[i], phase * 180, turningRestPosition, turningRestRotation);
            var geometry = i == 0 ? categoryContentCurl : categoryPaperCurl;
            int radial=i==0?20:12,edges=i==0?3:2;
            categoryFronts[i].SetCurl(geometry, phase, false, radial, edges);
            categoryBacks[i].SetCurl(geometry, phase, true, radial, edges);
            float tint = 1 - i * .012f;
            // A physical sheet is opaque. Fading its face leaks the old page.
            var color = new Color(tint, tint * .995f, tint * .98f, 1);
            categoryFronts[i].color = color; categoryBacks[i].color = color;
        }
        // uGUI uses painter order rather than per-sheet depth. Pages near the
        // upright fold draw last; a landed first sheet falls behind later ones.
        int used = 0;
        for (int rank = 0; rank < categoryLeaves.Count; rank++)
        {
            int next = -1; float nearest = float.MaxValue;
            for (int i = 0; i < categoryLeaves.Count; i++)
            {
                if ((used & (1 << i)) != 0) continue;
                float depth = categoryDrawDepth[i];
                if (depth < nearest) { next = i; nearest = depth; }
            }
            if(categoryLeaves[next].GetSiblingIndex()!=rank)categoryLeaves[next].SetSiblingIndex(rank);
            used |= 1 << next;
        }
    }

    GalleryBookArtwork CreateFlatCapturePaper(GalleryBookArtwork source)
    {
        var node = new GameObject("Category capture paper", typeof(RectTransform), typeof(CanvasRenderer), typeof(GalleryBookArtwork));
        node.hideFlags = HideFlags.HideAndDontSave; node.layer = 5;
        var rect = (RectTransform)node.transform; rect.SetParent(closeCaptureCanvas.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = layout.rect.size; rect.anchoredPosition3D = Vector3.zero;
        var graphic = node.GetComponent<GalleryBookArtwork>();
        graphic.artwork = source.artwork; graphic.artworkUVs = source.artworkUVs; graphic.outline = source.outline;
        graphic.color = source.color; graphic.material = source.material; graphic.raycastTarget = false;
        return graphic;
    }

    void EndCategoryFan()
    {
        if (categoryFan != null)categoryFan.gameObject.SetActive(false);
        foreach(var face in categoryFronts){face.artwork=null;face.material=null;}
        foreach(var face in categoryBacks){face.artwork=null;face.material=null;}
        categoryFan = null; categoryLeaves.Clear(); categoryFronts.Clear(); categoryBacks.Clear();
        if (categoryPaperMaterial != null) ReleaseCloseObject(categoryPaperMaterial);
        if (categoryContentMaterial != null) ReleaseCloseObject(categoryContentMaterial);
        if(categoryBlankTexture!=null){categoryBlankTexture.Release();ReleaseCloseObject(categoryBlankTexture);categoryBlankTexture=null;}
        categoryPaperMaterial = categoryContentMaterial = null; categoryContentTexture = null;
        categoryPaperCurl = categoryContentCurl = null;
    }

    void ReleaseCategoryPool()
    {
        if(categoryFanPool!=null)ReleaseCloseObject(categoryFanPool.gameObject);
        categoryFanPool=null;pooledCategoryLeaves.Clear();pooledCategoryFronts.Clear();pooledCategoryBacks.Clear();
        cachedCategoryPaperCurl=cachedCategoryContentCurl=null;
    }

    RenderTexture CreateContentTexture(string textureName,int maxWidth=0)
    {
        int width = Mathf.CeilToInt(layout.rect.width), height = Mathf.CeilToInt(layout.rect.height);
        if(maxWidth>0 && width>maxWidth){height=Mathf.RoundToInt(height*(float)maxWidth/width);width=maxWidth;}
        var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        { name = textureName, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = false };
        texture.Create();
        return texture;
    }

    void CreateContentCapture(string captureName, out Canvas captureCanvas, out Camera captureCamera)
    {
        var canvasObject = new GameObject(captureName, typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = 5;
        canvasObject.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        captureCanvas = canvasObject.GetComponent<Canvas>();
        captureCanvas.renderMode = RenderMode.WorldSpace;
        var canvasRect = (RectTransform)canvasObject.transform;
        canvasRect.pivot = layout.pivot;
        canvasRect.sizeDelta = layout.rect.size;
        canvasRect.position = new Vector3(8192, 8192, 0);
        var cameraObject = new GameObject(captureName + " camera", typeof(Camera));
        cameraObject.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, gameObject.scene);
        captureCamera = cameraObject.GetComponent<Camera>();
#if UNITY_EDITOR
        captureCamera.scene = gameObject.scene;
        captureCamera.overrideSceneCullingMask = UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(gameObject.scene);
#endif
        captureCamera.enabled = false;
        captureCamera.useOcclusionCulling = false;
        captureCamera.orthographic = true;
        captureCamera.orthographicSize = layout.rect.height * .5f;
        captureCamera.nearClipPlane = .1f;
        captureCamera.farClipPlane = 2000;
        captureCamera.transform.position = canvasRect.TransformPoint(canvasRect.rect.center) + Vector3.back * 1000;
        captureCamera.cullingMask = 1 << 5;
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.backgroundColor = Color.clear;
        captureCanvas.worldCamera = captureCamera;
    }

    GalleryBookArtwork CreateCloseContent(GalleryBookArtwork paper)
    {
        var node = new GameObject("Category content blur", typeof(RectTransform), typeof(CanvasRenderer), typeof(GalleryBookArtwork));
        node.hideFlags = HideFlags.HideAndDontSave;
        node.layer = 5;
        var rect = (RectTransform)node.transform;
        var source = paper.rectTransform;
        rect.SetParent(source.parent, false);
        rect.anchorMin = source.anchorMin; rect.anchorMax = source.anchorMax; rect.pivot = source.pivot;
        rect.sizeDelta = source.sizeDelta; rect.anchoredPosition3D = source.anchoredPosition3D;
        rect.localRotation = source.localRotation; rect.localScale = source.localScale;
        var graphic = node.GetComponent<GalleryBookArtwork>();
        graphic.artwork = closeContentTexture;
        graphic.outline = paper.outline;
        // This texture is the complete content rectangle, not the painted book atlas.
        graphic.artworkUVs = paper.outline;
        graphic.material = closeContentBlur;
        graphic.color = new Color(1, 1, 1, closeOriginalAlpha);
        graphic.raycastTarget = false;
        return graphic;
    }

    void CaptureCloseContent()
    {
        CaptureContentGroup(content, closeOriginalAlpha, closeCaptureCanvas, closeCaptureCamera, closeContentTexture);
    }

    Vector3 RelativeLayoutScale(Transform source)
    {
        Vector3 a = source.lossyScale, b = layout.lossyScale;
        return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
    }

    void CaptureContentGroup(CanvasGroup group, float visibleAlpha, Canvas canvas, Camera camera, RenderTexture texture)
    {
        // Render the real visual tree so TMP, masks and locked-photo materials keep
        // their normal appearance. No behaviour or data objects are cloned.
        var rect = (RectTransform)group.transform;
        Transform parent = rect.parent;
        int sibling = rect.GetSiblingIndex();
        Vector3 position = rect.anchoredPosition3D, scale = rect.localScale;
        Vector2 anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot, size = rect.sizeDelta;
        Quaternion rotation = rect.localRotation;
        Vector3 capturePosition = layout.InverseTransformPoint(rect.position), captureScale = RelativeLayoutScale(rect);
        Quaternion captureRotation = Quaternion.Inverse(layout.rotation) * rect.rotation;
        Vector2 captureSize = rect.rect.size;
        float alpha = group.alpha;
        try
        {
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = captureSize;
            rect.localPosition = capturePosition; rect.localRotation = captureRotation; rect.localScale = captureScale;
            group.alpha = visibleAlpha;
            Canvas.ForceUpdateCanvases();
            camera.targetTexture = texture;
            camera.Render();
            texture.GenerateMips();
        }
        finally
        {
            rect.SetParent(parent, false);
            rect.SetSiblingIndex(sibling);
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = pivot; rect.sizeDelta = size;
            rect.anchoredPosition3D = position; rect.localRotation = rotation; rect.localScale = scale;
            group.alpha = alpha;
            Canvas.ForceUpdateCanvases();
        }
    }

    void EndCloseContent()
    {
        EndCategoryFan();
        if (closeContentTexture == null && closeContentBlur == null) return;
        if (content != null) content.alpha = closeOriginalAlpha;
        if (closeLeftContent != null) { closeLeftContent.gameObject.SetActive(false); ReleaseCloseObject(closeLeftContent.gameObject); }
        if (closeRightContent != null) { closeRightContent.gameObject.SetActive(false); ReleaseCloseObject(closeRightContent.gameObject); }
        if (closeCaptureCamera != null) { closeCaptureCamera.targetTexture = null; ReleaseCloseObject(closeCaptureCamera.gameObject); }
        if (closeCaptureCanvas != null) ReleaseCloseObject(closeCaptureCanvas.gameObject);
        if (closeContentTexture != null) { closeContentTexture.Release(); ReleaseCloseObject(closeContentTexture); }
        if (closeContentBlur != null) ReleaseCloseObject(closeContentBlur);
        closeLeftContent = closeRightContent = null;
        closeCaptureCamera = null; closeCaptureCanvas = null;
        closeContentTexture = null; closeContentBlur = null;
    }

    static void ReleaseCloseObject(UnityEngine.Object obj)
    {
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    void SetBusy(bool busy)
    {
        IsAnimating = busy;
        if (inputBlocker != null) inputBlocker.SetActive(busy);
        if (content != null) content.interactable = !busy;
    }

    public void CancelAnimation()
    {
        StopAllCoroutines();
        ResetPose();
    }

    void OnDisable() { CancelAnimation(); ReleaseCategoryPool(); }
    void ResetPose()
    {
        FinishTurnVisuals();
        if (leftLeaf != null) SetClosePose(0);
        if (turningLeaf != null) { turningLeaf.gameObject.SetActive(false); RotateAroundSpine(turningLeaf, 0, turningRestPosition, turningRestRotation); }
        if (content != null) { content.alpha = 1; content.interactable = true; }
        SetBusy(false);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (layout == null) return;
        Gizmos.color = Color.cyan;
        Vector3 top = layout.TransformPoint(SpinePoint);
        Vector3 bottom = layout.TransformPoint(new Vector3(layout.rect.xMin + spineBottom.x, layout.rect.yMax - spineBottom.y, 0));
        Gizmos.DrawLine(top, bottom);
    }
#endif
}
