using DG.Tweening;
using InGame.Gimmick;
using InGame.Player;
using UnityEngine;

public class ItemDropPlant : PlantBase, IInteractable
{
    [Header("引き抜き")]
    [Tooltip("アイテムが出るまでに必要な引き抜き回数")]
    [SerializeField] private int _requiredPullCount = 3;
    [Tooltip("引き抜き中にプレイヤーが動けなくなる時間（秒）")]
    [SerializeField] private float _pullDuration = 0.8f;
    [Tooltip("マテリアルを変えたい葉の GameObject（PlantBase の Leaves Object と同じものを登録）")]
    [SerializeField] private GameObject _stageLeavesObject;
    [Tooltip("途中段階のマテリアル（1回目=要素0、2回目=要素1…）")]
    [SerializeField] private Material[] _pullStageMaterials;
    [SerializeField] private PlayerControl _player;

    [Header("出現させるもの")]
    [SerializeField] private GameObject _spawnObject;

    [Header("出現位置・着地位置（この植物からのローカル相対）")]
    [Tooltip("出現開始位置")]
    [SerializeField] private Vector3 _spawnOffset = new Vector3(0f, 0.5f, 0f);
    [Tooltip("最終的に着地する位置（頭上）")]
    [SerializeField] private Vector3 _landOffset = new Vector3(0f, 1f, 0f);

    [Header("アニメーション")]
    [Tooltip("着地位置からさらにどれだけ上昇するか")]
    [SerializeField] private float _riseHeight = 1.5f;
    [SerializeField] private float _riseDuration = 0.6f;
    [SerializeField] private float _fallDuration = 0.8f;
    [Tooltip("上昇中の回転量（デフォルトはY軸1回転）")]
    [SerializeField] private Vector3 _rotation = new Vector3(0f, 360f, 0f);
    [SerializeField] private Ease _riseEase = Ease.OutQuad;
    [SerializeField] private Ease _fallEase = Ease.InOutSine;

    private int _pullCount;
    private bool _isPulling;
    private bool _hasSpawned;

    [SerializeField] private float _interactDuration = 0.1f;
    public float InteractDuration => _interactDuration;

    private void Start()
    {
        _pullCount = 0;
        _isPulling = false;
        _hasSpawned = false;
        _requiredPullCount = Mathf.Max(1, _requiredPullCount);

        if (_player == null)
            _player = FindFirstObjectByType<PlayerControl>();

        SetState(true);
    }

    private void OnDestroy()
    {
        if (_isPulling)
            SetPlayerMovable(true);
    }

    public bool CanInteract()
    {

        return !_hasSpawned && !_isPulling && _spawnObject != null;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        _pullCount++;
        _isPulling = true;

        SetPlayerMovable(false);

        bool isFinalPull = _pullCount >= _requiredPullCount;

        if (isFinalPull)
        {
            _hasSpawned = true;
            Spawn();
            SetState(false);
        }
        else
        {
            ApplyLeavesMaterial(_pullCount - 1);
        }

        DOVirtual.DelayedCall(_pullDuration, OnPullFinished)
                 .SetLink(gameObject);
    }

    private void OnPullFinished()
    {
        _isPulling = false;
        SetPlayerMovable(true);
    }

    private void ApplyLeavesMaterial(int index)
    {
        if (_stageLeavesObject == null || _pullStageMaterials == null)
            return;

        if (index < 0 || index >= _pullStageMaterials.Length || _pullStageMaterials[index] == null)
            return;

        foreach (Renderer r in _stageLeavesObject.GetComponentsInChildren<Renderer>())
            r.material = _pullStageMaterials[index];
    }

    private void SetPlayerMovable(bool movable)
    {
        //if (_player != null)
        //    _player.IsMovingInteract = movable;
    }

    private void Spawn()
    {
        Vector3 startPos = transform.position + _spawnOffset;
        Vector3 landPos = transform.position + _landOffset;
        Vector3 peakPos = landPos + Vector3.up * _riseHeight;

        GameObject obj = Instantiate(_spawnObject, startPos, transform.rotation);
        Transform t = obj.transform;

        Sequence seq = DOTween.Sequence();

        seq.Append(t.DOMove(peakPos, _riseDuration).SetEase(_riseEase));
        seq.Join(t.DORotate(_rotation, _riseDuration, RotateMode.FastBeyond360)
                  .SetRelative(true)
                  .SetEase(_riseEase));

        seq.Append(t.DOMove(landPos, _fallDuration).SetEase(_fallEase));

        seq.SetLink(obj);
    }
}