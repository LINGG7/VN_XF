using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Music list item.
/// </summary>
public class MusicSlot : MonoBehaviour
{
    private Button button;
    private Image backgroundImage;
    private TextMeshProUGUI nameText;
    private Image normalFrame;
    private Image selectedFrame;
    private Image lockIcon;

    public VNMusic musicData;
    private System.Action<VNMusic> onClickCallback;
    private bool isUnlocked;
    [SerializeField] private bool albumStyle;
    [SerializeField] private TextMeshProUGUI albumNumber;
    [SerializeField] private Graphic albumPaper;
    [SerializeField] private GalleryOrnamentGraphic albumStatus;
    [SerializeField] private GalleryOrnamentGraphic albumLock;
    private bool albumPlaying;

    private readonly Color normalBackgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.78f);
    private readonly Color selectedBackgroundColor = new Color(0.16f, 0.10f, 0.07f, 0.92f);
    private readonly Color normalFrameColor = new Color(0.72f, 0.54f, 0.32f, 0.24f);
    private readonly Color selectedFrameColor = new Color(0.95f, 0.72f, 0.42f, 0.95f);
    private readonly Color normalTextColor = new Color(0.78f, 0.73f, 0.65f, 1f);
    private readonly Color selectedTextColor = new Color(0.96f, 0.78f, 0.48f, 1f);
    private readonly Color lockedTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);

    public void Init(VNMusic music, bool isUnlocked, System.Action<VNMusic> onClickCallback)
    {
        musicData = music;
        this.isUnlocked = isUnlocked;
        this.onClickCallback = onClickCallback;

        button = GetComponent<Button>();
        backgroundImage = GetComponent<Image>();
        EnsureVisualHierarchy();

        if (nameText != null && music != null)
        {
            nameText.text = music.name;
        }

        if (button != null)
        {
            button.interactable = isUnlocked;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnClick);
        }

        UpdateVisualState(false);
    }

    public void Unlock()
    {
        isUnlocked = true;

        if (button != null)
        {
            button.interactable = true;
        }

        UpdateVisualState(false);
    }

    public void SetSelected(bool selected, bool playing = true)
    {
        albumPlaying = playing;
        UpdateVisualState(selected);
    }

    public void SetAlbumNumber(int number)
    {
        if (albumNumber != null) albumNumber.text = number.ToString("D2");
    }

    private void OnClick()
    {
        if (isUnlocked && onClickCallback != null && musicData != null)
        {
            onClickCallback(musicData);
        }
    }

    private void UpdateVisualState(bool selected)
    {
        EnsureVisualHierarchy();
        if (albumStyle)
        {
            if(backgroundImage!=null)backgroundImage.color=Color.clear;
            if(albumPaper!=null)albumPaper.color=selected?new Color(.87f,.90f,.92f,.97f):new Color(.22f,.24f,.29f,.15f);
            if(nameText!=null)nameText.color=isUnlocked?new Color(.12f,.16f,.21f):new Color(.24f,.26f,.29f,.65f);
            if(albumStatus!=null){albumStatus.gameObject.SetActive(isUnlocked);albumStatus.ornament=selected&&albumPlaying?GalleryOrnamentGraphic.Ornament.Equalizer:GalleryOrnamentGraphic.Ornament.PlayCircle;albumStatus.SetAllDirty();}
            if(albumLock!=null)albumLock.gameObject.SetActive(!isUnlocked);
            if(button!=null){button.targetGraphic=albumPaper;var colors=ColorBlock.defaultColorBlock;colors.highlightedColor=new Color(1.1f,1.1f,1.1f);colors.pressedColor=new Color(.85f,.89f,.94f);colors.selectedColor=Color.white;colors.disabledColor=Color.white;button.colors=colors;}
            return;
        }

        if (backgroundImage != null)
        {
            backgroundImage.color = selected ? selectedBackgroundColor : normalBackgroundColor;
        }

        if (normalFrame != null)
        {
            normalFrame.gameObject.SetActive(!selected);
            normalFrame.color = normalFrameColor;
        }

        if (selectedFrame != null)
        {
            selectedFrame.gameObject.SetActive(selected);
            selectedFrame.color = selectedFrameColor;
        }

        if (nameText != null)
        {
            nameText.color = !isUnlocked ? lockedTextColor : (selected ? selectedTextColor : normalTextColor);
        }

        if (lockIcon != null)
        {
            lockIcon.gameObject.SetActive(!isUnlocked);
        }

        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = selected ? selectedBackgroundColor : normalBackgroundColor;
            colors.highlightedColor = selected ? selectedBackgroundColor : new Color(0.08f, 0.08f, 0.10f, 0.9f);
            colors.pressedColor = selectedBackgroundColor;
            colors.selectedColor = selectedBackgroundColor;
            colors.disabledColor = new Color(0.08f, 0.08f, 0.08f, 0.45f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            button.colors = colors;
        }
    }

    private void EnsureVisualHierarchy()
    {
        if(albumStyle)
        {
            if(backgroundImage==null)backgroundImage=GetComponent<Image>();
            if(nameText==null)nameText=transform.Find("Name")?.GetComponent<TextMeshProUGUI>();
            return;
        }
        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }

        if (normalFrame == null)
        {
            normalFrame = GetOrCreateFrame("NormalFrame");
        }

        if (selectedFrame == null)
        {
            selectedFrame = GetOrCreateFrame("SelectedFrame");
        }

        if (lockIcon == null)
        {
            Transform lockTransform = transform.Find("Lock");
            if (lockTransform != null)
            {
                lockIcon = lockTransform.GetComponent<Image>();
            }
        }

        if (nameText == null)
        {
            nameText = GetComponentInChildren<TextMeshProUGUI>();
        }

        if (normalFrame != null)
        {
            normalFrame.transform.SetAsFirstSibling();
        }

        if (selectedFrame != null)
        {
            selectedFrame.transform.SetAsFirstSibling();
        }

        if (lockIcon != null)
        {
            lockIcon.transform.SetAsLastSibling();
        }

        if (nameText != null)
        {
            nameText.transform.SetAsLastSibling();
        }
    }

    private Image GetOrCreateFrame(string frameName)
    {
        Transform frameTransform = transform.Find(frameName);
        GameObject frameObj;

        if (frameTransform == null)
        {
            frameObj = new GameObject(frameName, typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(transform, false);
        }
        else
        {
            frameObj = frameTransform.gameObject;
        }

        RectTransform rect = frameObj.transform as RectTransform;
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        Image frameImage = frameObj.GetComponent<Image>();
        if (frameImage == null)
        {
            frameImage = frameObj.AddComponent<Image>();
        }

        frameImage.raycastTarget = false;
        frameImage.sprite = backgroundImage != null ? backgroundImage.sprite : frameImage.sprite;
        frameImage.type = Image.Type.Sliced;
        frameImage.fillCenter = false;
        return frameImage;
    }
}
