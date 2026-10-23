using TMPro;
using UnityEngine;

public class ClubInfoPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;

    private void Awake() => Hide();

    public void Show(string title, string body)
    {
        gameObject.SetActive(true);
        titleText.text = title;
        bodyText.text = body;
    }

    public void Hide() => gameObject.SetActive(false);
}