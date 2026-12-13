using DG.Tweening;
using UnityEngine;

/// <summary>Öğretici level'da ilk takas için GridParent local uzayında küçük hedef halkaları ve tıklayan el imlecini oynatır.</summary>
public class TutorialGuide : MonoBehaviour
{
    [SerializeField] private Transform _hand;
    [SerializeField] private Transform _ringA;
    [SerializeField] private Transform _ringB;
    [SerializeField] private Vector3 _handOffset = new Vector3(0.14f, -0.18f, 0f);

    private Sequence seq;

    public void Setup(Vector2Int from, Vector2Int to)
    {
        Vector3 a = new Vector3(from.x, from.y, 0f);
        Vector3 b = new Vector3(to.x, to.y, 0f);

        if (_ringA != null) _ringA.localPosition = a;
        if (_ringB != null) _ringB.localPosition = b;
        if (_hand != null)
        {
            _hand.localPosition = a + _handOffset;
            _hand.localScale = Vector3.one * 0.28f;
        }

        seq?.Kill();
        if (_hand == null) return;

        seq = DOTween.Sequence()
            .AppendInterval(0.25f)
            .Append(_hand.DOScale(0.23f, 0.14f).SetEase(Ease.OutQuad))
            .Append(_hand.DOLocalMove(b + _handOffset, 0.75f).SetEase(Ease.InOutCubic))
            .Append(_hand.DOScale(0.28f, 0.14f).SetEase(Ease.OutQuad))
            .AppendInterval(0.4f)
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject);
        seq.Play();
    }

    public void SetVisible(bool on)
    {
        if (gameObject.activeSelf != on)
            gameObject.SetActive(on);
    }
}
