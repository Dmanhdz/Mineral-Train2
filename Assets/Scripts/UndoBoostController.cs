using UnityEngine;

public class UndoBoostController : MonoBehaviour
{
    private TrainController3D train;
    private int remainingUses;
    private bool unlimitedUses = true;
    private bool isWaitingForGridCenter;
    private bool isWaitingForConfirmation;
    private bool isRewinding;

    public int RemainingUses => BoostInventoryHelper.GetRemainingUses(PlayerDataService.BoostKind.Undo, unlimitedUses, remainingUses);
    public bool HasUnlimitedUses => unlimitedUses;
    public bool IsLocked => BoostInventoryHelper.IsLocked(PlayerDataService.BoostKind.Undo, unlimitedUses);
    public bool NewlyUnlockedGiftGranted { get; private set; }
    public bool IsWaitingForGridCenter => isWaitingForGridCenter;
    public bool IsWaitingForConfirmation => isWaitingForConfirmation;
    public bool IsRewinding => isRewinding;
    public bool CanRecoverFromGameOver =>
        train != null && !IsLocked && (unlimitedUses || RemainingUses > 0) && train.HasUndoHistory;
    public bool CanRequest =>
        train != null &&
        !IsLocked &&
        (unlimitedUses || RemainingUses > 0) &&
        !isRewinding &&
        train.CanRequestUndo &&
        (GameManager.Instance == null || (!GameManager.Instance.isLevelComplete && !GameManager.Instance.isGameOver));

    public void Configure(TrainController3D trainController, int uses)
    {
        train = trainController;
        remainingUses = Mathf.Max(0, uses);
        unlimitedUses = BoostInventoryHelper.ShouldStartUnlimited();
        NewlyUnlockedGiftGranted = BoostInventoryHelper.TryGrantFirstUnlockGift(PlayerDataService.BoostKind.Undo, unlimitedUses);
    }

    private void OnEnable() => PlayerDataService.OnBoostCountChanged += OnBoostCountChanged;
    private void OnDisable() => PlayerDataService.OnBoostCountChanged -= OnBoostCountChanged;
    private void OnBoostCountChanged(PlayerDataService.BoostKind kind, int _) { if (kind == PlayerDataService.BoostKind.Undo) RefreshUI(); }

    private void Start()
    {
        if (GameUI.Instance != null) GameUI.Instance.BindUndo(this);
    }

    private void Update()
    {
        if ((isWaitingForGridCenter || isWaitingForConfirmation) &&
            GameManager.Instance != null && GameManager.Instance.isLevelComplete)
            CancelConfirmation();
    }

    private void OnDestroy()
    {
        if (GameUI.Instance != null)
        {
            GameUI.Instance.HideUndoConfirmation(this);
            GameUI.Instance.UnbindUndo(this);
        }
    }

    public void ActivateOrCancel()
    {
        if (isWaitingForGridCenter || isWaitingForConfirmation)
        {
            CancelConfirmation();
            return;
        }

        if (BoostInventoryHelper.TryOpenBuyPopupIfEmpty(PlayerDataService.BoostKind.Undo, unlimitedUses, remainingUses, RefreshUI))
            return;

        if ((!unlimitedUses && RemainingUses <= 0) || IsLocked || train == null) return;
        if (!train.HasUndoHistory)
        {
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No moves to undo! Try later", BoostMessageStyle.Warning, false);
            return;
        }

        isWaitingForGridCenter = true;
        RefreshUI();
        if (!train.RequestUndoStop(BeginConfirmation))
        {
            isWaitingForGridCenter = false;
            RefreshUI();
        }
    }

    private void BeginConfirmation()
    {
        isWaitingForGridCenter = false;
        if (train == null || !train.HasUndoHistory)
        {
            train?.CancelUndoStop();
            RefreshUI();
            return;
        }

                isWaitingForConfirmation = true;
        if (GameUI.Instance != null)
        {
            GameUI.Instance.ShowUndoConfirmation(this);
        }
        RefreshUI();
    }

    public void ConfirmUndo()
    {
        if (!isWaitingForConfirmation || train == null || (!unlimitedUses && RemainingUses <= 0)) return;

        if (!train.BeginUndoLastMove(OnUndoComplete))
        {
            CancelConfirmation();
            return;
        }

        if (!BoostInventoryHelper.ConsumeUse(PlayerDataService.BoostKind.Undo, unlimitedUses, ref remainingUses))
        {
            CancelConfirmation();
            return;
        }
        AudioManager.PlaySfx(SfxId.BoostUse);
        Haptics.Vibrate();
        isWaitingForConfirmation = false;
        isWaitingForGridCenter = false;
        isRewinding = true;
        if (GameUI.Instance != null)
        {
            GameUI.Instance.HideUndoConfirmation(this);
            GameUI.Instance.HideBoostMessage();
        }
        RefreshUI();
    }

    public void CancelConfirmation()
    {
        if (isRewinding) return;
        isWaitingForGridCenter = false;
        isWaitingForConfirmation = false;
        if (train != null) train.CancelUndoStop();
        if (GameUI.Instance != null)
        {
            GameUI.Instance.HideUndoConfirmation(this);
            GameUI.Instance.HideBoostMessage();
        }
        RefreshUI();
    }

    private void OnUndoComplete()
    {
        isRewinding = false;
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (GameUI.Instance != null) GameUI.Instance.UpdateUndoDisplay(this);
    }
}
