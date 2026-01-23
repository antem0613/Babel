using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class WorldSpaceButton : MonoBehaviour
{
    public UnityEvent onClick;

    [SerializeField] Image targetImage;

    [SerializeField] Color normal = Color.white, hovered = Color.white, pressed = Color.white;

    void Start()
    {
        targetImage = GetComponent<Image>();

        targetImage.color = normal;
    }

    // ハイライト開始
    public void OnHoverEnter()
    {
        targetImage.color = hovered;
    }

    // ハイライト終了
    public void OnHoverExit()
    {
        targetImage.color = normal;
    }

    // クリックされた
    public void OnClick()
    {
        targetImage.color = pressed;

        onClick?.Invoke();

        targetImage.color = normal;
    }
}