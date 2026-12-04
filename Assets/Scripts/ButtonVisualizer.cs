using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class ButtonVisualizer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public Button btn;
    public Image img;
    public Color normalColor = Color.white;
    public Color pressedColor = new Color(0.85f, 0.85f, 0.85f);
    public Sprite normalSprite;
    public Sprite disabledSprite;
    
    public TextMeshProUGUI label;
    public Color normalTextColor = Color.white;
    public Color disabledTextColor = new Color(1, 1, 1, 0.7f);

    private bool isPressed = false;

    private void Update()
    {
        if (btn != null && img != null)
        {
            if (!btn.interactable)
            {
                img.color = normalColor;
                if (disabledSprite != null) img.sprite = disabledSprite;
                if (label != null) label.color = disabledTextColor;
            }
            else
            {
                img.color = isPressed ? pressedColor : normalColor;
                if (normalSprite != null) img.sprite = normalSprite;
                if (label != null) label.color = normalTextColor;
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (btn != null && btn.interactable) isPressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPressed = false;
    }
}
