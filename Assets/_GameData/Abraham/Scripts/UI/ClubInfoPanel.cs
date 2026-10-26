using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ClubInfoPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;

    [SerializeField] private Image image;

    private void Awake() => Hide();

    public void Show(string title, string body,Sprite picture)
    {
        gameObject.SetActive(true);
        titleText.text = title;
        bodyText.text = body;
        image.sprite = picture;
    }

    public void Hide() => gameObject.SetActive(false);
}