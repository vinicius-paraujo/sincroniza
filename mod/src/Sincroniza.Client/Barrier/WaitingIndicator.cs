using System;
using System.Collections;
using System.Collections.Generic;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Barrier;

/// <summary>
/// The on-screen wait: a band at the bottom centre with the title, one mask per player and how to leave,
/// plus a soft glow around the waiting knight. When everyone is there, a large number counts down
/// in the middle of the screen.
/// </summary>
public sealed class WaitingIndicator : MonoBehaviour, IWaitingIndicator
{
    private const float FadeSpeed = 4f;
    private const float StartingPause = 1.1f;
    private const float FlashSeconds = 0.5f;
    private const float MaskSpacing = 64f;

    private static readonly Vector2 MistSize = new Vector2(1460, 410);
    private static readonly Color MistColor = new Color(0.03f, 0.024f, 0.024f, 0.92f);
    private static readonly Vector2 MaskSize = new Vector2(48, 63);

    // The drawn masks stand in until the game's HUD exists to lend its own.
    private readonly List<Image> _masks = new List<Image>();
    private readonly List<GameSpriteGraphic> _gameMasks = new List<GameSpriteGraphic>();
    private readonly List<bool> _shownArrived = new List<bool>();
    private Localizer _texts;
    private CanvasGroup _group;
    private RectTransform _maskRow;
    private Text _title;
    private Text _leaveBefore;
    private Text _leaveAfter;
    private Image _buttonImage;
    private Text _buttonSymbol;
    private GameObject _hint;
    private Image _glow;
    private Image _flash;
    private Text _number;
    private float _targetAlpha;
    private float _countdownEnd = -1f;
    private IReadOnlyList<MaskOwner> _owners = new MaskOwner[0];

    /// <summary>
    /// The atlas each player's mask is drawn from, so it shows that player's HUD; without it every mask is the
    /// HUD's own.
    /// </summary>
    public Func<MaskOwner, Texture> AtlasOf { get; set; }

    public static WaitingIndicator Create(Localizer texts)
    {
        Canvas canvas = UiFactory.Canvas("Sincroniza Waiting Indicator", sortingOrder: 50);
        WaitingIndicator indicator = canvas.gameObject.AddComponent<WaitingIndicator>();
        indicator.Build(canvas.transform, texts);
        return indicator;
    }

    public void Show(IReadOnlyList<MaskOwner> masks, int filled)
    {
        _owners = masks;
        StopCountdown();
        _title.text = _texts.Get("barrier.waiting");
        _hint.SetActive(true);
        RefreshButton();
        SetMasks(filled, masks.Count);
        _targetAlpha = 1f;
    }

    public void Countdown(float seconds)
    {
        _targetAlpha = 1f;
        _title.text = _texts.Get("barrier.starting");
        _hint.SetActive(false);
        SetMasks(_masks.Count, _masks.Count);
        _countdownEnd = Time.unscaledTime + seconds;
    }

    public void FightStarting()
    {
        // After a countdown the announcement was already on screen for its whole length.
        bool counted = _countdownEnd >= 0f;
        StopCountdown();
        _targetAlpha = 1f;
        _group.alpha = 1f;
        _title.text = _texts.Get("barrier.starting");
        _hint.SetActive(false);
        SetMasks(_masks.Count, _masks.Count);
        StartCoroutine(StartFight(counted ? 0f : StartingPause));
    }

    public void Hide()
    {
        StopCountdown();
        _targetAlpha = 0f;
    }

    private void StopCountdown()
    {
        _countdownEnd = -1f;
        _number.enabled = false;
    }

    private void Build(Transform root, Localizer texts)
    {
        _texts = texts;
        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;

        var bottom = new Vector2(0.5f, 0f);
        RectTransform panel = UiFactory.Node(root, "Band", bottom, new Vector2(0, 150), new Vector2(960, 200));
        // The mist reaches well past the panel so its fade never shows an edge.
        UiFactory.Image(panel, "Background", DrawnSprites.Mist, MistColor, Vector2.zero, MistSize);

        _title = UiFactory.Text(panel, "Title", GameFonts.Title, 44, Palette.LilacWhite, new Vector2(0, 58), new Vector2(900, 56));
        _maskRow = UiFactory.Node(panel, "Masks", new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(400, 64));
        BuildHint(panel);

        _glow = UiFactory.Image(root, "Glow", DrawnSprites.Glow, Palette.Amber * new Color(1, 1, 1, 0.45f), Vector2.zero, new Vector2(190, 280));
        _flash = UiFactory.Image(root, "Flash", null, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(4000, 4000));
        _number = UiFactory.Text(root, "Countdown", GameFonts.Title, 220, Palette.LilacWhite, new Vector2(0, 110), new Vector2(400, 280));
        _number.verticalOverflow = VerticalWrapMode.Overflow;
        _number.enabled = false;
    }

    private void BuildHint(Transform panel)
    {
        _hint = UiFactory.Node(panel, "Leave", new Vector2(0.5f, 0.5f), new Vector2(0, -72), new Vector2(800, 44)).gameObject;
        HorizontalLayoutGroup layout = _hint.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 10;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        _leaveBefore = UiFactory.Text(_hint.transform, "Before", GameFonts.Body, 28, Palette.LilacWhite, Vector2.zero, Vector2.zero);
        _leaveBefore.fontStyle = FontStyle.Italic;

        RectTransform button = UiFactory.Node(_hint.transform, "Button", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
        button.gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
        _buttonImage = UiFactory.Image(button, "Sprite", null, Color.white, Vector2.zero, new Vector2(40, 40));
        _buttonSymbol = UiFactory.Text(button, "Symbol", GameFonts.Title, 22, Palette.LilacWhite, Vector2.zero, new Vector2(40, 40));

        _leaveAfter = UiFactory.Text(_hint.transform, "After", GameFonts.Body, 28, Palette.LilacWhite, Vector2.zero, Vector2.zero);
        _leaveAfter.fontStyle = FontStyle.Italic;
    }

    // The button follows the player's own binding and switches between keyboard and controller.
    private void RefreshButton()
    {
        _leaveBefore.text = _texts.Get("barrier.leave.before");
        _leaveAfter.text = _texts.Get("barrier.leave.after");

        UIButtonSkins skins = UIManager.instance != null ? UIManager.instance.uiButtonSkins : null;
        ButtonSkin skin = skins != null ? skins.GetButtonSkinFor(GlobalEnums.HeroActionButton.DASH) : null;
        _buttonImage.sprite = skin?.sprite;
        _buttonImage.enabled = skin?.sprite != null;
        _buttonSymbol.text = skin?.symbol ?? string.Empty;
    }

    private void SetMasks(int filled, int total)
    {
        while (_masks.Count < total)
        {
            Image drawn = UiFactory.Image(_maskRow, "Mask", DrawnSprites.MaskOutline, Palette.Amber, Vector2.zero, MaskSize);
            GameSpriteGraphic game = new GameObject("Game Mask", typeof(RectTransform)).AddComponent<GameSpriteGraphic>();
            game.rectTransform.SetParent(drawn.rectTransform, false);
            game.raycastTarget = false;
            _masks.Add(drawn);
            _gameMasks.Add(game);
        }

        tk2dSpriteDefinition full = GameMaskSprites.Full;
        tk2dSpriteDefinition empty = GameMaskSprites.Empty;
        bool fromGame = full != null && empty != null;
        // One scale for both, so an empty slot keeps the size it has next to a full one in the HUD.
        float unitsPerPixel = fromGame ? full.boundsData[1].y / MaskSize.y : 0f;

        for (int i = 0; i < _masks.Count; i++)
        {
            Image mask = _masks[i];
            mask.gameObject.SetActive(i < total);
            mask.rectTransform.anchoredPosition = new Vector2((i - (total - 1) / 2f) * MaskSpacing, 0);
            bool arrived = i < filled;
            mask.enabled = !fromGame;
            _gameMasks[i].enabled = fromGame;
            if (fromGame)
            {
                _gameMasks[i].Atlas = i < _owners.Count ? AtlasOf?.Invoke(_owners[i]) : null;
                ShowGameMask(i, arrived, full, empty, unitsPerPixel);
            }
            mask.sprite = arrived ? DrawnSprites.MaskFilled : DrawnSprites.MaskOutline;
            mask.color = arrived ? Palette.LilacWhite : Palette.Amber * new Color(1, 1, 1, 0.7f);
        }
    }

    // A mask that fills while the band is shown plays the HUD's refill, as when the knight heals.
    private void ShowGameMask(int index, bool arrived, tk2dSpriteDefinition full, tk2dSpriteDefinition empty, float unitsPerPixel)
    {
        bool fills = arrived && _shownArrived.Count > index && !_shownArrived[index] && _targetAlpha > 0f;
        tk2dSpriteAnimationClip refill = GameMaskSprites.Refill;
        if (fills && refill != null && refill.frames.Length > 0) _gameMasks[index].Play(refill, full, unitsPerPixel);
        else _gameMasks[index].Show(arrived ? full : empty, unitsPerPixel);

        while (_shownArrived.Count <= index) _shownArrived.Add(false);
        _shownArrived[index] = arrived;
    }

    private IEnumerator StartFight(float pause)
    {
        if (pause > 0f) yield return new WaitForSecondsRealtime(pause);

        for (float t = 0f; t < FlashSeconds; t += Time.unscaledDeltaTime)
        {
            _flash.color = new Color(1, 1, 1, 0.7f * Mathf.Sin(Mathf.PI * t / FlashSeconds));
            if (t > FlashSeconds / 2f)
            {
                _group.alpha = 0f;
                _targetAlpha = 0f;
            }

            yield return null;
        }

        // A frame of half a second or more, common while a fight starts, can end the flash before its middle;
        // the band must still go, or it stays on screen for the whole fight.
        _group.alpha = 0f;
        _targetAlpha = 0f;
        _flash.color = new Color(1, 1, 1, 0);
    }

    private void Update()
    {
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, FadeSpeed * Time.unscaledDeltaTime);
        FollowKnight();
        ShowNumber();
    }

    // Each second starts large and settles, like a stamp; the last one stays until the server releases.
    private void ShowNumber()
    {
        if (_countdownEnd < 0f) return;
        float left = Mathf.Max(0f, _countdownEnd - Time.unscaledTime);
        int second = Mathf.Max(1, Mathf.CeilToInt(left));
        float into = Mathf.Clamp01(second - left);
        _number.enabled = true;
        _number.text = second.ToString();
        _number.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(into / 0.2f));
        _number.color = Palette.LilacWhite * new Color(1, 1, 1, left > 0f ? Mathf.Clamp01(into / 0.15f) : 1f);
    }

    // The glow pulses slowly around the knight, which is held in place while waiting.
    private void FollowKnight()
    {
        HeroController hero = HeroController.instance;
        Camera camera = GameCameras.instance != null ? GameCameras.instance.mainCamera : null;
        _glow.enabled = hero != null && camera != null && _targetAlpha > 0f;
        if (!_glow.enabled)
        {
            return;
        }

        Vector3 screen = camera.WorldToScreenPoint(hero.transform.position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out Vector2 local);
        _glow.rectTransform.anchoredPosition = local;
        _glow.color = Palette.Amber * new Color(1, 1, 1, 0.5f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.6f));
    }
}
