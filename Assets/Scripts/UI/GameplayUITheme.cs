using UnityEngine;
using TMPro;

[CreateAssetMenu(fileName = "GameplayUITheme", menuName = "MineralTrain/GameplayUITheme")]
public class GameplayUITheme : ScriptableObject
{
    [Header("Fonts")]
    public TMP_FontAsset uiFont;
    public TMP_FontAsset displayFont;

    [Header("Game Over")]
    public Sprite gameOverIcon;

    [Header("Top HUD")]
    public Sprite levelBadgeBg;
    public Sprite progressBg;
    public Sprite progressFill;
    public Sprite menuButton;

    [Header("Boost Buttons")]
    public Sprite boostButtonBg;
    public Sprite boostButtonDisabledBg;
    public Sprite shovelBoostIcon;
    public Sprite boomerangBoostIcon;
    public Sprite undoBoostIcon;
    public Sprite magnetBoostIcon;
    public Sprite boostLockOverlay;
    public Sprite boostCountBadgeBg;

    [Header("Victory")]
    public Sprite victoryHeader;

    [Header("Messages & Confirmation")]
    public Color boostMessageTextColor = new Color(0.18f, 0.05f, 0.28f, 1f);

    [Header("World Target FX")]

    public Color shovelTargetPrimary = new Color(1f, 0.62f, 0.08f, 1f);
    public Color shovelTargetSecondary = new Color(1f, 0.91f, 0.45f, 1f);
    public Color boomerangTargetPrimary = new Color(0.08f, 0.78f, 0.96f, 1f);
    public Color boomerangTargetSecondary = new Color(1f, 0.67f, 0.16f, 1f);
    public Color tunnelOpeningColor = new Color(0.12f, 0.075f, 0.055f, 1f);
    public Color tunnelRimColor = new Color(0.65f, 0.30f, 0.12f, 1f);
    public Color tunnelGlowColor = new Color(1f, 0.40f, 0.08f, 0.35f);

    [Header("Settings Typography")]

    public Color settingsPrimaryTextColor = new Color(0.23f, 0.14f, 0.31f, 1f); // #3A234F
    public Color settingsSelectorTextColor = new Color(0.10f, 0.23f, 0.38f, 1f); // navy
    public Color settingsMutedTextColor = new Color(0.30f, 0.24f, 0.36f, 0.85f);

    [Header("Common Panels")]
    public Sprite panelYellow;
    public Sprite panelPurple;
    public Sprite headerYellow;
    public Sprite headerPurple;
    public Sprite insideYellow;
    public Sprite insidePurple;

    [Header("Common Buttons")]
    public Sprite buttonYellow;
    public Sprite buttonGreen;
    public Sprite buttonBlue;
    public Sprite buttonRed;
    public Sprite buttonWhite;
    public Sprite buttonBlack;
    public Sprite buttonGrey;
    public Sprite closeButton;
    [Header("Settings")]
    public Sprite settingsBackground;
    public Sprite settingsHeader;
    public Sprite settingsToggleOn;
    public Sprite settingsToggleOff;
    public Sprite settingsLanguageBg;
    public Sprite settingsBackToLevels;

    [Header("Home & Economy Icons")]
    public Sprite homeBackground;
    public Sprite homeLogo;
    public Sprite playButtonFrame;
    public Sprite homeSettingsButton;
    public Sprite iconBackButton;
    public Sprite homeSideFrame;
    public Sprite homeBottomNavBar;
    public Sprite homeNavTabActive;
    public Sprite homeBadgePill;
    public Sprite commonPillBar;
    public Sprite commonInsideCard;
    public Sprite shopCoinsBag;
    public Sprite shopCoinsPile;
    public Sprite shopBundleChest;
    public Sprite shopSuperCart;
    public Sprite iconCoin;
    public Sprite iconHeart;
    public Sprite iconHeartInfinite;
    public Sprite iconPlus;
    public Sprite iconShop;
    public Sprite iconHome;
    public Sprite iconLevels;
    public Sprite iconDailyChest;
    public Sprite iconStreakFlame;
    public Sprite iconHelp;
}
