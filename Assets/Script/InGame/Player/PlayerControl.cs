using InGame.Stage;
using Input;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;

namespace InGame.Player
{

    public class PlayerControl : MonoBehaviour
    {
        [SerializeField] private Rigidbody _playerRigidbody;
        [SerializeField] private float _gravityPower;
        [Header("Ground")]
        [SerializeField] private CapsuleCollider _capsuleCollider;
        [SerializeField] private float _groundDistance;
        [SerializeField] private LayerMask _groundLayer;
        [Header("Move")]
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private float _moveSpeed = 5f;
        [SerializeField] private float _lookSpeed = 5f;
        [Header("Slope")]
        [SerializeField] private float _slopeRayPos;
        [SerializeField] private float _slopeRayDistance;
        [Header("Step")]
        [Tooltip("逋ｻ繧後ｋ谿ｵ蟾ｮ縺ｮ譛螟ｧ縺ｮ鬮倥＆")]
        [SerializeField] private float _stepMaxHeight = 0.4f;
        [Tooltip("雜ｳ蜈�°繧峨←繧後□縺台ｸ翫〒谿ｵ蟾ｮ(螢)繧呈､懃衍縺吶ｋ縺")]
        [SerializeField] private float _stepLowOffset = 0.05f;
        [Tooltip("繧ｫ繝励そ繝ｫ縺ｮ螟門�縺ｫ縺ｩ繧後□縺大�縺ｾ縺ｧ谿ｵ蟾ｮ繧呈爾縺吶°")]
        [SerializeField] private float _stepCheckDistance = 0.15f;
        [Tooltip("谿ｵ蟾ｮ繧堤匳繧矩溘＆ (m/s)")]
        [SerializeField] private float _stepUpSpeed = 6f;
        [Tooltip("谿ｵ蟾ｮ繧堤匳縺｣縺溽峩蠕後↓驥榊鴨繧呈ｭ｢繧√※蜑埼ｲ繧堤ｶ壹￠繧区凾髢(遘)")]
        [SerializeField] private float _stepGraceTime = 0.15f;
        [Header("Ladder")]
        [SerializeField] private LadderMovement _ladderMovement;

        private Vector3 _velocity;
        private bool _isGround;

        //谿ｵ蟾ｮ繧堤匳縺｣縺溽峩蠕後�迪ｶ莠医ち繧､繝槭�(0繧医ｊ螟ｧ縺阪＞髢薙�驥榊鴨繧呈ｭ｢繧√ｋ)
        private float _stepGraceTimer;

        //谿ｵ蟾ｮ讀懃衍縺ｫ菴ｿ縺�ay縺ｮ隗貞ｺｦ(豁｣髱｢縺ｨ蟾ｦ蜿ｳ45蠎ｦ)
        private static readonly float[] StepRayAngles = { 0f, 45f, -45f };

        //縺薙ｌ繧医ｊ荳雁髄縺阪�髱｢縺ｯ縲梧ｭｩ縺代ｋ髱｢縲阪→縺励※謇ｱ縺(邏45蠎ｦ)
        private const float WalkableNormalY = 0.7f;

        //縺�＃縺丞ｺ翫う繝ｳ繧ｿ繝ｼ繝輔ぉ繝ｼ繧ｹ(荵励▲縺ｦ縺�↑縺�ｴ蜷医� null)
        private IMovingFloor _movingFloor;

        public bool IsMovingInteract = true;

        public bool IsGround => _isGround;

        //void Update()
        //{
        //    //_dustCloudEffect.Pause();
        //    //_ladderMovement.Initialize(this.transform, () =>
        //    //{
        //    //    _playerRigidbody.isKinematic = false;
        //    //});
        //}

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

            var input = InputManager.Move.normalized;
            if (!IsMovingInteract) input = Vector2.zero;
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
        /// 繧ｫ繝励そ繝ｫ繧ｳ繝ｩ繧､繝繝ｼ縺ｮ譛荳狗せ(繝ｯ繝ｼ繝ｫ繝牙ｺｧ讓)
        /// </summary>
        private Vector3 GetCapsuleBottom()
        {
            return _capsuleCollider.transform.TransformPoint(
                _capsuleCollider.center -
                Vector3.up * (_capsuleCollider.height * 0.5f));
        }

        /// <summary>
        /// 謗･蝨ｰ蛻､螳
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
        /// 騾ｲ陦梧婿蜷代↓逋ｻ繧後ｋ谿ｵ蟾ｮ縺後≠繧後�縲∝ｰ代＠縺壹▽謖√■荳翫￡縺ｦ荵励ｊ雜翫∴繧
        /// </summary>
        private void StepUp(Vector3 direction)
        {
            _stepGraceTimer = Mathf.Max(0f, _stepGraceTimer - Time.fixedDeltaTime);

            //蜈･蜉帙′縺ｪ縺�凾縺ｯ菴輔ｂ縺励↑縺
            if (direction.sqrMagnitude < 0.0001f) return;

            //遨ｺ荳ｭ縺ｧ縺ｯ逋ｻ繧峨↑縺(逋ｻ縺｣縺ｦ縺�ｋ譛荳ｭ縺ｯ迪ｶ莠医ち繧､繝槭�縺ｧ邯咏ｶ壹☆繧)
            if (!_isGround && _stepGraceTimer <= 0f) return;

            Vector3 moveDirection = direction.normalized;

            //豁｣髱｢縺ｨ蟾ｦ蜿ｳ譁懊ａ縺ｮRay縺ｧ谿ｵ蟾ｮ繧呈爾縺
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

            //谿ｵ蟾ｮ縺ｮ鬮倥＆繧定ｶ�∴縺ｪ縺�ｯ�峇縺ｧ縲∽ｸ螳夐溷ｺｦ縺ｧ謖√■荳翫￡繧
            float lift = Mathf.Min(stepHeight, _stepUpSpeed * Time.fixedDeltaTime);
            _playerRigidbody.position += Vector3.up * lift;

            //逋ｻ縺｣縺ｦ縺�ｋ髢薙�謗･蝨ｰ縺悟､悶ｌ縺ｦ繧る㍾蜉帙〒關ｽ縺ｨ縺輔↑縺
            _stepGraceTimer = _stepGraceTime;
        }

        /// <summary>
        /// dir 譁ｹ蜷代↓逋ｻ繧後ｋ谿ｵ蟾ｮ縺後≠繧九°隱ｿ縺ｹ縲√≠繧後�雜ｳ蜈�°繧峨�鬮倥＆繧定ｿ斐☆
        /// </summary>
        private bool TryGetStepHeight(Vector3 dir, out float stepHeight)
        {
            stepHeight = 0f;

            Vector3 bottom = GetCapsuleBottom();
            float distance = _capsuleCollider.radius + _stepCheckDistance;

            //荳句�縺ｮRay: 雜ｳ蜈�☆縺蝉ｸ翫〒谿ｵ蟾ｮ縺ｮ螢√↓蠖薙◆繧九°
            Vector3 lowerOrigin = bottom + Vector3.up * _stepLowOffset;
            //荳雁�縺ｮRay: 逋ｻ繧後ｋ鬮倥＆縺ｮ荳企剞縺ｧ螢√↓蠖薙◆繧峨↑縺�°
            Vector3 upperOrigin = bottom + Vector3.up * _stepMaxHeight;

            Debug.DrawRay(lowerOrigin, dir * distance, Color.red);
            Debug.DrawRay(upperOrigin, dir * distance, Color.blue);

            if (!Physics.Raycast(lowerOrigin, dir, out var lowerHit, distance,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //縺ｪ縺繧峨°縺ｪ蝮ゅ� CalculateMovementVector 蛛ｴ縺ｫ莉ｻ縺帙ｋ
            if (lowerHit.normal.y > WalkableNormalY) return false;

            //荳雁�縺ｫ繧ょ｣√′縺ゅｋ縺ｪ繧蛾ｫ倥☆縺弱※逋ｻ繧後↑縺
            if (Physics.Raycast(upperOrigin, dir, distance,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //螢√�蟆代＠螂･縺九ｉ逵滉ｸ九↓Ray繧帝｣帙�縺励※縲∵ｮｵ蟾ｮ縺ｮ荳企擇縺ｮ鬮倥＆繧呈ｸｬ繧
            Vector3 inward = -Vector3.ProjectOnPlane(lowerHit.normal, Vector3.up).normalized;
            Vector3 topOrigin = lowerHit.point + inward * 0.05f;
            topOrigin.y = upperOrigin.y;

            if (!Physics.Raycast(topOrigin, Vector3.down, out var topHit, _stepMaxHeight,
                    _groundLayer, QueryTriggerInteraction.Ignore))
                return false;

            //荳企擇縺梧ｭｩ縺代↑縺�ｧ貞ｺｦ縺ｪ繧臥匳繧峨↑縺
            if (topHit.normal.y < WalkableNormalY) return false;

            stepHeight = topHit.point.y - bottom.y;
            return stepHeight > 0.01f && stepHeight <= _stepMaxHeight;
        }

        private void MovePlayer(Vector3 direction)
        {
            Vector3 move = direction * _moveSpeed;// * Time.deltaTime;
            _velocity = move;
        }

        private void AddGravity()
        {
            //谿ｵ蟾ｮ繧堤匳縺｣縺ｦ縺�ｋ髢(迪ｶ莠井ｸｭ)縺ｯ驥榊鴨繧呈ｭ｢繧√※縲∝燕騾ｲ縺ｮ騾溷ｺｦ繧剃ｿ昴▽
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