using DG.Tweening;
using UnityEngine;

public class Cell : MonoBehaviour
{
    [HideInInspector] public Color Color;
    [HideInInspector] public Vector2Int Position;

    public bool IsStartTweenPlaying => startAnimation.IsActive();
    public bool IsStartMovePlaying => startMoveAnimation.IsActive();
    public bool hasSelectedMoveFinished => !selectedMoveAnimation.IsActive();
    public bool hasMoveFinished => !moveAnimation.IsActive();

    [SerializeField] private SpriteRenderer _bgSprite;
    [SerializeField] private SpriteRenderer _lockDotRenderer;
    [SerializeField] private float _startScaleDelay = 0.04f;
    [SerializeField] private float _startScaleTime = 0.2f;
    [SerializeField] private float _startMoveAnimationTime = 0.32f;
    [SerializeField] private float _selectedMoveAnimationTime = 0.16f;
    [SerializeField] private float _moveAnimationTime = 0.32f;

    private Tween startAnimation;
    private Tween startMoveAnimation;
    private Tween selectedMoveAnimation;
    private Tween moveAnimation;
    private Tween hintColorTween;
    private Tween hintDotTween;
    private Tween winTween;

    private Vector3 _lockDotBaseScale;
    private bool _lockDotBaseScaleCached;

    // Çizim sırası: duran hücre 0 (kilit noktası 1), öne çıkan hücre 2 (kilit noktası 3).
    // Böylece sürüklenen/hareket eden hücre diğer hücrelerin kilit noktalarının üstünden geçer.
    private const int FRONT = 2;
    private const int BACK = 0;
    private const int LockDotOffset = 1;

    private void SetSortingOrder(int order)
    {
        _bgSprite.sortingOrder = order;
        if (_lockDotRenderer != null) _lockDotRenderer.sortingOrder = order + LockDotOffset;
    }
    private const float HintLockDotScaleMultiplier = 1.35f;
    private const float HintDotPopDuration = 0.25f;
    private const float HintHighlightWhiteBlend = 0.35f;
    private const float HintHighlightHalfDuration = 0.2f;

    private void Awake()
    {
        CacheLockDotBaseScale();
    }

    private void CacheLockDotBaseScale()
    {
        if (!_lockDotBaseScaleCached && _lockDotRenderer != null)
        {
            _lockDotBaseScale = _lockDotRenderer.transform.localScale;
            _lockDotBaseScaleCached = true;
        }
    }

    public void Init(Color color, int x, int y, bool isLocked = false)
    {
        Color = color;
        hintColorTween?.Kill();
        winTween?.Kill();
        _bgSprite.color = Color;
        if (_lockDotRenderer != null)
        {
            // Önceki ipucu kilidi görünümünü temizle (hücre yeniden kullanılırsa level kilidi noktası doğru ölçekte kalsın).
            hintDotTween?.Kill();
            CacheLockDotBaseScale();
            _lockDotRenderer.transform.localScale = _lockDotBaseScale;
            _lockDotRenderer.gameObject.SetActive(isLocked);
            if (isLocked)
            {
                float luminance = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
                _lockDotRenderer.color = luminance > 0.55f
                    ? new Color(0.004f, 0.086f, 0.118f, 0.75f)
                    : new Color(1f, 1f, 1f, 0.85f); // alfa da sıfırlanır (kutlama solması sonrası)
            }
        }
        SetSortingOrder(BACK);
        Position = new Vector2Int(x, y);
        transform.localPosition = new Vector3(x, y, 0);
        transform.localScale = Vector3.zero;
        float delay = (x + y) * _startScaleDelay;
        startAnimation?.Kill(); // complete=false: onComplete tetiklenmez
        startAnimation = transform.DOScale(1f, _startScaleTime).SetLink(gameObject);
        startAnimation.SetEase(Ease.OutExpo);
        startAnimation.SetDelay(0.5f + delay);
        startAnimation.Play();
    }

    // Kazanma dalgası: ölçek vurgusu + parlama. Gecikme çağıran tarafından hesaplanır.
    public void PlayWinWave(float delay)
    {
        hintColorTween?.Kill();
        winTween?.Kill();
        transform.localScale = Vector3.one;
        bool hasBg = _bgSprite != null;
        if (hasBg) _bgSprite.color = Color;

        float half = WinCelebrationTiming.CellPulse * 0.5f;

        Sequence seq = DOTween.Sequence();
        seq.Insert(0f, transform.DOScale(1.08f, half).SetEase(Ease.OutSine));
        seq.Insert(half, transform.DOScale(1f, half).SetEase(Ease.InSine));
        if (hasBg)
        {
            UnityEngine.Color shimmer = UnityEngine.Color.Lerp(Color, UnityEngine.Color.white, 0.30f);
            shimmer.a = Color.a;
            seq.Insert(0f, _bgSprite.DOColor(shimmer, half).SetEase(Ease.OutSine));
            seq.Insert(half, _bgSprite.DOColor(Color, half).SetEase(Ease.InSine));
        }
        seq.SetDelay(delay);
        seq.SetLink(gameObject);
        seq.OnComplete(() =>
        {
            if (_bgSprite != null) _bgSprite.color = Color;
            transform.localScale = Vector3.one;
        });
        winTween = seq;
        seq.Play();
    }

    // Kilit noktasını (level veya ipucu kilidi) söndürüp gizler.
    public void HideLockDot(float duration)
    {
        if (_lockDotRenderer == null || !_lockDotRenderer.gameObject.activeSelf) return;

        hintDotTween?.Kill();
        GameObject dot = _lockDotRenderer.gameObject;
        hintDotTween = _lockDotRenderer.DOFade(0f, duration)
            .SetLink(gameObject)
            .OnComplete(() => dot.SetActive(false));
        hintDotTween.Play();
    }

    public void AnimateStartPosition()
    {
        startMoveAnimation?.Kill();
        startMoveAnimation = transform.DOLocalMove(
            new Vector3(Position.x, Position.y, 0), _startMoveAnimationTime).SetLink(gameObject);
        startMoveAnimation.SetEase(Ease.InSine);
        startMoveAnimation.Play();
    }

    public void SelectedMoveStart()
    {
        SetSortingOrder(FRONT);
        transform.localScale = Vector3.one * 1.2f;
    }

    public void SelectedMove(Vector2 offset)
    {
        transform.localPosition = Position + offset;
        float minX = 0f;
        float maxX = GameManager.Cols - 1;
        float minY = 0f;
        float maxY = GameManager.Rows - 1;
        Vector2 pos = transform.localPosition;
        if (pos.x < minX)
        {
            pos.x = minX;
        }
        if (pos.x > maxX)
        {
            pos.x = maxX;
        }
        if (pos.y < minY)
        {
            pos.y = minY;
        }
        if (pos.y > maxY)
        {
            pos.y = maxY;
        }
        transform.localPosition = pos;
    }

    public void SelectedMoveEnd()
    {
        selectedMoveAnimation?.Kill();
        selectedMoveAnimation = transform.DOLocalMove(
            new Vector3(Position.x, Position.y, 0f),
            _selectedMoveAnimationTime
            ).SetLink(gameObject);
        selectedMoveAnimation.onComplete = () =>
        {
            SetSortingOrder(BACK);
            transform.localScale = Vector3.one;
        };
        selectedMoveAnimation.Play();
    }

    public void MoveEnd()
    {
        SetSortingOrder(FRONT);
        moveAnimation?.Kill();
        moveAnimation = transform.DOLocalMove(
            new Vector3(Position.x, Position.y, 0f),
            _moveAnimationTime
            ).SetLink(gameObject);
        moveAnimation.onComplete = () =>
        {
            SetSortingOrder(BACK);
        };
        moveAnimation.Play();
    }

    public void SetHintLocked()
    {
        if (_lockDotRenderer == null)
        {
            return;
        }

        CacheLockDotBaseScale();

        float luminance = 0.2126f * Color.r + 0.7152f * Color.g + 0.0722f * Color.b;
        _lockDotRenderer.color = luminance > 0.55f
            ? new UnityEngine.Color(0.004f, 0.086f, 0.118f, 1f)
            : new UnityEngine.Color(1f, 1f, 1f, 1f);

        _lockDotRenderer.gameObject.SetActive(true);

        Vector3 targetScale = new Vector3(
            _lockDotBaseScale.x * HintLockDotScaleMultiplier,
            _lockDotBaseScale.y * HintLockDotScaleMultiplier,
            _lockDotBaseScale.z);

        hintDotTween?.Kill();
        _lockDotRenderer.transform.localScale = Vector3.zero;
        hintDotTween = _lockDotRenderer.transform.DOScale(targetScale, HintDotPopDuration)
            .SetEase(Ease.OutBack)
            .SetLink(gameObject);
        hintDotTween.Play();
    }

    public void PlayHintHighlight()
    {
        if (_bgSprite == null)
        {
            return;
        }

        hintColorTween?.Kill();
        _bgSprite.color = Color;

        UnityEngine.Color highlightColor = UnityEngine.Color.Lerp(Color, UnityEngine.Color.white, HintHighlightWhiteBlend);
        highlightColor.a = Color.a;

        hintColorTween = _bgSprite.DOColor(highlightColor, HintHighlightHalfDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(2, LoopType.Yoyo)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                if (_bgSprite != null)
                {
                    _bgSprite.color = Color;
                }
            });
        hintColorTween.Play();
    }
}
