using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ClubInfoPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text btnTxt;

    [SerializeField] private Image image;

    private void Awake() => Hide();

    public void Show(string title, string body,Sprite picture,string BtnTxt)
    {
        gameObject.SetActive(true);
        titleText.text = title;
        bodyText.text = body;
        image.sprite = picture;
        btnTxt.text = BtnTxt;
    }

    public void Hide() => gameObject.SetActive(false);
}