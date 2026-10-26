using System.Collections;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public abstract class ClubBase : MonoBehaviour
{
    [SerializeField] protected ClubData data;
    [SerializeField] private ClubInfoPanel infoPanel;

    [SerializeField] private TMP_Text clubTitle;


    public ClubData Data => data;

    protected ClubState state = ClubState.Idle;
    public ClubState State => state;

    private bool confirmPressed;

    private void Start()
    {
        clubTitle.text = data.title;
        
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            OnPlayerEnterZone();
        }
    }

    protected virtual void OnPlayerEnterZone()
    {
        if (state != ClubState.Idle) return;

        if (GameManager.Instance.IsClubComplete(data.id))
        {
            state = ClubState.Complete;
            return;
        }

        StartCoroutine(RunIntroAndInstructions());
    }


    private IEnumerator RunIntroAndInstructions()
    {
        state = ClubState.Intro;
        infoPanel?.Show(data.title, "",null);
        yield return new WaitForSeconds(5);

        state = ClubState.Instructions;
        infoPanel?.Show(data.title, data.instructions + "\n\nPress B to start",null);

        confirmPressed = false;
        GameManager.Instance.VRInput.RightSecondaryPressed += OnConfirmPressed;
        yield return new WaitUntil(() => confirmPressed);
        GameManager.Instance.VRInput.RightSecondaryPressed -= OnConfirmPressed;

        infoPanel?.Hide();
        state = ClubState.Active;
        StartActivity();
    }

    private void OnConfirmPressed() => confirmPressed = true;

    private void OnDisable()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.VRInput.RightSecondaryPressed -= OnConfirmPressed;
    }


    protected virtual void Update()
    {
        if (state == ClubState.Active && CheckCompletion())
        {
            Complete();
        }
    }

    protected abstract void StartActivity();
    protected abstract bool CheckCompletion();


    protected virtual void Complete()
    {
        state = ClubState.Complete;
        GameManager.Instance.MarkClubComplete(data.id);
        infoPanel?.Show(data.title, "Complete!",null);
    }
}