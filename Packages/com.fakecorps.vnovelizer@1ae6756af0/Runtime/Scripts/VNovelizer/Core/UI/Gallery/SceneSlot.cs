using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SceneSlot : MonoBehaviour
{
    private Image image;
    private Button button;

    public VNScene sceneData;
    public bool isUnlocked;
    private System.Action<VNScene> onClickCallback;
    private int spriteLoadVersion;
    private TMP_Text albumNumber;
    private GameObject lockedVeil;
    [SerializeField] private Material albumLockedMaterial;
    private Sprite albumFallbackSprite;

    public void Init(VNScene sceneData, bool isUnlocked, System.Action<VNScene> onClickCallback, Sprite albumThumbnail = null)
    {
        this.sceneData = sceneData;
        this.isUnlocked = isUnlocked;
        this.onClickCallback = onClickCallback;
        albumFallbackSprite = sceneData?.UnlockWhenEndLineRead == true ? null : albumThumbnail;

        // 初始化控件
        button = GetComponent<Button>();
        if (button == null)
        {
            Debug.LogError("[SceneSlot] 未找到Button组件！");
        }

        // 获取Image
        Transform imageTransform = transform.Find("PhotoWindow/Image") ?? transform.Find("Image");
        if (imageTransform != null)
        {
            image = imageTransform.GetComponent<Image>();
        }

        // 如果找不到Image，尝试从子对象中查找
        if (image == null)
        {
            image = GetComponentInChildren<Image>();
        }

        if (image == null)
        {
            Debug.LogError("[SceneSlot] 未找到Image组件！");
        }
        else
        {
            // 确保Image不会阻挡Button的点击
            image.raycastTarget = false;
            SceneImageCenterCrop.TryApplyTo(image);
        }
        albumNumber = transform.Find("PhotoNumber/Text")?.GetComponent<TMP_Text>();
        lockedVeil = transform.Find("LockedVeil")?.gameObject;
        if (lockedVeil != null) lockedVeil.SetActive(!isUnlocked);

        // 设置图片
        UpdateImage();

        // 设置按钮状态
        if (button != null)
        {
            button.interactable = true; // 允许点击，在OnClick中判断是否解锁
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnClick);

            // 确保Button自带的Image组件不会阻挡点击
            Image buttonImage = button.GetComponent<Image>();
            if (buttonImage != null)
            {
                buttonImage.raycastTarget = true; // Button的Image需要接收射线才能点击
            }
        }
        else
        {
            Debug.LogError("[SceneSlot] Button组件为null，无法绑定点击事件！");
        }
    }

    /// <summary>
    /// 更新图片显示
    /// </summary>
    private void UpdateImage()
    {
        if (image == null)
        {
            Debug.LogWarning("[SceneSlot] Image is null, cannot update sprite.");
            return;
        }

        bool showPhoto = isUnlocked || (albumLockedMaterial != null && sceneData?.UnlockWhenEndLineRead != true);
        int version = ++spriteLoadVersion;
        if (albumLockedMaterial != null) image.material = !isUnlocked ? albumLockedMaterial : null;
        // The authored album has small local thumbnails. Full paintings are loaded by the detail view.
        if (showPhoto && albumLockedMaterial != null && albumFallbackSprite != null)
        {
            ApplySprite(albumFallbackSprite);
            image.enabled = true;
            return;
        }
        Sprite fallbackSprite = SceneImageLoader.GetFallbackSprite(sceneData, showPhoto);
        ApplySprite(fallbackSprite);

        string spritePath = SceneImageLoader.GetSpritePath(sceneData, showPhoto);
        if (!string.IsNullOrEmpty(spritePath))
        {
            StartCoroutine(SceneImageLoader.LoadSpriteAsync(sceneData, showPhoto, sprite =>
            {
                if (this == null || version != spriteLoadVersion)
                {
                    return;
                }

                ApplySprite(sprite);
            }));
        }

        image.enabled = true;
    }

    private void ApplySprite(Sprite sprite)
    {
        if (sprite == null) sprite = albumFallbackSprite;
        image.sprite = sprite;
        image.color = sprite != null ? Color.white : new Color(0.3f, 0.3f, 0.3f, 1f);
    }

    public void SetAlbumNumber(int number)
    {
        if (albumNumber == null) albumNumber = transform.Find("PhotoNumber/Text")?.GetComponent<TMP_Text>();
        if (albumNumber != null) albumNumber.text = number.ToString("D2");
    }

    public void CopyAlbumVisualTo(SceneSlot destination)
    {
        var sourceImage = transform.Find("PhotoWindow/Image")?.GetComponent<Image>();
        var targetImage = destination.transform.Find("PhotoWindow/Image")?.GetComponent<Image>();
        if (sourceImage != null && targetImage != null)
        {
            targetImage.sprite = sourceImage.sprite;
            targetImage.color = sourceImage.color;
            targetImage.material = sourceImage.material;
            SceneImageCenterCrop.TryApplyTo(targetImage);
        }
        var number = transform.Find("PhotoNumber/Text")?.GetComponent<TMP_Text>();
        var targetNumber = destination.transform.Find("PhotoNumber/Text")?.GetComponent<TMP_Text>();
        if (number != null && targetNumber != null) targetNumber.text = number.text;
        var veil = destination.transform.Find("LockedVeil");
        var sourceVeil = transform.Find("LockedVeil");
        if (veil != null) veil.gameObject.SetActive(sourceVeil != null && sourceVeil.gameObject.activeSelf);
        destination.gameObject.SetActive(gameObject.activeSelf);
    }
    /// <summary>
    /// 解锁此场景槽位
    /// </summary>
    public void Unlock()
    {
        isUnlocked = true;
        if (lockedVeil != null) lockedVeil.SetActive(false);
        UpdateImage();
    }

    /// <summary>
    /// 点击事件
    /// </summary>
    private void OnClick()
    {
        if (!isUnlocked)
        {
            Debug.Log($"[SceneSlot] 场景 {sceneData?.VNscriptID} 未解锁，无法回放");
            return;
        }

        if (onClickCallback != null && sceneData != null)
        {
            Debug.Log($"[SceneSlot] 调用回调函数开始场景回放: {sceneData.VNscriptID}");
            onClickCallback(sceneData);
        }
        else
        {
            Debug.LogWarning($"[SceneSlot] onClickCallback或sceneData为null - callback: {onClickCallback != null}, sceneData: {sceneData != null}");
        }
    }
}






