using CoreKit;
using InGame.Stage;
using UnityEngine;

namespace InGame.Player
{

    public class PlayerControl : MonoBehaviour
    {
        [SerializeField] private Rigidbody _playerRigidbody;
        [SerializeField] private float _gravityPower;
        [SerializeField] private ParticleSystem _dustCloudEffect;
        [Header("Ground")]
        [SerializeField] private CapsuleCollider _capsuleCollider;
        [SerializeField] private float _groundDistance;
        [SerializeField] private LayerMask _groundLayer;
        [Header("Move")]
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private float _moveSpeed = 5f;
        [SerializeField] private float _dashSpeed = 10f;
        [SerializeField] private float _lookSpeed = 5f;
        [Header("Slope")]
        [SerializeField] private float _slopeRayPos;
        [SerializeField] private float _slopeRayDistance;
        [Header("Step")]
        [Tooltip("登れる段差の最大の高さ")]
        [SerializeField] private float _stepMaxHeight = 0.4f;
        [Tooltip("足元からどれだけ上で段差(壁)を検知するか")]
        [SerializeField] private float _stepLowOffset = 0.05f;
        [Tooltip("カプセルの外側にどれだけ先まで段差を探すか")]
        [SerializeField] private float _stepCheckDistance = 0.15f;
        [Tooltip("段差を登る速さ (m/s)")]
        [SerializeField] private float _stepUpSpeed = 6f;
        [Tooltip("段差を登った直後に重力を止めて前進を続ける時間(秒)")]
        [SerializeField] private float _stepGraceTime = 0.15f;
        [Header("Ladder")]
        [SerializeField] private LadderMovement _ladderMovement;

        private Vector3 _velocity;
        private bool _isGround;

        //段差を登った直後の猶予タイマー(0より大きい間は重力を止める)
        private float _stepGraceTimer;

        //段差検知に使うRayの角度(正面と左右45度)
        private static readonly float[] StepRayAngles = { 0f, 45f, -45f };

        //これより上向きの面は「歩ける面」として扱う(約45度)
        private const float WalkableNormalY = 0.7f;

        //うごく床インターフェース(乗っていない場合は null)
        private IMovingFloor _movingFloor;

        /// <summary> 移動不可にする </summary>
        public readonly FlagRegistry IgnoreMoveInput = new();

        public bool IsGround => _isGround;

        private void Start()
        {
            _dustCloudEffect.Pause();
            _ladderMovement.Initialize(this.transform, () =>
            {
                _playerRigidbody.isKinematic = false;
            });
        }

        private void Update()
        {
            if (!_ladderMovement.IsTransit && _ladderMovement.FindLadder())
            {
                _ladderMovement.OnStart();
                _playerRigidbody.isKinematic = true;
            }

            if (_ladderMovement.IsTransit)
            {
                _ladderMovement.OnUpdate();
                LookPlayer(_ladderMovement.GetLookDirection());
            }
        }

        private void FixedUpdate()
        {
            var forward = _cameraTransform.forward;
            var right = _cameraTransform.right;

            forward.y = 0f;
            right.y = 0f;

            forward.Normalize();
            right.Normalize();

            var input = InputService.Player.Move.Value;

            if (IgnoreMoveInput.Flag || _ladderMovement.IsTransit) input = Vector2.zero;

            var direction = input.x * right + input.y * forward;

            var moveVector = CalculateMovementVector(direction);
            MovePlayer(moveVector);

            if (direction.magnitude > 0f)
            {
                LookPlayer(direction);
            }

            GroundCheck();
            StepUp(direction);
            AddGravity();
            ApplyVelocity();
        }

        /// <summary>
        /// カプセルコライダーの最下点(ワールド座標)
        /// </summary>
        private Vector3 GetCapsuleBottom()
        {
            return _capsuleCollider.transform.TransformPoint(
                _capsuleCollider.center -
                Vector3.up * (_capsuleCollider.height * 0.5f));
        }

        /// <summary>
        /// 接地判定
        /// </summary>
        private void GroundCheck()
        {
            Vector3 bottomPosition = GetCapsuleBottom();

            bottomPosition += Vector3.up * 0.01f;

            float radius = _capsuleCollider.radius * 0.9f;

            Vector3 point1 = bottomPosition + transform.up * radius;
            Vector3 point2 = point1 + transform.up * 0.01f;

            //あたっているものを取得
            _isGround = Physics.CapsuleCast(
                point1,
                point2,
                radius,
                -transform.up,
                out var hit,
                _groundDistance,
                _groundLayer
            );

            //うごく床だった場合うごく床のインターフェースを保存
            _movingFloor = _isGround ? hit.collider.GetComponentInParent<IMovingFloor>() : null;
        }

        /// <summary>
        /// 進行方向に登れる段差があれば、少しずつ持ち上げて乗り越える
        /// </summary>
        private void StepUp(Vector3 direction)
        {
            _stepGraceTimer = Mathf.Max(0f, _stepGraceTimer - Time.fixedDeltaTime);

            //入力がない時は何もしない
            if (direction.sqrMagnitude < 0.0001f) return;

            //空中では登らない(登っている最中は猶予タイマーで継続する)
            if (!_isGround && _stepGraceTimer <= 0f) return;

            Vector3 moveDirection = direction.normalized;

            //正面と左右斜めのRayで段差を探す
            float stepHeight = 0f;
            bool found = false;
            foreach (float angle in StepRayAngles)
            {
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * moveDirection;
                if (TryGetStepHeight(dir, out stepHeight))
                {
                    found = true;
                    break;
                }
            }

            if (!found) return;

            //段差の高さを超えない範囲で、一定速度で持ち上げる
            float lift = Mathf.Min(stepHeight, _stepUpSpeed * Time.fixedDeltaTime);
            _playerRigidbody.position += Vector3.up * lift;

            //登っている間は接地が外れても重力で落とさない
            _stepGraceTimer = _stepGraceTime;
        }

        /// <summary>
        /// dir 方向に登れる段差があるか調べ、あれば足元からの高さを返す
        /// </summary>
        private bool TryGetStepHeight(Vector3 dir, out float stepHeight)
        {
            stepHeight = 0f;

            Vector3 bottom = GetCapsuleBottom();
            float distance = _capsuleCollider.radius + _stepCheckDistance;

            //下側のRay: 足元すぐ上で段差の壁に当たるか
            Vector3 lowerOrigin = bottom + Vector3.up * _stepLowOffset;
            //上側のRay: 登れる高さの上限で壁に当たらないか
            Vector3 upperOrigin = bottom + Vector3.up * _stepMaxHeight;

            Debug.DrawRay(lowerOrigin, dir * distance, Color.red);
            Debug.DrawRay(upperOrigin, dir * distance, Color.blue);

            if (!Physics.Raycast(lowerOrigin, dir, out var lowerHit, distance,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //なだらかな坂は CalculateMovementVector 側に任せる
            if (lowerHit.normal.y > WalkableNormalY) return false;

            //上側にも壁があるなら高すぎて登れない
            if (Physics.Raycast(upperOrigin, dir, distance,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //壁の少し奥から真下にRayを飛ばして、段差の上面の高さを測る
            Vector3 inward = -Vector3.ProjectOnPlane(lowerHit.normal, Vector3.up).normalized;
            Vector3 topOrigin = lowerHit.point + inward * 0.05f;
            topOrigin.y = upperOrigin.y;

            if (!Physics.Raycast(topOrigin, Vector3.down, out var topHit, _stepMaxHeight,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //上面が歩けない角度なら登らない
            if (topHit.normal.y < WalkableNormalY) return false;

            stepHeight = topHit.point.y - bottom.y;
            return stepHeight > 0.01f && stepHeight <= _stepMaxHeight;
        }

        private void MovePlayer(Vector3 direction)
        {

            float speed;
            bool isDash = InputService.Player.Dash.Key;

            if (isDash)
            {
                speed = _dashSpeed;

                if (direction.magnitude > 0f && _dustCloudEffect.isStopped)
                    _dustCloudEffect.Play();
            }
            else
            {
                speed = _moveSpeed;

                if (!_dustCloudEffect.isStopped)
                    _dustCloudEffect.Stop();
            }

            Vector3 move = direction * speed; //* Time.fixedDeltaTime;
            _velocity = move;


        }

        private void AddGravity()
        {
            //段差を登っている間(猶予中)は重力を止めて、前進の速度を保つ
            if (!_isGround && _stepGraceTimer <= 0f)
            {
                _velocity = -Vector3.up * _gravityPower;
            }
        }

        private void ApplyVelocity()
        {
            //うごく床にのっていた場合 _velocityにうごく床のPowerを加算
            if (_movingFloor != null)
            {
                _velocity += _movingFloor.Power;
            }

            //velocity適応
            _playerRigidbody.linearVelocity = _velocity;
        }

        private void LookPlayer(Vector3 direction)
        {
            if (direction == Vector3.zero) return;

            Quaternion from = transform.rotation;
            Quaternion to = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(from, to, _lookSpeed * Time.deltaTime);
        }

        private Vector3 CalculateMovementVector(Vector3 vector)
        {
            Vector3 rayPosition = this.transform.position + this.transform.forward * _slopeRayPos;
            var ray = new Ray(rayPosition, -this.transform.up);

            Debug.DrawRay(ray.origin, ray.direction * _slopeRayDistance, Color.green);

            //前方から下に向けてRayを飛ばす
            if (!Physics.Raycast(ray, out var hit, _slopeRayDistance))
                return vector;//Hitしなければ移動ベクトルを返す

            //坂ベクトルを返す
            Vector3 planeVector = Vector3.ProjectOnPlane(vector, hit.normal);
            planeVector.Normalize();
            Debug.DrawLine(this.transform.position, this.transform.position + planeVector);
            return planeVector;
        }
    }
}