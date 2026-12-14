using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Collider))]
public abstract class ClubBase : MonoBehaviour
{
    [SerializeField] protected ClubData data;

    [SerializeField] protected List<Image> logos;
    [SerializeField] private ClubInfoPanel infoPanel;
    [SerializeField] private TMP_Text clubTitle;

    [SerializeField] private GameObject playingZone;

    [Header("Sound")]
    [SerializeField] private bool playPanelSounds = true;

    public ClubData Data => data;
    protected bool PlayerInZone => playerInZone;
    protected virtual bool MusicStartsWithChallenge => false;
    protected virtual bool LocksPlayer => true;

    protected ClubState state = ClubState.Idle;
    public ClubState State => state;

    private bool playerInZone;
    private int stepIndex;   

    private int StepCount => data.instructions != null ? data.instructions.Count : 0;


    protected virtual void Start()
    {
        if (clubTitle != null)
            clubTitle.text = data.title;

        if (GameProgress.IsChallengeComplete(data.id))
            state = ClubState.Complete;
        if (GameProgress.TryGetClubScore(data.id, out int[] saved))
        {
            RestoreProgress(saved);
            if (state != ClubState.Complete)
                state = ClubState.Active;
        }
        GameManager.Instance.VRInput.RightSecondaryPressed += OnConfirmPressed;
        foreach (Image item in logos)
        {
            item.sprite = data.logo;
        }
    }

    protected virtual void OnDestroy()
    {
        SaveProgress();
        if (AudioManager.Instance != null && data != null)
            AudioManager.Instance.ExitClub(data.id);
        if (GameManager.Instance != null)
            GameManager.Instance.VRInput.RightSecondaryPressed -= OnConfirmPressed;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            OnPlayerEnterZone();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            OnPlayerExitZone();
    }

    protected virtual void OnPlayerEnterZone()
    {
        playerInZone = true;
        if (AudioManager.Instance != null)
            AudioManager.Instance.EnterClub(data.id);
        if (!MusicStartsWithChallenge || state == ClubState.Active)
            StartClubMusic();
        PlayPanelSound(SoundID.PanelOpen);

        if (state == ClubState.Idle)
        {
            stepIndex = 0;
            state = ClubState.Intro;
            ShowCurrentStep();
        }
        else if (state == ClubState.Complete)
        {
            ShowCompletion();
        }
    }

    protected virtual void OnPlayerExitZone()
    {
        playerInZone = false;
        SaveProgress();
        if (AudioManager.Instance != null)
            AudioManager.Instance.ExitClub(data.id);
        if (infoPanel != null && infoPanel.gameObject.activeSelf)
            PlayPanelSound(SoundID.PanelClose);
        HidePanel();

        if (state == ClubState.Intro || state == ClubState.Instructions)
        {
            state = ClubState.Idle;
        }
    }


    private void OnConfirmPressed()
    {
        if (!playerInZone) return;
        if (state == ClubState.Complete)
        {
            if (infoPanel != null && infoPanel.gameObject.activeSelf)
                PlayPanelSound(SoundID.PanelClose);
            HidePanel();
            StartClubMusic();
            OnCompletionDismissed();
            return;
        }

        if (state != ClubState.Intro && state != ClubState.Instructions) return;

        PlayPanelSound(SoundID.NextStep);

        if (state == ClubState.Intro)
        {
            state = ClubState.Instructions;
            OnActivityAccepted();
        }

        stepIndex++;

        if (stepIndex < StepCount)
            ShowCurrentStep();      
        else
            FinishInstructions();   
    }

    private void FinishInstructions()
    {
        HidePanel();
        OnInstructionsCompleted();

        state = ClubState.Active;
        StartClubMusic();
        StartActivity();
    }

    private void ShowCurrentStep()
    {
        if (StepCount == 0)
        {
            ShowActionPanel(data.title, "Press B to start", data.logo, "Start", -1, 0);
            return;
        }

        InstructionStep step = data.instructions[stepIndex];
        bool isLastStep = stepIndex == StepCount - 1;
        string hint = isLastStep ? "Press to Start" : "Press to continue";

        string text = step.instructionText;

        ShowActionPanel(step.title, text, step.photo, hint, stepIndex, StepCount);
    }

    private void ShowCompletion()
    {
        InstructionStep done = data.completionText;
        if (done != null)
            ShowActionPanel(done.title, GetCompletionBody(), done.photo, "Press B to close", -1, 0);
    }

    private void ShowActionPanel(string title, string text, Sprite photo, string btnText, int step, int total)
    {
        if (infoPanel == null) return;

        infoPanel.SetContext(data.title, step, total, true);
        infoPanel.Show(title, text, photo, btnText);
    }

    protected void ShowPanel(string title, string text, Sprite photo,string btnText)
    {
        if (infoPanel == null) return;

        infoPanel.SetContext(data.title, -1, 0, false);
        infoPanel.Show(title, text, photo, btnText);
    }

    private void StartClubMusic()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.StartClubMusic(data.id);
    }

    private void PlayPanelSound(SoundID id)
    {
        if (playPanelSounds && AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(id);
    }

    private void HidePanel()
    {
        if (infoPanel != null)
            infoPanel.Hide();
        ResetPanelPlacement();
    }

    private void ResetPanelPlacement()
    {
        if (infoPanel == null) return;
        PanelMover mover = infoPanel.GetComponentInParent<PanelMover>(true);
        if (mover != null) mover.ResetToOriginal();
    }


    protected virtual void OnActivityAccepted()
    {
        if (LocksPlayer && playingZone != null)
            GameManager.Instance.player.LockPlayerAt(playingZone.transform.position,true,true);
    }

    protected void SaveProgress()
    {
        if (data == null) return;
        if (state != ClubState.Active && state != ClubState.Complete) return;
        int[] values = CaptureProgress();
        if (values != null)
            GameProgress.SaveClubScore(data.id, values);
    }

    protected bool HasInteracted => data != null && GameProgress.IsComplete(data.id);

    protected void MarkInteracted()
    {
        if (data == null || GameManager.Instance == null) return;
        GameManager.Instance.MarkClubComplete(data.id);
    }

    protected virtual int[] CaptureProgress() => null;
    protected virtual void RestoreProgress(int[] values) { }
    protected virtual void OnInstructionsCompleted() { }

    /// <summary>Called when the player presses B to close the completion panel (i.e. chooses to keep playing).</summary>
    protected virtual void OnCompletionDismissed() { }

    /// <summary>Body text shown on the completion panel. Override to add scores etc.</summary>
    protected virtual string GetCompletionBody() => data.completionText.instructionText;

    protected abstract void StartActivity();

    protected abstract bool CheckCompletion();


    protected virtual void Update()
    {
        if (state == ClubState.Active && CheckCompletion())
        {
            Complete();
        }
    }

    protected void PulseBothHands(float amplitude, float duration, int count, float gap)
    {
        foreach (HandInteractor hand in FindObjectsByType<HandInteractor>())
            hand.SendHapticPattern(amplitude, duration, count, gap);
    }

    protected virtual void Complete()
    {
        state = ClubState.Complete;
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.ClubComplete);
        GameProgress.MarkChallengeComplete(data.id);
        MarkInteracted();
        if (LocksPlayer)
            GameManager.Instance.player.EnableMovement();
        SaveProgress();
        if (playerInZone)
            ShowCompletion();
    }
}