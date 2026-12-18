using DG.Tweening;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;

public class EnemyControl : MonoBehaviour
{
    [SerializeField] private Transform[] _patrolPoints;
    [SerializeField] private NavMeshAgent _agent;
    [SerializeField] private Transform _target;
    [SerializeField] private float _range = 8;
    [SerializeField] private float _halfDeg = 30;
    [SerializeField] private float _doMoveTime = 0.5f;
    [SerializeField] private float _doMoveY = 2;
    [SerializeField] private float _loseRange = 12;

    private float _dot;

    private float _halfRad;
    private float _cosA;
    private EnemyActionState _actionState = new EnemyActionState();

    private int _currentPoint = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _halfRad = _halfDeg * Mathf.Deg2Rad;
        _cosA = Mathf.Cos(_halfRad);

        _agent = GetComponent<NavMeshAgent>();
        _actionState = EnemyActionState.Patrol;
        _agent.isStopped = false;
        _agent.SetDestination(_patrolPoints[_currentPoint].position);
    }

    // Update is called once per frame
    void Update()
    {
        CheckTargetRange();

        if(_actionState == EnemyActionState.Patrol)
        {
            Patrol();
        }
        else if(_actionState == EnemyActionState.Chase)
        {
            _agent.SetDestination(_target.position);
        }
    }

    private void CheckTargetRange()
    {
        if(_actionState == EnemyActionState.Jumping)
        {
            return;
        }

        float distaceSqr = (_target.position - transform.position).sqrMagnitude;

        if(_actionState == EnemyActionState.Chase)
        {
            if(distaceSqr > _loseRange * _loseRange)
            {
                ReturnToPatrol();
            }

            return;
        }

        if(distaceSqr <= _range * _range)
        {
            _dot = Vector3.Dot(transform.forward, (_target.position - transform.position).normalized);

            if(_dot > _cosA && CheckWall())
            {
                StartChase();
            }
        }
    }

    private void StartChase()
    {
        if (_actionState != EnemyActionState.Patrol)
        {
            return;
        }

        _actionState = EnemyActionState.Jumping;

        _agent.isStopped = true;
        _agent.updatePosition = false;

        DOTween.Sequence()
            .Append(
                this.transform.DOMoveY(_doMoveY, _doMoveTime)
                .SetEase(Ease.OutQuad)
                .SetRelative()
            )
            .Append(
                this.transform.DOMoveY(-_doMoveY, _doMoveTime)
                .SetEase(Ease.OutQuad)
                .SetRelative()
            )
            .OnComplete(() =>
            {
                _actionState = EnemyActionState.Chase;
                _agent.nextPosition = transform.position;

                _agent.isStopped = false;
                _agent.updatePosition = true;
                _agent.updateRotation = true;

                _agent.SetDestination(_target.position);
            });
    }

    private void Patrol()
    {
        if(!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance)
        {
            _currentPoint = (_currentPoint + 1) % _patrolPoints.Length;

            _agent.SetDestination(_patrolPoints[_currentPoint].position);
        }
    }

    private void ReturnToPatrol()
    {
        if(_actionState != EnemyActionState.Patrol)
        {
            _actionState = EnemyActionState.Patrol;
            Debug.Log("State‚ðPatrol‚É•ÏX");
            _agent.SetDestination(_patrolPoints[_currentPoint].position);
        }

        _agent.isStopped = false;
    }

    private bool CheckWall()
    {
        Vector3 dir = _target.position - transform.position;

        RaycastHit hit;
        if (Physics.Raycast(transform.position, dir.normalized, out hit, _range))
        {
            if (hit.transform == _target)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        return false;
    }
}

public enum EnemyActionState
{
    Chase,
    Jumping,
    Patrol,
}
